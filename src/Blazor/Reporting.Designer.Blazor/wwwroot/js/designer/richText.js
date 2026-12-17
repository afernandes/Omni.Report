import { Schema, Fragment, Slice, EditorState, EditorView, NodeSelection, TextSelection,
    history, undo, redo, undoDepth, redoDepth, keymap, baseKeymap } from "../../lib/prosemirror/editor.js";

function cssColor(value) {
    const hex = value?.split(":").pop();
    return hex?.length === 9 ? "#" + hex.slice(3) + hex.slice(1, 3) : hex;
}

function decorate(element, style, basis) {
    const flags = ((style.flags ?? basis.flags) | style.added) & ~style.removed;
    const css = element.style;
    css.fontFamily = style.family ?? basis.family;
    css.fontSize = (style.size ?? basis.size) + "pt";
    css.fontWeight = flags & 1 ? "bold" : "normal";
    css.fontStyle = flags & 2 ? "italic" : "normal";
    css.textDecoration = [flags & 4 ? "underline" : "", flags & 8 ? "line-through" : ""].join(" ").trim() || "none";
    css.color = cssColor(style.fg ?? basis.fg);
    css.backgroundColor = cssColor(style.bg) ?? "";
}

function schemaFor(basis) {
    return new Schema({
        nodes: {
            doc: {content: "paragraph+"},
            paragraph: {
                group: "block", content: "inline*",
                attrs: {layout: {default: {}}},
                toDOM({attrs: {layout}}) {
                    const p = document.createElement("p");
                    p.style.textAlign = (layout.align ?? basis.align).toLowerCase();
                    p.style.textIndent = (layout.indent || 0) + "mm";
                    p.style.paddingTop = (layout.before || 0) + "mm";
                    p.style.paddingBottom = (layout.after || 0) + "mm";
                    p.style.lineHeight = "calc(1.25em + " + (layout.spacing || 0) + "mm)";
                    if (layout.marker) p.dataset.marker = layout.marker;
                    return {dom: p, contentDOM: p};
                }
            },
            text: {group: "inline"},
            break: {inline: true, group: "inline", selectable: false, leafText: () => "\n", toDOM: () => ["br"]},
            field: {
                inline: true, group: "inline", atom: true, draggable: false,
                attrs: {value: {}, format: {default: null}},
                toDOM: ({attrs}) => ["span", {class: "rich-field", contenteditable: "false",
                    title: basis.edit}, "{" + attrs.value + (attrs.format ? ":" + attrs.format : "") + "}"],
                leafText: node => "{" + node.attrs.value + (node.attrs.format ? ":" + node.attrs.format : "") + "}"
            }
        },
        marks: {
            appearance: {
                inclusive: false,
                attrs: {source: {default: -1}, style: {default: {}}},
                toDOM({attrs}) {
                    const span = document.createElement("span");
                    decorate(span, attrs.style, basis);
                    if (attrs.style.action) span.classList.add("rich-action");
                    if (attrs.style.bookmark) span.classList.add("rich-anchor");
                    if (Object.keys(attrs.style.bindings ?? {}).length) span.classList.add("rich-bound");
                    return {dom: span, contentDOM: span};
                }
            }
        }
    });
}

export function create(host, blocks, basis, receiver) {
    const schema = schemaFor(basis);
    const mark = (style, source = -1) => schema.mark("appearance", {style, source});
    const attrs = marks => schema.marks.appearance.isInSet(marks)?.attrs ?? {source: -1, style: {}};
    function literal(value, marks) {
        const nodes = [];
        value.split(/\r\n?|\n/).forEach((part, index) => {
            if (index) nodes.push(schema.node("break", null, null, marks));
            if (part) nodes.push(schema.text(part, marks));
        });
        return nodes;
    }
    const doc = schema.node("doc", null, blocks.map(({runs, ...layout}) =>
        schema.node("paragraph", {layout}, runs.flatMap(run => {
            const marks = [mark(run.style, run.source)];
            return run.expression ? [schema.node("field", {value: run.value, format: run.format}, null, marks)]
                : literal(run.value, marks);
        }))));
    let previous;
    let disposed = false;
    const notify = (name, ...args) => receiver.invokeMethodAsync(name, ...args).catch(error => {
        if (!disposed) console.error("Text editor callback failed", error);
    });
    const selected = state => state.selection instanceof NodeSelection && state.selection.node.type === schema.nodes.field
        ? state.selection.node : null;
    function each(state, visit) {
        const {from, to, $from, empty} = state.selection;
        if (empty) visit(attrs(state.storedMarks ?? $from.marks()), from, to);
        else state.doc.nodesBetween(from, to, (node, pos) => {
            if (node.isInline) visit(attrs(node.marks), Math.max(from, pos), Math.min(to, pos + node.nodeSize));
        });
    }
    function update(state) {
        const styles = [];
        let inline, mixedInline = false;
        each(state, ({style}) => {
            const metadata = {bindings: style.bindings, action: style.action, bookmark: style.bookmark};
            inline ??= metadata;
            if (JSON.stringify(inline) !== JSON.stringify(metadata)) mixedInline = true;
        });
        each(state, ({style}) => styles.push({...basis, ...Object.fromEntries(Object.entries(style).filter(([,v]) => v != null)),
            flags: ((style.flags ?? basis.flags) | style.added) & ~style.removed}));
        const first = styles[0] ?? basis;
        const mixed = key => styles.some(s => s[key] !== first[key]);
        const selection = {
            inline, mixedInline,
            family: mixed("family") ? null : first.family, size: mixed("size") ? null : first.size,
            flags: first.flags, mixed: styles.reduce((m, s) => m | (s.flags ^ first.flags), 0),
            fg: first.fg, bg: first.bg, mixedFg: mixed("fg"), mixedBg: mixed("bg"),
            layout: state.selection.$from.parent.attrs.layout ?? {},
            field: !!selected(state), format: selected(state)?.attrs.format,
            undo: undoDepth(state) > 0, redo: redoDepth(state) > 0
        };
        const next = JSON.stringify(selection);
        if (next !== previous) notify("SelectionChanged", selection);
        previous = next;
    }

    function command(name, value) {
        const {state, dispatch} = view;
        const tr = state.tr;
        if (name === "undo" || name === "redo") (name === "undo" ? undo : redo)(state, dispatch);
        else if (name === "fx") {
            notify("EditField", selected(state)?.attrs.value ?? "");
            return true;
        } else if (name === "field" || name === "format") {
            const field = selected(state);
            if (name === "format" && !field) return true;
            const data = name === "format" ? {...field.attrs, format: value || null}
                : {value: value.value, format: value.format ?? field?.attrs.format};
            const marks = field?.marks ?? state.storedMarks ?? state.selection.$from.marks();
            tr.replaceSelectionWith(schema.node("field", data, null, marks), false);
            dispatch(tr.setSelection(NodeSelection.create(tr.doc, tr.selection.from - 1)).scrollIntoView());
        } else if (name.startsWith("layout.")) {
            const {from, to} = state.selection;
            state.doc.nodesBetween(from, to, (node, pos) => {
                if (node.type === schema.nodes.paragraph)
                    tr.setNodeMarkup(pos, null, {layout: {...node.attrs.layout, [name.slice(7)]: value}});
            });
            if (selected(state)) tr.setSelection(NodeSelection.create(tr.doc, from));
            dispatch(tr);
        } else {
            let enable = false;
            if (name === "toggle") each(state, ({style}) => {
                if (!(((style.flags ?? basis.flags) | style.added) & ~style.removed & value)) enable = true;
            });
            each(state, ({style, source}, from, to) => {
                let next = {...style};
                if (name === "clear") next = {action: style.action, bookmark: style.bookmark, bindings: style.bindings};
                else if (name === "binding") {
                    next.bindings = {...style.bindings};
                    if (value.expression) next.bindings[value.path] = value.expression;
                    else delete next.bindings[value.path];
                } else if (name === "action") {
                    next.action = value;
                    if (style.action?.kind !== value?.kind) {
                        next.bindings = {...style.bindings};
                        delete next.bindings["Action.Target"];
                    }
                }
                else if (name === "toggle") {
                    next.added = enable ? next.added | value : next.added & ~value;
                    next.removed = enable ? next.removed & ~value : next.removed | value;
                } else next[name] = value;
                const applied = mark(next, source);
                if (from === to) tr.setStoredMarks([applied]);
                else tr.addMark(from, to, applied);
            });
            if (selected(state)) tr.setSelection(NodeSelection.create(tr.doc, state.selection.from));
            dispatch(tr);
        }
        if (!["binding", "action", "bookmark"].includes(name)) view.focus();
        return true;
    }

    const shortcuts = {
        "Mod-z": undo, "Shift-Mod-z": redo, "Mod-y": redo,
        "Mod-b": () => command("toggle", 1), "Mod-i": () => command("toggle", 2),
        "Mod-u": () => command("toggle", 4), F8: () => command("fx"),
        "Mod-Enter": () => { notify("Confirm"); return true; },
        "Shift-Enter": (state, dispatch) => {
            dispatch(state.tr.replaceSelectionWith(schema.node("break")).scrollIntoView());
            return true;
        }
    };
    // Only a token leaves this editor. External HTML and clipboard JSON are never parsed.
    const clipboardType = "application/x-omnireport-selection";
    let clipboard;
    function copy(view, event) {
        if (view.state.selection.empty || !event.clipboardData) return false;
        const slice = view.state.selection.content();
        const token = crypto.getRandomValues(new Uint32Array(4)).join("-");
        event.clipboardData.setData("text/plain", slice.content.textBetween(0, slice.content.size, "\n"));
        event.clipboardData.setData(clipboardType, token);
        clipboard = {token, slice};
        event.preventDefault();
        if (event.type === "cut") view.dispatch(view.state.tr.deleteSelection().scrollIntoView());
        return true;
    }

    const view = new EditorView(host, {
        state: EditorState.create({doc, plugins: [history(), keymap(shortcuts), keymap(baseKeymap)]}),
        attributes: {role: "textbox", "aria-label": basis.label, "aria-multiline": "true", spellcheck: "true"},
        dispatchTransaction(tr) {
            this.updateState(this.state.apply(tr));
            update(this.state);
        },
        handleDoubleClickOn(view, pos, node, nodePos) {
            if (node.type !== schema.nodes.field) return false;
            view.dispatch(view.state.tr.setSelection(NodeSelection.create(view.state.doc, nodePos)));
            return command("fx");
        },
        handleClickOn(view, pos, node, nodePos) {
            if (node.type !== schema.nodes.field) return false;
            view.dispatch(view.state.tr.setSelection(NodeSelection.create(view.state.doc, nodePos)));
            view.focus();
            return true;
        },
        handleDOMEvents: {
            copy,
            cut: copy,
            paste(view, event) {
                event.preventDefault();
                if (clipboard && event.clipboardData?.getData(clipboardType) === clipboard.token) {
                    view.dispatch(view.state.tr.replaceSelection(clipboard.slice).scrollIntoView());
                    return true;
                }
                const text = event.clipboardData?.getData("text/plain");
                if (text) {
                    const marks = view.state.storedMarks ?? view.state.selection.$from.marks();
                    const content = text.split(/\r\n?|\n/).map(line => schema.node("paragraph", null, literal(line, marks)));
                    view.dispatch(view.state.tr.replaceSelection(new Slice(Fragment.from(content), 1, 1)).scrollIntoView());
                }
                return true;
            },
            dragover(view, event) {
                event.preventDefault();
                event.dataTransfer.dropEffect = "copy";
                return true;
            },
            drop(view, event) {
                event.preventDefault();
                event.stopPropagation();
                const token = event.dataTransfer.getData("application/x-omni-field");
                if (!basis.fields.includes(token)) return true;
                const coords = view.posAtCoords({left: event.clientX, top: event.clientY});
                if (coords) view.dispatch(view.state.tr.setSelection(TextSelection.near(view.state.doc.resolve(coords.pos))));
                return command("field", {value: "Fields." + token});
            }
        }
    });
    decorate(view.dom, {}, basis);
    view.dom.style.backgroundColor = basis.bg ? cssColor(basis.bg) : "#fff";
    update(view.state);
    view.focus();
    return {
        command,
        focus() { view.focus(); },
        save() {
            const result = [];
            if (!doc.eq(view.state.doc)) view.state.doc.forEach(node => {
                const runs = [];
                node.forEach(part => {
                    const expression = part.type === schema.nodes.field;
                    runs.push({...attrs(part.marks), expression, format: part.attrs.format,
                        value: expression ? part.attrs.value : part.text ?? "\n"});
                });
                result.push({...node.attrs.layout, runs});
            });
            return new TextEncoder().encode(JSON.stringify(result));
        },
        destroy() { disposed = true; view.destroy(); }
    };
}
