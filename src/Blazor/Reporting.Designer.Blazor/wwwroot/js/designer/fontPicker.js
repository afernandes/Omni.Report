// The popup lives in the top layer, so scrollable panels cannot clip it.
export function openFontPicker(host, model) {
    host.closest(".report-designer")?.closeColorPicker?.();
    if (!host?.isConnected) return;
    const root = host.closest(".report-designer");
    const trigger = host.querySelector(".font-toggle");
    if (trigger.getAttribute("aria-expanded") === "true") {
        root.closeFontPicker?.();
        return;
    }
    root.closeFontPicker?.();
    const life = new AbortController();
    const listen = (node, event, handler, capture = false) =>
        node.addEventListener(event, handler, { signal: life.signal, capture });
    const create = (parent, tag, cls, text) => {
        const node = document.createElement(tag);
        node.className = cls;
        if (text != null) node.textContent = text;
        parent.append(node);
        return node;
    };
    const popup = create(host.closest(".dlg-modal") || root, "div", "type-popup" + (model.size ? " type-sizes" : ""));
    popup.setAttribute("popover", "manual");
    const id = "font-list-" + Math.random().toString(36).slice(2);
    const field = create(popup, "div", "panel-field panel-search");
    const query = create(field, "input", "font-query");
    query.placeholder = model.size ? model.label : model.search;
    query.setAttribute("aria-label", query.placeholder);
    query.setAttribute("role", "combobox");
    query.setAttribute("aria-controls", id);
    query.setAttribute("aria-expanded", "true");
    query.setAttribute("aria-autocomplete", "list");
    if (model.size) query.inputMode = "decimal";
    const list = create(popup, "div", "font-results");
    list.id = id;
    list.setAttribute("role", "listbox");
    list.setAttribute("aria-label", model.label);
    const body = create(list, "div", "font-rows");
    const sample = create(popup, "div", "font-example", model.sample);
    const warning = create(popup, "div", "font-warning");
    warning.setAttribute("role", "status");
    sample.hidden = model.size;
    const rowHeight = root.classList.contains("phone") ? 42 : 32;
    const preview = !model.size && !host.closest(".dlg-modal") &&
        host.closest(".context-tools, .right-panel");
    let rows, active, first, last;
    function close(restore = true) {
        life.abort();
        observer.disconnect();
        popup.remove();
        trigger.setAttribute("aria-expanded", "false");
        trigger.removeAttribute("aria-controls");
        root.style.removeProperty("--font-preview");
        root.classList.remove("preview-font");
        delete root.closeFontPicker;
        if (restore && trigger.isConnected) trigger.focus({ preventScroll: true });
    }
    function commit(value) {
        if (!value) return;
        close();
        const target = host.querySelector("input[type=hidden]");
        target.value = value;
        target.dispatchEvent(new Event("change", { bubbles: true }));
    }
    function position() {
        const box = trigger.getBoundingClientRect();
        const viewport = window.visualViewport;
        const edge = (viewport?.height ?? innerHeight) + (viewport?.offsetTop ?? 0);
        popup.style.maxHeight = Math.max(80, edge - (viewport?.offsetTop ?? 0) - 12) + "px";
        const width = popup.offsetWidth, height = popup.offsetHeight;
        const left = Math.max(6, Math.min(innerWidth - width - 6, box.left));
        const top = root.classList.contains("phone") ? edge - height - 6 :
            box.bottom + height + 6 <= edge ? box.bottom + 2 : Math.max(6, box.top - height - 2);
        popup.style.left = left + "px";
        popup.style.top = top + "px";
    }
    function draw(force = false) {
        const start = Math.max(0, Math.floor(list.scrollTop / rowHeight) - 3);
        const end = Math.min(rows.length, start + Math.ceil(list.clientHeight / rowHeight) + 7);
        if (!force && start === first && end === last) return;
        first = start;
        last = end;
        body.replaceChildren();
        for (let i = start; i < end; i++) {
            const row = rows[i];
            const item = create(body, "div", row.value ? "font-choice" : "font-heading", row.label);
            item.style.top = i * rowHeight + "px";
            item.style.height = rowHeight + "px";
            if (!row.value) continue;
            item.id = id + "-" + i;
            item.dataset.index = i;
            item.setAttribute("role", "option");
            item.setAttribute("aria-selected", String(row.value === model.value));
            item.classList.toggle("highlight", active === i);
            if (Object.hasOwn(model.warnings, row.value)) {
                item.title = model.warnings[row.value];
                item.classList.add("has-warning");
            }
            if (!model.size) item.style.fontFamily = `"${CSS.escape(row.value)}"`;
        }
    }
    function highlight(index, scroll) {
        if (!rows[index]?.value || (active === index && query.hasAttribute("aria-activedescendant"))) return;
        active = index;
        query.setAttribute("aria-activedescendant", id + "-" + index);
        if (!model.size) {
            sample.style.fontFamily = '"' + CSS.escape(rows[index].value) + '"';
            if (preview) {
                root.style.setProperty("--font-preview", sample.style.fontFamily);
                root.classList.add("preview-font");
            }
            warning.textContent = Object.hasOwn(model.warnings, rows[index].value) ? model.warnings[rows[index].value] : "";
            position();
        }
        if (scroll) {
            const offset = index * rowHeight;
            if (offset < list.scrollTop) list.scrollTop = offset;
            if (offset + rowHeight > list.scrollTop + list.clientHeight)
                list.scrollTop = offset + rowHeight - list.clientHeight;
            draw();
        }
        body.querySelector(".highlight")?.classList.remove("highlight");
        body.querySelector('[data-index="' + index + '"]')?.classList.add("highlight");
    }
    function filter() {
        const term = query.value.trim();
        warning.textContent = "";
        const normalized = term.toLowerCase();
        const groups = Object.entries(model.groups);
        rows = [];
        for (const [label, values] of term ? groups.slice(-1) : groups) {
            const matches = values.filter(v => v.toLowerCase().includes(normalized));
            if (!matches.length) continue;
            if (!term && !model.size) rows.push({ label });
            for (const value of matches) rows.push({ value, label: value });
        }
        if (term && !model.size && !rows.some(r => r.value.toLowerCase() === normalized))
            rows.push({ value: term, label: model.use + " “" + term + "”" });
        if (!rows.length) rows.push({ label: model.empty });
        body.style.height = rows.length * rowHeight + "px";
        list.scrollTop = 0;
        active = term ? -1 : rows.findIndex(r => r.value && r.value === model.value);
        if (active < 0) active = rows.findIndex(r => r.value);
        query.removeAttribute("aria-activedescendant");
        position();
        draw(true);
        highlight(active, !term);
    }
    const observer = new MutationObserver(() => {
        if (!trigger.isConnected || !trigger.getClientRects().length) close(false);
    });
    observer.observe(root, { childList: true, subtree: true });
    root.closeFontPicker = close;
    trigger.setAttribute("aria-expanded", "true");
    trigger.setAttribute("aria-controls", id);
    listen(query, "input", filter);
    listen(list, "scroll", () => draw());
    listen(list, "pointermove", e => {
        if (e.pointerType === "mouse") highlight(Number(e.target.dataset.index), false);
    });
    listen(list, "click", e => commit(rows[e.target.dataset.index]?.value));
    listen(document, "pointerdown", e => {
        if (!popup.contains(e.target) && !trigger.contains(e.target)) close(false);
    }, true);
    listen(document, "keydown", e => {
        if (e.isComposing || !popup.contains(e.target)) return;
        e.stopPropagation();
        if (e.key === "Tab") { close(); return; }
        if (e.key === "Escape") { e.preventDefault(); close(); return; }
        if (e.key === "Enter") {
            e.preventDefault();
            commit(model.size && query.value.trim() ? query.value.trim() : rows[active]?.value);
            return;
        }
        if (!["ArrowDown", "ArrowUp", "Home", "End"].includes(e.key)) return;
        e.preventDefault();
        const step = e.key === "ArrowDown" || e.key === "Home" ? 1 : -1;
        let next = e.key === "Home" ? 0 : e.key === "End" ? rows.length - 1 : active + step;
        while (rows[next] && !rows[next].value) next += step;
        highlight(next, true);
    }, true);
    listen(window, "resize", position);
    if (window.visualViewport) listen(window.visualViewport, "resize", position);
    popup.showPopover?.();
    filter();
    query.focus({ preventScroll: true });
}
