// The browser owns the draft. Only an explicit commit crosses the Blazor boundary.
const standard = ("000000 334155 64748B 94A3B8 CBD5E1 E2E8F0 F1F5F9 FFFFFF " +
    "991B1B 9A3412 854D0E 166534 115E59 1E40AF 5B21B6 9D174D " +
    "DC2626 EA580C CA8A04 16A34A 0D9488 2563EB 9333EA DB2777 " +
    "FCA5A5 FDBA74 FDE047 86EFAC 5EEAD4 93C5FD C4B5FD F9A8D4 " +
    "FEE2E2 FFEDD5 FEF9C3 DCFCE7 CCFBF1 DBEAFE EDE9FE FCE7F3").split(" ");
const directions = ["None", "LeftRight", "TopBottom", "Center", "DiagonalLeft", "DiagonalRight", "Angled", "Reflected", "Split"];
const css = v => !v ? "transparent" : v.length === 9 ? "#" + v.slice(3) + v.slice(1, 3) : v;
const rgb = v => "#" + v.slice(-6);
const alpha = v => v.length === 9 ? parseInt(v.slice(1, 3), 16) : 255;
const byte = n => Math.round(n).toString(16).padStart(2, "0").toUpperCase();
const channels = v => v.slice(-6).match(/../g).map(x => parseInt(x, 16));
const describe = v => rgb(v) + (alpha(v) === 255 ? "" : " · " + Math.round(alpha(v) / 2.55) + "%");

function hsv(value) {
    const [r, g, b] = channels(value).map(n => n / 255);
    const v = Math.max(r, g, b), d = v - Math.min(r, g, b);
    const h = !d ? 0 : v === r ? (g - b) / d : v === g ? (b - r) / d + 2 : (r - g) / d + 4;
    return [(h * 60 + 360) % 360, v ? d / v : 0, v];
}

function fromHsv([h, s, v]) {
    return "#" + [5, 3, 1].map(n => {
        const k = (n + h / 60) % 6;
        return byte(255 * v * (1 - s * Math.max(0, Math.min(k, 4 - k, 1))));
    }).join("");
}

function usesAngle(direction) {
    return ["Angled", "Reflected", "Split"].includes(direction);
}

function gradient(start, end, direction, angle = 0) {
    if (start && end && usesAngle(direction)) {
        const a = css(start), b = css(end);
        const stops = direction === "Reflected" ? [a, b + " 50%", a]
            : direction === "Split" ? [a + " 50%", b + " 50%"] : [a, b];
        return "linear-gradient(" + (Number(angle) % 360 + 90) + "deg," + stops.join(",") + ")";
    }
    const mode = ["", "linear-gradient(to right", "linear-gradient(to bottom",
        "radial-gradient(ellipse", "linear-gradient(to bottom right", "linear-gradient(to bottom left"][directions.indexOf(direction)];
    return mode && start && end ? mode + "," + css(start) + "," + css(end) + ")" : css(start);
}

export function open(host, model) {
    const root = host.closest(".report-designer");
    if (!root || !host.isConnected) return;
    const trigger = host.querySelector(".ink-toggle");
    const expanded = trigger.getAttribute("aria-expanded") === "true";
    root.closeFontPicker?.(false);
    root.closeColorPicker?.(false);
    if (expanded || trigger.disabled) return;

    const life = new AbortController();
    const on = (node, event, handler, capture = false) =>
        node.addEventListener(event, handler, { capture, signal: life.signal });
    function create(parent, tag, cls, text) {
        const el = document.createElement(tag);
        el.className = cls;
        if (text != null) el.textContent = text;
        parent.append(el);
        return el;
    }
    function button(parent, cls, text, action) {
        const el = create(parent, "button", cls, text);
        el.type = "button";
        on(el, "click", action);
        return el;
    }
    const modal = host.closest(".dlg-modal,dialog,[role=dialog]");
    const popup = create(modal || root, "div", "ink-popup");
    popup.setAttribute("popover", "manual");
    popup.setAttribute("role", "dialog");
    popup.setAttribute("aria-label", model.label);
    popup.id = "ink-" + Math.random().toString(36).slice(2);
    trigger.setAttribute("aria-expanded", "true");
    trigger.setAttribute("aria-controls", popup.id);
    let angle = ((model.angle || 0) % 360 + 360) % 360;
    let direction = model.direction, editing = 0, fillMode = false;
    const values = [model.value || "#000000", model.end || "#FFFFFF"];
    const original = [...values];
    let components = hsv(values[0]);
    const previewable = !modal && host.closest(".context-tools,.right-panel") &&
        ["text", "background", "fill", "end"].includes(model.target);
    const selection = [...root.querySelectorAll(".el.is-selected")];
    function preview(value) {
        if (!previewable) return;
        for (const el of selection) {
            const start = el.dataset.inkStart;
            const end = el.dataset.inkEnd;
            let paint = css(value);
            if (fillMode) paint = gradient(editing ? values[0] : value, editing ? value : values[1], direction, angle);
            else if (model.target === "background") paint = gradient(value, end, el.dataset.inkDirection, el.dataset.inkAngle);
            else if (model.target === "end") paint = gradient(start || value, value, el.dataset.inkDirection, el.dataset.inkAngle);
            el.dataset.inkPreview = model.target === "end" ? "background" : model.target;
            el.style.setProperty("--ink-draft", paint);
        }
    }
    function restore() {
        for (const el of selection) {
            delete el.dataset.inkPreview;
            el.style.removeProperty("--ink-draft");
        }
    }
    function close(focus = true) {
        life.abort();
        observer.disconnect();
        restore();
        popup.remove();
        trigger.setAttribute("aria-expanded", "false");
        trigger.removeAttribute("aria-controls");
        delete root.closeColorPicker;
        if (focus && trigger.isConnected) trigger.focus({ preventScroll: true });
    }
    function commit(value) {
        if (life.signal.aborted) return;
        close();
        const target = host.querySelector(".ink-value");
        target.value = value;
        target.dispatchEvent(new Event("change", { bubbles: true }));
    }
    function position() {
        const box = trigger.getBoundingClientRect();
        const viewport = window.visualViewport;
        const top = (viewport?.offsetTop || 0) + 6;
        const edge = top + (viewport?.height || innerHeight) - 12;
        popup.style.maxHeight = (edge - top) + "px";
        const bottom = edge - popup.offsetHeight;
        const phone = root.classList.contains("phone");
        popup.style.left = Math.max(6, Math.min(phone ? (innerWidth - popup.offsetWidth) / 2 : box.left,
            innerWidth - popup.offsetWidth - 6)) + "px";
        popup.style.top = Math.max(top, phone ? bottom : Math.min(box.bottom + 3, bottom)) + "px";
    }
    const heading = create(popup, "div", "ink-line");
    create(heading, "strong", "", model.label);
    button(heading, "ink-dismiss", "×", () => close()).setAttribute("aria-label", model.cancel);
    const palette = create(popup, "div", "ink-palettes");
    if (model.clear) button(palette, "ink-clear", model.clear, () => commit(""));
    const choices = [];
    const groups = [...model.groups, { name: model.standard, entries: standard.map(code => ({ value: "#" + code })) }];
    for (const group of groups) {
        if (!group.entries.length) continue;
        create(palette, "div", "ink-heading", group.name);
        const grid = create(palette, "div", "ink-grid");
        if (group.semantic) grid.classList.add("ink-theme");
        for (const { value, name, reference } of group.entries) {
            const swatch = button(grid, "ink-swatch", group.semantic ? name : "", () => commit(reference || value));
            swatch.style.setProperty("--chip", css(value));
            swatch.title = (name ? name + " · " : "") + describe(value) + " · RGB (" + channels(value).join(", ") + ")";
            swatch.setAttribute("aria-label", swatch.title);
            swatch.setAttribute("aria-pressed", String(!model.mixed && (model.source || model.value) === (reference || value)));
            swatch.tabIndex = -1;
            choices.push(swatch);
            on(swatch, "pointerenter", e => { if (e.pointerType === "mouse") preview(value); });
            on(swatch, "pointerleave", restore);
            on(swatch, "focus", () => preview(value));
            on(swatch, "blur", restore);
        }
    }
    const active = choices.find(c => c.getAttribute("aria-pressed") === "true") || choices[0];
    active.tabIndex = 0;
    const actions = create(popup, "div", "ink-line ink-actions");
    const custom = button(actions, "", model.custom, () => showEditor(false));
    if (model.gradient) button(actions, "", model.fill, () => showEditor(true));
    const editor = create(popup, "div", "ink-editor");
    editor.hidden = true;
    const fill = create(editor, "div", "ink-fill");
    const select = create(fill, "select", "");
    select.setAttribute("aria-label", model.fill);
    directions.forEach((key, i) => select.add(new Option(model.directions[i], key)));
    const angleLine = create(fill, "div", "ink-line ink-angle", model.angleLabel);
    const slider = field(angleLine, "range", model.angleLabel, 359);
    const degrees = field(angleLine, "number", model.angleLabel, 359);
    degrees.required = true;
    slider.value = degrees.value = angle;
    for (const input of [slider, degrees]) {
        on(input, "input", () => {
            if (!input.validity.valid) {
                apply.disabled = true;
                return;
            }
            angle = input.valueAsNumber;
            slider.value = degrees.value = angle;
            sync(input);
        });
    }
    const strip = create(fill, "div", "ink-gradient");
    const stops = create(fill, "div", "ink-line");
    const stopsButtons = [model.startLabel, model.endLabel].map((label, index) =>
        button(stops, "", label, () => { editing = index; sync(); }));
    on(select, "change", () => {
        direction = select.value;
        if (direction === "None") editing = 0;
        sync();
    });
    const box = create(editor, "div", "ink-space");
    const marker = create(box, "span", "ink-marker");
    function field(parent, type, label, max = 255) {
        const input = create(parent, "input", "");
        input.type = type;
        input.setAttribute("aria-label", label);
        input.title = label;
        if (type !== "text") {
            input.min = "0";
            input.max = String(max);
            input.step = "1";
        }
        return input;
    }
    const hue = field(editor, "range", model.hue, 360);
    hue.className = "ink-hue";
    const opacityLine = create(editor, "label", "ink-line", model.opacity);
    const opacity = field(opacityLine, "range", model.opacity);
    const percent = create(opacityLine, "output", "");
    const codes = create(editor, "div", "ink-line");
    const hex = field(create(codes, "label", "ink-hex", "HEX"), "text", "HEX");
    hex.maxLength = 9;
    hex.title = "#RRGGBB / #AARRGGBB";
    const inputs = ["R", "G", "B"].map(channel => field(create(codes, "label", "", channel), "number", channel));
    const status = create(editor, "div", "ink-error");
    status.setAttribute("role", "status");
    const compare = create(editor, "div", "ink-line");
    const chips = [model.previous, model.next].map(label => {
        const pair = create(compare, "div", "ink-pair", label);
        return create(pair, "div", "ink-swatch");
    });
    const tools = create(editor, "div", "ink-line");
    if (navigator.clipboard?.writeText) button(tools, "", model.copy, async () => {
        try { await navigator.clipboard.writeText(values[editing]); }
        catch { hex.select(); }
    });
    if (window.EyeDropper) button(tools, "", model.sample, async () => {
        try {
            const result = await new EyeDropper().open({ signal: life.signal });
            if (!life.signal.aborted) update(result.sRGBHex);
        } catch (error) {
            if (error.name !== "AbortError") status.textContent = error.message;
        }
    });
    const footer = create(editor, "div", "ink-line ink-actions");
    button(footer, "", model.cancel, () => close());
    const apply = button(footer, "ink-primary", model.apply, () =>
        commit(fillMode ? [...values.map((value, i) => {
            const source = i ? model.endSource : model.source;
            return source && value === original[i] ? source : value;
        }), direction, usesAngle(direction) ? angle : 0].join("|") : values[0]));

    function showEditor(gradientMode) {
        actions.hidden = palette.hidden = true;
        editor.hidden = false;
        fillMode = gradientMode;
        fill.hidden = !gradientMode;
        select.value = direction;
        popup.scrollTop = 0;
        sync();
        position();
        (gradientMode ? select : hex).focus();
    }
    function sync(source) {
        const value = values[editing];
        status.textContent = "";
        angleLine.hidden = !usesAngle(direction);
        apply.disabled = fillMode && usesAngle(direction) && !degrees.validity.valid;
        if (source !== box) components = hsv(value);
        const [h, s, v] = components;
        hue.value = h;
        box.style.backgroundColor = "hsl(" + h + " 100% 50%)";
        marker.style.left = s * 100 + "%";
        marker.style.top = (1 - v) * 100 + "%";
        opacity.value = alpha(value);
        percent.textContent = Math.round(alpha(value) * 1000 / 255) / 10 + "%";
        if (source !== hex) hex.value = value;
        channels(value).forEach((n, i) => { if (source !== inputs[i]) inputs[i].value = n; });
        chips[0].style.setProperty("--chip", editing === 0 && !model.value ? "transparent" : css(original[editing]));
        chips[1].style.setProperty("--chip", css(value));
        strip.style.background = gradient(...values, direction, angle);
        stopsButtons.forEach((b, i) => b.setAttribute("aria-pressed", String(i === editing)));
        stopsButtons[1].disabled = direction === "None";
        preview(value);
    }
    function update(code, source, a = alpha(values[editing])) {
        values[editing] = ("#" + (a === 255 ? "" : byte(a)) + code.slice(-6)).toUpperCase();
        sync(source);
    }
    function invalid() {
        apply.disabled = true;
        status.textContent = model.invalid;
    }
    on(hex, "input", () => {
        const code = hex.value.trim().replace(/^#/, "");
        if (!/^(?:[a-f\d]{6}|[a-f\d]{8})$/i.test(code)) return invalid();
        update(code, hex, code.length === 8 ? parseInt(code.slice(0, 2), 16) : alpha(values[editing]));
    });
    for (const input of inputs) on(input, "input", () => {
        if (inputs.some(i => !i.value || !i.validity.valid)) return invalid();
        update(inputs.map(i => byte(Number(i.value))).join(""), input);
    });
    on(opacity, "input", () => update(values[editing], null, Number(opacity.value)));
    on(hue, "input", () => {
        components[0] = Number(hue.value);
        update(fromHsv(components), box);
    });
    function move(e) {
        const bounds = box.getBoundingClientRect();
        const clamp = n => Math.max(0, Math.min(1, n));
        components[1] = clamp((e.clientX - bounds.left) / bounds.width);
        components[2] = 1 - clamp((e.clientY - bounds.top) / bounds.height);
        update(fromHsv(components), box);
    }
    on(box, "pointerdown", e => { box.setPointerCapture(e.pointerId); move(e); });
    on(box, "pointermove", e => { if (box.hasPointerCapture(e.pointerId)) move(e); });
    const observer = new MutationObserver(() => {
        if (!trigger.isConnected || !trigger.getClientRects().length || trigger.disabled ||
            selection.some(el => !el.isConnected || !el.classList.contains("is-selected"))) close(false);
    });
    observer.observe(root, { childList: true, subtree: true, attributes: true, attributeFilter: ["class", "disabled"] });
    root.closeColorPicker = close;
    on(window, "resize", position);
    if (window.visualViewport) on(window.visualViewport, "resize", position);
    on(document, "pointerdown", e => {
        if (!popup.contains(e.target) && !trigger.contains(e.target)) close(false);
    }, true);
    on(document, "keydown", e => {
        if (!popup.contains(e.target)) return;
        e.stopPropagation();
        if (e.key === "Escape") { e.preventDefault(); close(); return; }
        if (e.key === "Enter" && e.target.tagName === "INPUT") { e.preventDefault(); apply.click(); return; }
        if (e.key === "Tab") {
            const nodes = [...popup.querySelectorAll("button,input,select")].filter(n => !n.disabled && n.tabIndex >= 0 && n.getClientRects().length);
            const next = (e.target === popup && e.shiftKey ? 0 : nodes.indexOf(e.target)) + (e.shiftKey ? -1 : 1);
            e.preventDefault();
            nodes[(next + nodes.length) % nodes.length]?.focus();
            return;
        }
        if (e.target === popup && ["ArrowDown", "ArrowRight", "Home"].includes(e.key)) {
            e.preventDefault();
            active.focus();
            return;
        }
        const index = choices.indexOf(e.target);
        if (index === -1) return;
        const columns = e.target.closest(".ink-theme") ? 2 : 8;
        const step = { ArrowRight: 1, ArrowLeft: -1, ArrowDown: columns, ArrowUp: -columns, Home: -index, End: choices.length - index - 1 }[e.key];
        if (step === undefined) return;
        e.preventDefault();
        const next = choices[Math.max(0, Math.min(choices.length - 1, index + step))];
        e.target.tabIndex = -1;
        next.tabIndex = 0;
        next.focus();
    }, true);
    popup.showPopover?.();
    position();
    popup.tabIndex = -1;
    popup.focus({ preventScroll: true });
}
