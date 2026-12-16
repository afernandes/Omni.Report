// OmniReport · Designer host-side helpers.
// Loaded by hosts via <script src="_content/Reporting.Designer.Blazor/js/designer.js"></script>.
// Each root owns an independent interaction session. Blazor receives one commit per gesture.

(function () {
    "use strict";

    if (!customElements.get("omni-property-list")) {
        class PropertyList extends HTMLElement {
            #observer = new MutationObserver(() => this.#sort());
            connectedCallback() {
                this.#observer.observe(this, {
                    childList: true, subtree: true, attributes: true,
                    attributeFilter: ["alphabetical", "data-property-label", "class"]
                });
                this.#sort();
            }

            disconnectedCallback() {
                this.#observer.disconnect();
            }

            #sort() {
                if (!this.hasAttribute("alphabetical")) return;
                // Keep Blazor's nodes intact, including locally registered editors and their state.
                const rows = [...this.querySelectorAll(".prop-section-body > .prop-row")];
                const compare = new Intl.Collator(document.documentElement.lang || undefined, { sensitivity: "base" });
                const label = row => row.dataset.propertyLabel || row.querySelector(".p-label")?.textContent.trim() || "\uffff";
                rows.sort((a, b) => compare.compare(label(a), label(b)));
                rows.forEach((row, i) => {
                    row.style.setProperty("--property-order", i);
                    const next = row.nextElementSibling;
                    if (next?.matches(".member-list")) next.style.setProperty("--property-order", i);
                });
            }
        }
        customElements.define("omni-property-list", PropertyList);
    }

    if (!customElements.get("omni-property-category")) {
        class PropertyCategory extends HTMLElement {
            #filtered = false;
            #normalOpen = true;
            #observer = new MutationObserver(() => this.#refresh());

            connectedCallback() {
                this.#observer.observe(this, {
                    childList: true, subtree: true, attributes: true,
                    attributeFilter: ["class", "hidden", "expression-filter", "alphabetical"]
                });
                this.#refresh();
            }

            disconnectedCallback() {
                this.#observer.disconnect();
            }

            #refresh() {
                const section = this.querySelector(":scope > details");
                const body = section?.querySelector(":scope > .prop-section-body");
                const badge = section?.querySelector(":scope > summary > .count");
                if (!body || !badge) return;

                const filtered = this.hasAttribute("expression-filter");
                const expand = filtered || this.hasAttribute("alphabetical");
                if (expand !== this.#filtered) {
                    if (expand) this.#normalOpen = section.open;
                    section.open = expand || this.#normalOpen;
                    this.#filtered = expand;
                }

                // Count available rows even when the disclosure is closed. A compound is
                // one top-level item; the filtered view lists each matching binding instead.
                const rows = body.querySelectorAll(filtered ? ".prop-row.is-match" : ".prop-row");
                let count = 0;
                for (const row of rows) {
                    if (row.closest("omni-property-category") !== this || body.contains(row.closest("[hidden]"))) continue;
                    if (!filtered && body.contains(row.parentElement.closest(".prop-row, .member-list"))) continue;
                    count++;
                }
                const text = String(count);
                if (badge.textContent !== text) badge.textContent = text;
                if (this.hidden !== (count === 0)) this.hidden = count === 0;
            }
        }
        customElements.define("omni-property-category", PropertyCategory);
    }

    const instances = new WeakMap();
    function rootOf(element) { return element?.closest?.(".report-designer") || null; }
    function resolve(args) {
        for (const arg of args) { const root = rootOf(arg); if (root) return root; }
        const roots = document.querySelectorAll(".report-designer");
        if (roots.length === 1) return roots[0];
        throw new Error("An explicit designer root is required.");
    }
    // Resolve the root before awaiting imports. A detached Designer must never be
    // re-created by an interop call that was still loading when unregister ran.
    const scriptUrl = document.currentScript?.src || document.baseURI;
    const instanceUrl = new URL("designer/instance.js", scriptUrl).href;
    const fontPickerUrl = new URL("designer/fontPicker.js", scriptUrl).href;
    function invoke(root, method, args) {
        let entry = instances.get(root);
        if (!entry) {
            entry = {};
            instances.set(root, entry);
            entry.ready = import(instanceUrl).then(({ createInstance }) => {
                if (instances.get(root) === entry) entry.api = createInstance(root, anchorZoom);
            }).catch(error => {
                if (instances.get(root) === entry) instances.delete(root);
                throw error;
            });
        }
        if (entry.api) return entry.api[method](...args);
        return entry.ready.then(() => {
            if (instances.get(root) === entry) return entry.api[method](...args);
        });
    }
    const scoped = new Set(["setTheme", "getTheme", "toggleTheme", "setSnap", "setRulerUnit", "refreshRulers", "detachRulers", "registerOutsideClick"]);
    function anchorZoom(stage, reposition) {
        if (!stage) return;
        stage.zoomAnchor?.disconnect();
        const observer = new MutationObserver(() => {
            observer.disconnect();
            requestAnimationFrame(reposition);
        });
        observer.observe(stage, { attributes: true, attributeFilter: ["style"] });
        stage.zoomAnchor = observer;
        setTimeout(() => observer.disconnect(), 1500);
        requestAnimationFrame(reposition);
    }

    const colorPickerUrl = new URL("colorPicker.js", document.currentScript?.src || document.baseURI).href;
    const api = {
        async openFontPicker(host, model) {
            const picker = await import(fontPickerUrl);
            picker.openFontPicker(host, model);
        },
        async openColorPicker(host, model) {
            const picker = await import(colorPickerUrl);
            picker.open(host, model);
        },
        stepOutline(tree, id, offset) {
            const rows = [...tree.querySelectorAll("[data-outline-id]")];
            const index = rows.findIndex(row => row.dataset.outlineId === id);
            if (index >= 0) rows[index + offset]?.querySelector(".outline-label")?.focus();
        },
        openCellActions(menu, anchor, x, y) {
            if (!menu?.isConnected) return;
            menu.showPopover();
            const rect = document.getElementById(anchor)?.getBoundingClientRect();
            menu.style.left = Math.max(4, Math.min(x ?? rect?.left ?? 4, innerWidth - menu.offsetWidth - 4)) + "px";
            menu.style.top = Math.max(4, Math.min(y ?? rect?.bottom ?? 4, innerHeight - menu.offsetHeight - 4)) + "px";
            menu.querySelector("button:enabled")?.focus();
        },
        closeCellActions(menu) { menu?.hidePopover(); },
        revealGridCell(grid, id) {
            grid.querySelector("#" + CSS.escape(id))?.scrollIntoView({ block: "nearest", inline: "nearest" });
        },
        revealOutline(tree, id) {
            const row = tree.querySelector('[data-outline-id="' + CSS.escape(id) + '"]');
            row?.scrollIntoView({ block: "nearest", inline: "nearest" });
            const root = tree.closest(".report-designer");
            const key = CSS.escape(id);
            root?.querySelector('[data-element-id="' + key + '"], [data-child-id="' + key + '"]')
                ?.scrollIntoView({ block: "nearest", inline: "nearest" });
        },
        readPreferences(key) {
            try { return JSON.parse(localStorage.getItem("omniDesigner.workspace." + key)) || null; }
            catch { return null; }
        },
        writePreferences(key, value) {
            try { localStorage.setItem("omniDesigner.workspace." + key, JSON.stringify(value)); }
            catch { /* Session-only preferences when browser storage is disabled. */ }
        },
        resetPanels(root) {
            root.querySelector(".workspace")?.removeAttribute("style");
            try { localStorage.removeItem("omniDesigner.splitterWidths." + root.dataset.preferences); }
            catch { /* Browser storage is optional. */ }
        },
        async toggleFullScreen(root) {
            try {
                if (document.fullscreenElement === root) await document.exitFullscreen();
                else await root.requestFullscreen();
                return true;
            } catch { return false; }
        },
        observeWorkspace(root, callback) {
            root.workspaceObserver?.disconnect();
            let previous = "";
            const observer = new ResizeObserver(() => {
                const canvas = root.querySelector(".canvas-scroll");
                const next = [root.clientWidth, root.clientHeight, canvas?.clientWidth, canvas?.clientHeight, root.querySelector(".page-shell")?.offsetWidth, root.querySelector(".page-shell")?.offsetHeight].join("/");
                if (previous === next || !root.isConnected) return;
                previous = next;
                callback.invokeMethodAsync("WorkspaceResized", root.clientWidth, root.clientHeight, matchMedia("(pointer: coarse)").matches)
                    .catch(() => observer.disconnect());
            });
            observer.observe(root);
            const canvas = root.querySelector(".canvas-scroll");
            if (canvas) observer.observe(canvas);
            const paper = root.querySelector(".page-shell");
            if (paper) observer.observe(paper);
            root.workspaceObserver = observer;
        },
        revealAboveSheet(root) {
            requestAnimationFrame(() => {
                const sheet = [...root.querySelectorAll(".workspace > aside")].find(n => n.offsetHeight);
                const host = root.querySelector(".canvas-scroll");
                const selected = host?.querySelector(".el.is-selected");
                if (!sheet || !selected || !host) return;
                const area = host.getBoundingClientRect(), bounds = selected.getBoundingClientRect();
                const top = sheet.getBoundingClientRect().top;
                if (top > area.top) host.scrollTop += bounds.top - area.top - Math.max(4, (top - area.top - bounds.height) / 2);
            });
        },
        measureFit(root, mode) {
            const host = root.querySelector(".canvas-scroll");
            const page = host?.querySelector(".page");
            if (!page?.offsetWidth || !host.clientWidth) return 0;
            const selection = [...host.querySelectorAll(".el.is-selected")];
            const targets = mode === "selection" && selection.length ? selection : [page];
            const rects = targets.map(e => e.getBoundingClientRect());
            const left = Math.min(...rects.map(r => r.left));
            const top = Math.min(...rects.map(r => r.top));
            const width = Math.max(...rects.map(r => r.right)) - left;
            const height = Math.max(...rects.map(r => r.bottom)) - top;
            const scale = page.getBoundingClientRect().width / page.offsetWidth;
            const stage = host.querySelector(".canvas-stage");
            const fitSelection = mode === "selection" && selection.length;
            const phone = root.classList.contains("phone");
            const strip = phone && !root.classList.contains("hide-band-labels") ? 28 : 0;
            const style = getComputedStyle(stage);
            const naturalWidth = phone ? page.offsetWidth + parseFloat(style.paddingLeft) + parseFloat(style.paddingRight)
                : stage.offsetWidth;
            const available = host.clientWidth - (fitSelection ? 28 : strip + 2);
            const ratio = Math.min(available / Math.max(fitSelection ? width : naturalWidth * scale, 1),
                mode === "width" || mode === "auto" ? Infinity :
                    (host.clientHeight - 4) / Math.max(fitSelection ? height : stage.offsetHeight * scale, 1));
            const center = () => {
                const bounds = host.getBoundingClientRect();
                const updated = targets.map(e => e.getBoundingClientRect());
                const x = (Math.min(...updated.map(r => r.left)) + Math.max(...updated.map(r => r.right))) / 2;
                const y = (Math.min(...updated.map(r => r.top)) + Math.max(...updated.map(r => r.bottom))) / 2;
                host.scrollLeft += x - bounds.left - host.clientWidth / 2;
                if (mode === "width" || mode === "auto") host.scrollTop = 0;
                else host.scrollTop += y - bounds.top - host.clientHeight / 2;
            };
            const result = Math.min(mode === "auto" ? 1 : 4, Math.max(0.25, scale * ratio));
            if (Math.abs(result - scale) < 0.0001) requestAnimationFrame(center);
            else anchorZoom(stage, center);
            return result;
        },
        propertyRows(panel) {
            const filtered = panel.querySelector(".expression-filtered");
            const rows = filtered ? filtered.querySelectorAll(".prop-row.is-match[data-property]") :
                panel.querySelectorAll(".prop-row[data-property], .prop-row[data-search-property]");
            return Array.from(rows)
                .filter(row => filtered || !row.closest(".member-list"))
                .map(row => ({
                    path: row.dataset.property || row.dataset.searchProperty,
                    label: row.dataset.propertyLabel || row.querySelector(":scope > .p-label")?.textContent.trim() || row.dataset.property,
                    category: row.closest(".prop-section")?.querySelector(":scope > .prop-section-head > span:not(.count)")?.textContent.trim() || "",
                    hasMembers: !filtered && !!row.querySelector(":scope > .p-label > [data-expand]")
                }));
        },

        focusProperty(panel, path) {
            const key = CSS.escape(path);
            const row = panel.querySelector(`.prop-row[data-property="${key}"], .prop-row[data-search-property="${key}"]`);
            if (!row) return;
            for (let section = row.closest(".prop-section"); section; section = section.parentElement?.closest(".prop-section")) {
                if (section instanceof HTMLDetailsElement) section.open = true;
                else section.querySelector(":scope > .prop-section-head.is-collapsed")?.click();
            }
            const controls = row.querySelectorAll(":scope > .p-editor :is(input, select, textarea, button, summary, [tabindex]), :scope > .property-actions .property-fx");
            const editor = Array.from(controls).find(control => !control.disabled && control.tabIndex >= 0 && control.getClientRects().length);
            if (editor) {
                row.scrollIntoView({ block: "nearest", inline: "nearest" });
                editor.focus({ preventScroll: true });
            }
        },

        scrollPaletteOption(list, id) {
            list.querySelector(`#${CSS.escape(id)}`)?.scrollIntoView({ block: "nearest" });
        },

        // The preview rasterizes pages at 96 DPI × this ratio, so a HiDPI screen gets a sharp image.
        devicePixelRatio() { return window.devicePixelRatio || 1; },
        register(root, reference) {
            if (!reference) { reference = root; root = resolve([]); }
            return invoke(rootOf(root) || root, "register", [reference]);
        },
        unregister(root) {
            root = rootOf(root) || root;
            if (!root) return;
            root.workspaceObserver?.disconnect();
            instances.get(root)?.api?.dispose();
            instances.delete(root);
        }
    };
    for (const method of ["attachElement", "attachToolbox", "attachField", "attachBandResize", "attachPageMarquee", "attachRulers", "focus", "focusInline", "openFile", "positionContextMenu", ...scoped]) {
        api[method] = (...args) => {
            const root = resolve(args);
            if (scoped.has(method) && rootOf(args.at(-1))) args.pop();
            return invoke(root, method, args);
        };
    }
    window.omniDesigner = api;
})();

// Auto-load the print sidecar module (designer-print.js) so hosts only need to
// reference designer.js. The sidecar registers `window.omniDesignerPrint`.
(function () {
    if (window.omniDesignerPrint) return;
    if (!document?.head) return;
    // Resolve our own script path so we can locate the sibling print module.
    // This works regardless of how the host references designer.js (RCL prefix,
    // CDN, fingerprinted path, etc.) — we look up the actual <script> element.
    const here = Array.from(document.querySelectorAll("script"))
        .map(s => s.src)
        .filter(s => s && s.endsWith("/js/designer.js"))[0];
    if (!here) return;
    const base = here.substring(0, here.lastIndexOf("/"));
    const tag = document.createElement("script");
    tag.src = base + "/designer-print.js";
    tag.async = true;
    document.head.appendChild(tag);
})();
