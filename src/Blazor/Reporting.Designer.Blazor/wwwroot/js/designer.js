// OmniReport · Designer host-side helpers.
// Loaded by hosts via <script src="_content/Reporting.Designer.Blazor/js/designer.js"></script>.
// All state is kept inside this module — Blazor only sees commits (one per gesture).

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
    function createInstance(root) {
    const lifetime = new AbortController();
    const observers = new Map();
    const elementLifetimes = new Map();
    const elementOptions = new WeakMap();
    const timers = new Set();
    function listen(target, event, callback, options, outsideRoot = false) {
        // Root-bound events isolate keyboard, toolbar, splitter and drag initiation.
        // Continuation events stay on document so a gesture can finish outside its root.
        if (!outsideRoot && target === document && !["pointermove", "pointerup", "pointercancel"].includes(event)) target = root;
        const settings = typeof options === "boolean" ? { capture: options } : (options || {});
        let controller = lifetime;
        if (target instanceof Element && target !== root) {
            controller = elementLifetimes.get(target);
            if (!controller) { controller = new AbortController(); elementLifetimes.set(target, controller); }
        }
        target.addEventListener(event, callback, { ...settings, signal: controller.signal });
    }
    function later(callback, delay) {
        const id = setTimeout(() => { timers.delete(id); if (!lifetime.signal.aborted) callback(); }, delay);
        timers.add(id);
        return id;
    }

    let lastTrigger;
    listen(root, "focusin", event => {
        if (!event.target.closest(".dlg-overlay")) lastTrigger = event.target;
    });
    const removedNodes = new MutationObserver(records => {
        if (records.some(record => [...record.removedNodes].some(node => node.matches?.(".dlg-overlay"))) &&
            !root.querySelector(".dlg-overlay") && document.activeElement === document.body) {
            (lastTrigger?.isConnected ? lastTrigger : root).focus({ preventScroll: true });
        }
        for (const [element, controller] of elementLifetimes) {
            if (root.contains(element)) continue;
            controller.abort(); elementLifetimes.delete(element);
            observers.get(element)?.disconnect(); observers.delete(element);
            for (const key of Object.keys(element.dataset)) if (key.startsWith("omni")) delete element.dataset[key];
        }
    });
    removedNodes.observe(root, { childList: true, subtree: true });
    const mm = 3.43; // px per mm (matches --mm in tokens.css with --page-w=720)

    // Live snap-to-grid/guides toggle, driven pelo botão Snap do toolbar via setSnap().
    // É capturado no estado de cada drag no pointerdown (o snap é alternado entre drags).
    let snapEnabled = true;
    const state = {
        active: null,        // active gesture descriptor
        dotnetRef: null,     // .NET reference for callback
    };

    function px2mm(px) { return px / mm; }

    // ───── Zoom awareness ──────────────────────────────────────────────────────
    // The .canvas-stage carries `transform: scale(z)` so every CSS pixel of the page
    // renders as z viewport pixels. Mouse events report deltas in VIEWPORT units, but
    // element.style.left/top are CSS units. Without dividing by z, drag/resize/marquee
    // gestures move twice as fast at 200% zoom, half as fast at 50%, etc.
    function getCanvasZoom() {
        const stage = root.querySelector(".canvas-stage");
        if (!stage) return 1;
        // Inline style first (cheap); fall back to computed matrix.
        const inline = stage.style.transform;
        if (inline) {
            const m = inline.match(/scale\(\s*([\d.]+)\s*\)/);
            if (m) return parseFloat(m[1]) || 1;
        }
        const computed = getComputedStyle(stage).transform;
        if (computed && computed !== "none") {
            const m = computed.match(/matrix\(\s*([^,]+),/);
            if (m) return parseFloat(m[1]) || 1;
        }
        return 1;
    }

    // A transform cannot shrink scrollable overflow. Clip the unscaled box to its painted extent.
    function sizeZoomBox() {
        const stage = root.querySelector(".canvas-stage");
        const extent = stage?.closest(".zoom-extent");
        if (!extent || !stage.offsetWidth) return;
        const zoom = getCanvasZoom();
        if (stage.style.getPropertyValue("--inverse-zoom") !== String(1 / zoom)) stage.style.setProperty("--inverse-zoom", 1 / zoom);
        extent.style.width = Math.ceil(stage.offsetWidth * zoom) + "px";
        extent.style.height = Math.ceil(stage.offsetHeight * zoom) + "px";
    }

    // CSS-pixel offset of `el` relative to `ancestor`, walking the offsetParent chain.
    // offsetLeft/Top are zoom-independent because they're declared dimensions, not
    // rendered ones — perfect for converting between page-relative coords and band-
    // relative coords without re-scaling.
    function offsetWithin(el, ancestor) {
        let x = 0, y = 0, n = el;
        while (n && n !== ancestor) {
            x += n.offsetLeft;
            y += n.offsetTop;
            n = n.offsetParent;
        }
        return { x, y };
    }

    listen(root, "keydown", ev => {
        const tab = ev.target.closest?.("[data-page-setup-tabs] [role=tab], [data-report-view-tabs] [role=tab], .panel-tabs [role=tab], .tabbar [role=tab]");
        if (!tab || ev.altKey || ev.ctrlKey || ev.metaKey) return;
        if (ev.target.closest(".tab-close")) return;
        if (tab.matches(".tab") && [" ", "Enter"].includes(ev.key)) { ev.preventDefault(); tab.click(); return; }
        const tabs = Array.from(tab.parentElement.querySelectorAll("[role=tab]:not(:disabled)"));
        const index = tabs.indexOf(tab);
        let next;
        switch (ev.key) {
            case "ArrowLeft": next = (index + tabs.length - 1) % tabs.length; break;
            case "ArrowRight": next = (index + 1) % tabs.length; break;
            case "Home": next = 0; break;
            case "End": next = tabs.length - 1; break;
            default: return;
        }
        ev.preventDefault();
        ev.stopPropagation();
        tabs[next].focus({ preventScroll: true });
        tabs[next].click();
    });

    function getElementMetrics(target) {
        const x = parseFloat(target.style.left) || 0;
        const y = parseFloat(target.style.top) || 0;
        const w = parseFloat(target.style.width) || 0;
        const h = parseFloat(target.style.height) || 0;
        return { x, y, w, h };
    }

    function snap(value, gridPx, enabled) {
        if (!enabled || gridPx <= 0) return value;
        return Math.round(value / gridPx) * gridPx;
    }

    // ───── 1. Element move ──────────────────────────────────────────────────────
    function startElementMove(ev, element, options) {
        ev.preventDefault();
        const m = getElementMetrics(element);
        // If the user pressed-down on an element that is part of an existing multi-selection,
        // the whole selection moves together (Visual Studio / DevExpress / Figma). Build a
        // snapshot of every selected element's starting metrics so the entire group can be
        // shifted by the same delta on every pointermove. If the press is on an element NOT
        // in the current selection, fall back to single-element move — picking up the new one
        // de-facto replaces the selection on commit (Blazor will reconcile via OnGestureCommit).
        const others = [];
        if (element.classList.contains("is-selected")) {
            root.querySelectorAll(".el.is-selected[data-element-id]").forEach(el => {
                if (el === element) return;
                const om = getElementMetrics(el);
                others.push({ el, origX: om.x, origY: om.y, elementId: el.dataset.elementId, bandKind: el.dataset.bandKind });
            });
        }
        state.active = {
            kind: "move",
            element,
            startX: ev.clientX,
            startY: ev.clientY,
            origX: m.x,
            origY: m.y,
            gridPx: (Number(root.dataset.gridStep) || options.snapMm || 1) * mm,
            snap: snapEnabled,
            elementId: element.dataset.elementId,
            bandKind: element.dataset.bandKind,
            others,
        };
        listen(document, "pointermove", onPointerMove);
        listen(document, "pointerup",   onPointerUp,   { once: true });
        element.setPointerCapture?.(ev.pointerId);
    }

    function startElementResize(ev, element, handle, options) {
        ev.preventDefault();
        const m = getElementMetrics(element);
        state.active = {
            kind: "resize",
            handle,
            element,
            startX: ev.clientX,
            startY: ev.clientY,
            origX: m.x, origY: m.y, origW: m.w, origH: m.h,
            gridPx: (Number(root.dataset.gridStep) || options.snapMm || 1) * mm,
            snap: snapEnabled,
            elementId: element.dataset.elementId,
            bandKind: element.dataset.bandKind,
        };
        listen(document, "pointermove", onPointerMove);
        listen(document, "pointerup",   onPointerUp,   { once: true });
    }

    // Reads the parent band's inner dimensions (the .band-content box) in CSS pixels.
    // clientWidth/Height are zoom-independent — using getBoundingClientRect here would
    // return scaled viewport pixels and the confinement clamp would over-grow at zoom > 1.
    function getBandLimits(element) {
        const bandContent = element.closest?.(".band-content");
        if (!bandContent) return null;
        // The editable cell can end at a fractional CSS pixel. clientWidth rounds it,
        // which would let a drag preview disagree with the stored position at the right edge.
        return {
            width: parseFloat(bandContent.style.width) || bandContent.clientWidth,
            height: parseFloat(bandContent.style.height) || bandContent.clientHeight
        };
    }

    function onPointerMove(ev) {
        const a = state.active;
        if (!a) return;
        // Convert viewport-pixel delta to CSS-pixel delta. At zoom 200% a 20 px mouse
        // move = 10 CSS pixels of element travel — without dividing here the element
        // would race ahead of the cursor.
        const z = getCanvasZoom();
        const dx = (ev.clientX - a.startX) / z;
        const dy = (ev.clientY - a.startY) / z;

        if (a.kind === "move") {
            let nx = snap(a.origX + dx, a.gridPx, a.snap);
            let ny = snap(a.origY + dy, a.gridPx, a.snap);
            // Smart-guide snap to other elements within threshold (só com snap ligado).
            if (a.snap) {
                const guides = computeSmartGuides(a.element, nx, ny);
                if (guides.snapX !== null) nx = guides.snapX;
                if (guides.snapY !== null) ny = guides.snapY;
            } else {
                clearGuides();
            }
            // Confine the element to its band — Telerik / SSRS behavior. To move an
            // element to another band the user must Cut + click target band + Paste.
            const w = parseFloat(a.element.style.width)  || 0;
            const h = parseFloat(a.element.style.height) || 0;
            const limits = getBandLimits(a.element);
            if (limits) {
                nx = Math.max(0, Math.min(nx, Math.max(0, limits.width  - w)));
                ny = Math.max(0, Math.min(ny, Math.max(0, limits.height - h)));
            } else {
                nx = Math.max(0, nx);
                ny = Math.max(0, ny);
            }
            // Effective delta after clamping (guides + band confinement) — use this delta
            // for siblings so the whole group moves uniformly even when the leader bumps
            // against a band edge. Siblings still get individually confined to their own
            // bands (cross-band groups are rare but supported).
            const realDx = nx - a.origX;
            const realDy = ny - a.origY;
            a.element.style.left = `${nx}px`;
            a.element.style.top  = `${ny}px`;
            if (a.others && a.others.length) {
                for (const o of a.others) {
                    const ow = parseFloat(o.el.style.width)  || 0;
                    const oh = parseFloat(o.el.style.height) || 0;
                    let ox = o.origX + realDx;
                    let oy = o.origY + realDy;
                    const olim = getBandLimits(o.el);
                    if (olim) {
                        ox = Math.max(0, Math.min(ox, Math.max(0, olim.width  - ow)));
                        oy = Math.max(0, Math.min(oy, Math.max(0, olim.height - oh)));
                    } else {
                        ox = Math.max(0, ox);
                        oy = Math.max(0, oy);
                    }
                    o.el.style.left = `${ox}px`;
                    o.el.style.top  = `${oy}px`;
                }
            }
        } else if (a.kind === "resize") {
            applyResize(a, dx, dy);
        }
    }

    // Visual Studio / WinForms-style smart guides. Lines extend ONLY between the dragged
    // element and the reference it's aligning to — never across the whole page — so the
    // user can immediately see which elements are aligning.
    //
    // Snaps to:
    //   • edges of other elements (left/right/top/bottom)
    //   • centers of other elements (centerX / centerY)
    //   • band-content edges (left=0 / right=bandWidth / top=0 / bottom=bandHeight)
    //   • band centers (centerX of band, centerY of band)
    //
    // All math is done in PAGE-relative coordinates so cross-band alignment works
    // correctly (e.g. a Detail TextBox can align with a PageHeader column).
    listen(root, "keydown", event => {
        if (!event.target.closest?.("[data-outline-id] .outline-label")) return;
        if ((event.ctrlKey || event.metaKey) && /^[zy]$/i.test(event.key)) event.preventDefault();
        if (event.altKey &&
            (event.key === "ArrowUp" || event.key === "ArrowDown")) event.preventDefault();
    });
    let highlighted = null;
    listen(root, "pointerover", event => {
        const row = event.target.closest?.("[data-outline-id]");
        if (!row) return;
        const id = CSS.escape(row.dataset.outlineId);
        highlighted?.classList.remove("outline-highlight");
        highlighted = root.querySelector('[data-element-id="' + id + '"], [data-child-id="' + id + '"]');
        highlighted?.classList.add("outline-highlight");
    });
    listen(root, "pointerout", event => {
        if (event.target.closest?.("[data-outline-id]")) highlighted?.classList.remove("outline-highlight");
    });
    listen(root, "dragover", event => {
        const row = event.target.closest?.(".outline-row");
        if (row) row.classList.add("outline-target");
    });
    for (const type of ["dragleave", "drop", "dragend"]) {
        listen(root, type, () => root.querySelectorAll(".outline-target").forEach(row => row.classList.remove("outline-target")));
    }

    function computeSmartGuides(target, nx, ny) {
        const pageEl = root.querySelector(".page");
        if (!pageEl) return { snapX: null, snapY: null };
        clearGuides();

        const bandContent = target.closest(".band-content");
        if (!bandContent) return { snapX: null, snapY: null };
        // All math in CSS pixels (zoom-independent). offsetWithin walks offsetParent
        // and sums offsetLeft/Top — those are declared dimensions, NOT scaled by
        // transform. clientWidth/Height are similarly CSS-unit measurements.
        const bandOffset = offsetWithin(bandContent, pageEl);
        const bandLeftInPage = bandOffset.x;
        const bandTopInPage  = bandOffset.y;
        const bandW = bandContent.clientWidth;
        const bandH = bandContent.clientHeight;

        const w = parseFloat(target.style.width)  || 0;
        const h = parseFloat(target.style.height) || 0;
        // Target rectangle in PAGE coordinates at the candidate future position
        const tL = bandLeftInPage + nx,  tR = tL + w,  tCX = tL + w / 2;
        const tT = bandTopInPage  + ny,  tB = tT + h,  tCY = tT + h / 2;

        const threshold = Number(root.dataset.guideTolerance ?? 5);     // px snap radius
        let snapX = null, snapY = null;

        // Each match accumulates the Y-range (for vertical guides) or X-range (for
        // horizontal guides) so the rendered line spans from the highest involved edge
        // to the lowest — never the whole page.
        const vMatches = new Map(); // pageX → { yTop, yBottom }
        const hMatches = new Map(); // pageY → { xLeft, xRight }

        // Snap precedence:
        //   1. Center matches (priority = 1) — user intent is usually "center this"
        //   2. Edge matches (priority = 0)
        // When multiple candidates fall within the threshold, the highest-priority match
        // is chosen so a center-snap isn't shadowed by an edge-snap on tiny gaps (e.g. a
        // band only 2 mm taller than the element, where centering and aligning-to-edge
        // both trigger at once).
        let snapXPriority = -1, snapYPriority = -1;
        function recordV(pageX, refTop, refBottom, snapNx, priority = 0) {
            if (priority > snapXPriority) { snapX = snapNx; snapXPriority = priority; }
            else if (snapX === null) { snapX = snapNx; snapXPriority = priority; }
            const key = Math.round(pageX * 2) / 2; // 0.5-px bucket avoids dupes from float
            const top = Math.min(tT, refTop);
            const bot = Math.max(tB, refBottom);
            const cur = vMatches.get(key);
            vMatches.set(key, cur ? { yTop: Math.min(cur.yTop, top), yBottom: Math.max(cur.yBottom, bot) }
                                  : { yTop: top, yBottom: bot });
        }
        function recordH(pageY, refLeft, refRight, snapNy, priority = 0) {
            if (priority > snapYPriority) { snapY = snapNy; snapYPriority = priority; }
            else if (snapY === null) { snapY = snapNy; snapYPriority = priority; }
            const key = Math.round(pageY * 2) / 2;
            const left  = Math.min(tL, refLeft);
            const right = Math.max(tR, refRight);
            const cur = hMatches.get(key);
            hMatches.set(key, cur ? { xLeft: Math.min(cur.xLeft, left), xRight: Math.max(cur.xRight, right) }
                                  : { xLeft: left, xRight: right });
        }

        // ── 1. Band-content edges + center (always available, cheap) ──────────────
        const bL = bandLeftInPage, bR = bandLeftInPage + bandW, bCX = bandLeftInPage + bandW / 2;
        const bT = bandTopInPage,  bB = bandTopInPage  + bandH, bCY = bandTopInPage  + bandH / 2;
        const bandEdgesX = [
            { ref: tCX, ot: bCX, snapNx: (bandW - w) / 2, prio: 1 }, // center first → priority
            { ref: tL,  ot: bL,  snapNx: 0,               prio: 0 },
            { ref: tR,  ot: bR,  snapNx: bandW - w,       prio: 0 },
        ];
        const bandEdgesY = [
            { ref: tCY, ot: bCY, snapNy: (bandH - h) / 2, prio: 1 },
            { ref: tT,  ot: bT,  snapNy: 0,               prio: 0 },
            { ref: tB,  ot: bB,  snapNy: bandH - h,       prio: 0 },
        ];
        for (const c of bandEdgesX) {
            if (Math.abs(c.ref - c.ot) < threshold) {
                recordV(c.ot, bT, bB, c.snapNx, c.prio);
            }
        }
        for (const c of bandEdgesY) {
            if (Math.abs(c.ref - c.ot) < threshold) {
                recordH(c.ot, bL, bR, c.snapNy, c.prio);
            }
        }

        // ── 2. Sibling elements (all bands — cross-band alignment supported) ──────
        pageEl.querySelectorAll(".el[data-element-id]").forEach(other => {
            if (other === target) return;
            // CSS-pixel coords relative to .page. offsetWithin already returns the
            // element's offsetLeft/Top sum — that's the top-left corner. clientWidth
            // and clientHeight give the dimensions, also in CSS pixels.
            const off = offsetWithin(other, pageEl);
            const oL = off.x;
            const oT = off.y;
            const oR = oL + other.clientWidth;
            const oB = oT + other.clientHeight;
            const oCX = (oL + oR) / 2;
            const oCY = (oT + oB) / 2;

            // X-axis candidates: align (target edge) to (other edge or center).
            // prio=1 for center-to-center so it shadows edge snaps when both apply.
            const xCases = [
                { ref: tCX, ot: oCX, pageX: oCX, snapNx: nx + (oCX - tCX), prio: 1 },
                { ref: tL,  ot: oL,  pageX: oL,  snapNx: nx + (oL  - tL),  prio: 0 },
                { ref: tR,  ot: oR,  pageX: oR,  snapNx: nx + (oR  - tR),  prio: 0 },
                { ref: tL,  ot: oR,  pageX: oR,  snapNx: nx + (oR  - tL),  prio: 0 },
                { ref: tR,  ot: oL,  pageX: oL,  snapNx: nx + (oL  - tR),  prio: 0 },
            ];
            for (const c of xCases) {
                if (Math.abs(c.ref - c.ot) < threshold) recordV(c.pageX, oT, oB, c.snapNx, c.prio);
            }
            const yCases = [
                { ref: tCY, ot: oCY, pageY: oCY, snapNy: ny + (oCY - tCY), prio: 1 },
                { ref: tT,  ot: oT,  pageY: oT,  snapNy: ny + (oT  - tT),  prio: 0 },
                { ref: tB,  ot: oB,  pageY: oB,  snapNy: ny + (oB  - tB),  prio: 0 },
                { ref: tT,  ot: oB,  pageY: oB,  snapNy: ny + (oB  - tT),  prio: 0 },
                { ref: tB,  ot: oT,  pageY: oT,  snapNy: ny + (oT  - tB),  prio: 0 },
            ];
            for (const c of yCases) {
                if (Math.abs(c.ref - c.ot) < threshold) recordH(c.pageY, oL, oR, c.snapNy, c.prio);
            }
        });

        // ── 2b. User guides (dragged out from the rulers) — elements snap to them too.
        //       Guide coordinates are page-space CSS px = mm × (720/210), the same space as
        //       tL/tT, so we can compare directly. priority 1 so guides win over edge snaps.
        const userGuides = (rulerState && rulerState.guides) ? rulerState.guides : null;
        if (userGuides) {
            for (const gu of userGuides) {
                const gpx = gu.mm * RULER_BASE_MM;
                if (gu.axis === "v") {
                    const cx = [
                        { ref: tCX, snapNx: nx + (gpx - tCX) },
                        { ref: tL,  snapNx: nx + (gpx - tL) },
                        { ref: tR,  snapNx: nx + (gpx - tR) },
                    ];
                    for (const c of cx) if (Math.abs(c.ref - gpx) < threshold) recordV(gpx, tT, tB, c.snapNx, 1);
                } else {
                    const cy = [
                        { ref: tCY, snapNy: ny + (gpx - tCY) },
                        { ref: tT,  snapNy: ny + (gpx - tT) },
                        { ref: tB,  snapNy: ny + (gpx - tB) },
                    ];
                    for (const c of cy) if (Math.abs(c.ref - gpx) < threshold) recordH(gpx, tL, tR, c.snapNy, 1);
                }
            }
        }

        // ── 3. Render the consolidated guides — short lines spanning only the
        //       involved elements, with a 6 px overshoot for visual clarity.
        const overshoot = 6;
        for (const [pageX, { yTop, yBottom }] of vMatches) {
            renderVGuide(pageEl, pageX, yTop - overshoot, yBottom - yTop + overshoot * 2);
        }
        for (const [pageY, { xLeft, xRight }] of hMatches) {
            renderHGuide(pageEl, pageY, xLeft - overshoot, xRight - xLeft + overshoot * 2);
        }

        return { snapX, snapY };
    }

    let guideEls = [];
    function clearGuides() {
        guideEls.forEach(g => g.remove());
        guideEls = [];
    }
    function renderVGuide(pageEl, pageX, top, height) {
        const g = document.createElement("div");
        g.className = "smart-guide v";
        // Sub-pixel positioning (centered on the half-pixel) keeps the 1-px line crisp.
        g.style.cssText =
            `position:absolute;left:${pageX - 0.5}px;top:${top}px;` +
            `width:1px;height:${height}px;` +
            `background:var(--smart-guide,#ff2d92);z-index:25;pointer-events:none;`;
        pageEl.appendChild(g);
        guideEls.push(g);
    }
    function renderHGuide(pageEl, pageY, left, width) {
        const g = document.createElement("div");
        g.className = "smart-guide h";
        g.style.cssText =
            `position:absolute;top:${pageY - 0.5}px;left:${left}px;` +
            `height:1px;width:${width}px;` +
            `background:var(--smart-guide,#ff2d92);z-index:25;pointer-events:none;`;
        pageEl.appendChild(g);
        guideEls.push(g);
    }

    function applyResize(a, dx, dy) {
        let x = a.origX, y = a.origY, w = a.origW, h = a.origH;
        const minW = 2 * mm, minH = 2 * mm;
        if (a.handle.includes("e")) w = Math.max(minW, a.origW + dx);
        if (a.handle.includes("s")) h = Math.max(minH, a.origH + dy);
        if (a.handle.includes("w")) {
            const newW = Math.max(minW, a.origW - dx);
            x = a.origX + (a.origW - newW);
            w = newW;
        }
        if (a.handle.includes("n")) {
            const newH = Math.max(minH, a.origH - dy);
            y = a.origY + (a.origH - newH);
            h = newH;
        }
        x = snap(x, a.gridPx, a.snap);
        y = snap(y, a.gridPx, a.snap);
        w = snap(w, a.gridPx, a.snap);
        h = snap(h, a.gridPx, a.snap);
        // Band confinement — Telerik style. Clamp the element so the bounding box stays
        // inside .band-content. If the user wants a taller element they must grow the
        // band first via its bottom-edge resize handle.
        const limits = getBandLimits(a.element);
        if (limits) {
            if (x < 0) { w = Math.max(minW, w + x); x = 0; }
            if (y < 0) { h = Math.max(minH, h + y); y = 0; }
            if (x + w > limits.width)  w = Math.max(minW, limits.width  - x);
            if (y + h > limits.height) h = Math.max(minH, limits.height - y);
        }
        a.element.style.left = `${x}px`;
        a.element.style.top  = `${y}px`;
        a.element.style.width  = `${w}px`;
        a.element.style.height = `${h}px`;
    }

    function onPointerUp(ev) {
        const a = state.active;
        if (!a) return;
        document.removeEventListener("pointermove", onPointerMove);
        const pageEl = root.querySelector(".page");
        clearGuides();
        const m = getElementMetrics(a.element);
        state.active = null;

        // If pointer never crossed the dead-zone the element's metrics are still its
        // origin values — treat this as a plain click (selection only) and skip the
        // round-trip to the server. Sending a no-op gesture otherwise triggers spurious
        // server-side logic (e.g. auto-grow re-evaluation) on every click.
        const unchanged = m.x === a.origX && m.y === a.origY
                       && (a.kind !== "resize" || (m.w === a.origW && m.h === a.origH));
        if (unchanged) return;

        // The synthetic click after pointerup would collapse the group to its leader.
        if (a.others?.length) {
            const keepSelection = event => event.stopPropagation();
            a.element.addEventListener("click", keepSelection, { capture: true, once: true });
            setTimeout(() => a.element.removeEventListener("click", keepSelection, true), 0);
        }

        const payload = {
            kind: a.kind,
            elementId: a.elementId,
            bandKind: a.bandKind,
            xMm: px2mm(m.x),
            yMm: px2mm(m.y),
            widthMm: px2mm(m.w),
            heightMm: px2mm(m.h),
        };
        if (state.dotnetRef) {
            payload.siblings = (a.others || []).map(o => {
                const om = getElementMetrics(o.el);
                return { kind: "move", elementId: o.elementId, bandKind: o.bandKind,
                    xMm: px2mm(om.x), yMm: px2mm(om.y) };
            });
            function restore() {
                a.element.style.left = a.origX + "px";
                a.element.style.top = a.origY + "px";
                if (a.kind === "resize") {
                    a.element.style.width = a.origW + "px";
                    a.element.style.height = a.origH + "px";
                }
                for (const o of a.others || []) {
                    o.el.style.left = o.origX + "px";
                    o.el.style.top = o.origY + "px";
                }
            }
            state.dotnetRef.invokeMethodAsync("OnGestureCommit", payload)
                .then(accepted => { if (!accepted) restore(); })
                .catch(err => { restore(); console.warn("[designer] gesture commit failed", err); });
        }
    }

    // ───── 2. HTML5 drag/drop from toolbox to canvas ────────────────────────────
    // Per-item wiring (rarely needed — kept for API compatibility). The toolbox markup
    // already has draggable="true" and data-kind, so the delegated handler below catches
    // every dragstart without needing attachToolbox() calls from .NET.
    function setupToolboxDrag(item, kind) {
        item.setAttribute("draggable", "true");
        if (kind && !item.dataset.kind) item.dataset.kind = kind;
        listen(item, "dragstart", ev => {
            ev.dataTransfer.setData("application/x-omni-toolbox-kind", item.dataset.kind || kind);
            ev.dataTransfer.effectAllowed = "copy";
            item.classList.add("is-drag-source");
        });
        listen(item, "dragend", () => item.classList.remove("is-drag-source"));
    }

    // ───── Preview-mode keyboard scroll ──────────────────────────────────────────
    // When the user is inside the preview region (.preview-scroll is rendered), arrow
    // keys / PageUp / PageDown / Home / End scroll the paper rectangle — same behaviour
    // as Acrobat, Foxit, and the SSRS Report Viewer. The handler is gated so it doesn't
    // hijack the design-mode arrow-key move of selected elements.
    listen(document, "keydown", ev => {
        const preview = root.querySelector(".preview-scroll");
        if (!preview) return;                                  // not in preview mode
        if (ev.ctrlKey || ev.metaKey || ev.altKey) return;     // leave shortcuts alone
        // Don't fight inputs / editors that might be focused (export filename prompts, etc.)
        if (ev.target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor')) return;

        const lineStep = 60;                                   // px per arrow press
        const pageStep = preview.clientHeight - 40;            // overlap of 40 px like PDF viewers
        let dx = 0, dy = 0, absolute = null;

        switch (ev.key) {
            case "ArrowUp":    dy = -lineStep; break;
            case "ArrowDown":  dy = +lineStep; break;
            case "ArrowLeft":  dx = -lineStep; break;
            case "ArrowRight": dx = +lineStep; break;
            case "PageUp":     dy = -pageStep; break;
            case "PageDown":   dy = +pageStep; break;
            case " ":          dy = ev.shiftKey ? -pageStep : +pageStep; break; // Space / Shift+Space
            case "Home":       absolute = { top: 0,                     left: 0 }; break;
            case "End":        absolute = { top: preview.scrollHeight,  left: 0 }; break;
            default: return;
        }
        ev.preventDefault();
        if (absolute) {
            preview.scrollTo({ ...absolute, behavior: "smooth" });
        } else {
            preview.scrollBy({ left: dx, top: dy, behavior: "smooth" });
        }
    }, { capture: true });

    // ───── Ctrl+Wheel → zoom; bare wheel → normal scroll inside the canvas ────
    // The browser default for Ctrl+Wheel is "zoom the whole page" — which is wrong inside
    // an authoring tool. Capture it on the canvas-scroll host and route through OnZoomDelta
    // on the .NET side so the designer's State.Zoom advances. Bare wheel is left alone so
    // the canvas-scroll container handles native vertical scroll.
    listen(document, "wheel", ev => {
        if (!ev.ctrlKey && !ev.metaKey) return;
        const host = ev.target?.closest?.("[data-omni-zoom-host]");
        if (!host) return;
        ev.preventDefault();   // suppress browser zoom
        // deltaY > 0 = wheel down = zoom out. Step proportional to wheel speed.
        // Math.sign keeps it predictable across trackpads vs mouse wheels.
        const direction = ev.deltaY > 0 ? -1 : +1;
        const step = ev.shiftKey ? 0.25 : 0.10;
        if (state.dotnetRef) {
            const stage = host.querySelector(".canvas-stage");
            if (stage) {
                const before = stage.getBoundingClientRect();
                const x = (ev.clientX - before.left) / before.width;
                const y = (ev.clientY - before.top) / before.height;
                anchorZoom(stage, () => {
                    const after = stage.getBoundingClientRect();
                    host.scrollBy(after.left + x * after.width - ev.clientX, after.top + y * after.height - ev.clientY);
                });
            }
            state.dotnetRef.invokeMethodAsync("OnZoomDelta", direction * step)
                .catch(err => console.warn("[designer] zoom delta failed", err));
        }
    }, { passive: false });

    // ───── Text fields keep their keys ──────────────────────────────────────────
    // A key typed in a text field belongs to the field: Backspace erases a character, arrows move the caret, Ctrl+Z
    // undoes typing. The root's .NET keyboard handler cannot see the event target, so it is told when focus enters
    // or leaves a text field and skips the canvas shortcuts (Delete, arrows, Ctrl+Z…) meanwhile — before this,
    // Backspace in the property grid deleted the selected element. Checkboxes and buttons are not text fields:
    // Ctrl+Z after ticking one still undoes it. Only transitions are sent, not every focus change.
    function isTextField(target) {
        const field = target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor, .monaco-host');
        if (!field) return false;
        if (field.tagName !== "INPUT") return true;
        return !/^(checkbox|radio|button|submit|reset|file|color|range|image)$/i.test(field.type);
    }
    let focusInTextField = false;
    listen(document, "focusin", ev => {
        const inField = isTextField(ev.target);
        if (inField === focusInTextField || !state.dotnetRef) return;
        focusInTextField = inField;
        state.dotnetRef.invokeMethodAsync("OnTextFieldFocusChanged", inField)
            .catch(err => console.warn("[designer] field focus notification failed", err));
    });

    // ───── Browser-shortcut interceptor ─────────────────────────────────────────
    // Blazor's @onkeydown processes the event AFTER the browser's default, so the browser's own action for a
    // shortcut the Designer owns must be cancelled here, at the capture phase. Save, open, print, palette and
    // shortcuts work from anywhere in the Designer, text fields included; select-all and duplicate only outside a
    // text field, where Ctrl+A must keep selecting the field's text.
    listen(document, "keydown", ev => {
        if (!ev.target?.closest?.(".report-designer")) return;
        if (!(ev.ctrlKey || ev.metaKey) || ev.altKey) return;
        const k = ev.key.toLowerCase();
        // Browser would otherwise save the page, open a file, print the page, focus the address bar.
        const designerWide = k === "s" || k === "o" || k === "p" || k === "k" || k === "/";
        // Browser would otherwise select the whole page, bookmark it.
        const canvasOnly = k === "a" || k === "d";
        if (designerWide || (canvasOnly && !isTextField(ev.target))) {
            ev.preventDefault();
        }
    }, { capture: true });

    // ───── Keep keyboard focus on the designer host ───────────────────────────
    // Every shortcut (Delete, arrows, Ctrl+Z…) reaches Blazor via the @onkeydown on the
    // .report-designer host, which only fires when focus is inside that subtree. Clicking a
    // NON-focusable canvas element (an SVG node) drops focus to <body>, so Delete then did
    // nothing. After any pointerdown on a non-editable designer surface, pull focus back to the
    // host (deferred past the browser's own focus/blur).
    listen(document, "pointerdown", ev => {
        const host = ev.target?.closest?.(".report-designer");
        if (!host) return;
        // Canvas drag and marquee handlers cancel the browser's normal focus transfer.
        const active = document.activeElement;
        if (active?.matches(".inline-editor") && !active.parentElement.contains(ev.target)) active.blur();
        if (ev.target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor, .monaco-host')) return;
        later(() => {
            if (!host.contains(document.activeElement)) {
                try { host.focus({ preventScroll: true }); } catch { /* host gone */ }
            }
        }, 0);
    }, { capture: true });

    // ───── Context menu (right-click on element / band / page) ─────────────────
    // Delegated handler. Determines what was clicked from the closest matching element
    // and dispatches to the .NET side via OnContextMenuRequest. The browser's own context
    // menu is suppressed only for our specific targets — other right-clicks (link, image
    // outside canvas, devtools needs) keep their native menus.
    listen(document, "contextmenu", ev => {
        if (!state.dotnetRef) return;
        const tgt = ev.target?.closest?.(".el[data-element-id], .band-content[data-band-kind], .band-strip, .page");
        if (!tgt) return;
        ev.preventDefault();
        let target, id = null;
        if (tgt.matches(".el[data-element-id]")) {
            target = "element";
            id = tgt.dataset.elementId;
        } else if (tgt.classList.contains("band-strip")) {
            target = "band";
            id = tgt.closest(".band")?.dataset?.bandKind || null;
        } else if (tgt.matches(".band-content[data-band-kind]")) {
            target = "band";
            id = tgt.dataset.bandKind;
        } else {
            target = "page";
        }
        state.dotnetRef.invokeMethodAsync("OnContextMenuRequest", target, id, ev.clientX, ev.clientY)
            .catch(err => console.warn("[designer] context menu open failed", err));
    });

    // Delegated dragstart for every toolbox item. The Razor markup emits
    // `<div class="tbx-item" draggable="true" data-kind="...">` so a single document-level
    // listener handles all items — present and future — without needing per-item interop.
    // Items marked `aria-disabled="true"` (the "(em breve)" placeholders) are skipped.
    listen(document, "dragstart", ev => {
        const item = ev.target.closest?.('.tbx-item[draggable="true"][data-kind]');
        if (!item) return;
        if (item.getAttribute("aria-disabled") === "true") { ev.preventDefault(); return; }
        ev.dataTransfer.setData("application/x-omni-toolbox-kind", item.dataset.kind);
        ev.dataTransfer.effectAllowed = "copy";
        item.classList.add("is-drag-source");
    });
    listen(document, "dragend", ev => {
        const item = ev.target.closest?.('.tbx-item');
        if (item) item.classList.remove("is-drag-source");
    });

    // Delegated dragstart for fields in DataSourcesTree. Reads data-field-name + companion
    // data-source-name/data-ambiguous from the DOM each drag so renames take effect without
    // a re-attach. The qualified form "Source.Field" only flies when ambiguous; otherwise
    // single-source reports keep their natural short "Field" token.
    listen(document, "dragstart", ev => {
        const item = ev.target?.closest?.('.is-field[draggable="true"][data-field-name]');
        if (!item) return;
        const fieldName = item.dataset.fieldName;
        const sourceName = item.dataset.sourceName || "";
        const ambiguous = item.dataset.ambiguous === "1";
        // Token that the .NET drop handler will wrap inside {Fields.<token>}.
        const token = ambiguous && sourceName ? `${sourceName}.${fieldName}` : fieldName;
        ev.dataTransfer.setData("application/x-omni-field", token);
        // Always include the source name so receivers (selection, smart inserts) know the origin
        // even in unambiguous drops.
        if (sourceName) ev.dataTransfer.setData("application/x-omni-field-source", sourceName);
        ev.dataTransfer.effectAllowed = "copy";
    });

    // Blazor can reuse a band node for a different band when the report changes.
    // Resolve the live target for each event, including drops over child elements.
    function dropZone(ev) {
        const types = ev.dataTransfer?.types;
        if (!types?.includes("application/x-omni-toolbox-kind") && !types?.includes("application/x-omni-field")) return null;
        return ev.target.closest?.(".band-content[data-band-kind]");
    }

    listen(root, "dragover", ev => {
        const band = dropZone(ev);
        if (!band) return;
        ev.preventDefault();
        ev.dataTransfer.dropEffect = "copy";
        band.classList.add("is-drop-target");
    });

    listen(root, "dragleave", ev => {
        const band = ev.target.closest?.(".band-content.is-drop-target");
        if (band && !band.contains(ev.relatedTarget)) band.classList.remove("is-drop-target");
    });

    listen(root, "drop", ev => {
        const band = dropZone(ev);
        if (!band) return;
        ev.preventDefault();
        band.classList.remove("is-drop-target");
        if (!state.dotnetRef) return;

        const rect = band.getBoundingClientRect();
        const zoom = getCanvasZoom();
        const position = {
            bandKind: band.dataset.bandKind,
            xMm: px2mm((ev.clientX - rect.left) / zoom),
            yMm: px2mm((ev.clientY - rect.top) / zoom),
        };
        const kind = ev.dataTransfer.getData("application/x-omni-toolbox-kind");
        const fieldName = ev.dataTransfer.getData("application/x-omni-field");
        if (kind) {
            state.dotnetRef.invokeMethodAsync("OnToolboxDrop", { kind, ...position })
                .catch(err => console.warn("[designer] toolbox drop failed", err));
        } else if (fieldName) {
            state.dotnetRef.invokeMethodAsync("OnFieldDrop", { fieldName, ...position })
                .catch(err => console.warn("[designer] field drop failed", err));
        }
    });

    function setupFieldDrag(element, fieldName) {
        element.setAttribute("draggable", "true");
        listen(element, "dragstart", ev => {
            ev.dataTransfer.setData("application/x-omni-field", fieldName);
            ev.dataTransfer.effectAllowed = "copy";
        });
    }

    // ───── 2b. Band resize (drag bottom edge) ───────────────────────────────────
    function setupBandResize(handle, bandKind) {
        // Pointer events MUST be captured by the handle, but it overlaps band-content's
        // position:relative box. Set inline z-index to win the stacking battle.
        handle.style.zIndex = "20";
        handle.style.cursor = "ns-resize";

        // Visual feedback on hover so users discover the resize affordance.
        listen(handle, "pointerenter", () => {
            handle.style.background = "var(--selection-soft, rgba(59,130,246,0.10))";
            handle.style.boxShadow = "inset 0 -2px 0 var(--selection, #3B82F6)";
        });
        listen(handle, "pointerleave", () => {
            if (!handle.classList.contains("is-dragging")) {
                handle.style.background = "transparent";
                handle.style.boxShadow = "none";
            }
        });

        listen(handle, "pointerdown", ev => {
            if (ev.button !== 0) return;
            ev.preventDefault();
            ev.stopPropagation();
            const bandEl = handle.closest(".band");
            if (!bandEl) {
                console.warn("[designer] band-resize handle has no .band ancestor");
                return;
            }
            handle.classList.add("is-dragging");
            handle.setPointerCapture?.(ev.pointerId);

            const startY = ev.clientY;
            // Read CSS-pixel height from inline style — zoom-independent. Using
            // getBoundingClientRect would give viewport pixels (scaled), causing band
            // resize to overshoot at zoom > 1.
            const origHeightPx = parseFloat(bandEl.style.height) || bandEl.getBoundingClientRect().height;

            // Floor: never shrink below the bottom of the lowest .el child. Matches the
            // server-side clamp in OnBandResize. Computing it on the client avoids letting
            // the user drag visually below the limit (which then fails to "snap back" if
            // the C# state value didn't change and Blazor skips the re-render diff).
            function computeFloorPx() {
                let floor = 2 * mm;
                bandEl.querySelectorAll(":scope > .band-content > .el").forEach(el => {
                    const top = parseFloat(el.style.top) || 0;
                    const h   = parseFloat(el.style.height) || 0;
                    if (top + h > floor) floor = top + h;
                });
                return floor;
            }

            function onMove(e) {
                const dy = (e.clientY - startY) / getCanvasZoom();
                const nh = Math.max(computeFloorPx(), origHeightPx + dy);
                bandEl.style.height = `${nh}px`;
            }
            function onUp() {
                document.removeEventListener("pointermove", onMove);
                document.removeEventListener("pointerup",   onUp);
                handle.classList.remove("is-dragging");
                handle.style.background = "transparent";
                handle.style.boxShadow = "none";
                // Read CSS pixels from inline style — same reason as origHeightPx.
                const finalCss = parseFloat(bandEl.style.height) || (bandEl.getBoundingClientRect().height / getCanvasZoom());
                if (state.dotnetRef) {
                    state.dotnetRef.invokeMethodAsync("OnBandResize", {
                        bandKind, heightMm: px2mm(finalCss),
                    }).catch(err => console.warn("[designer] band resize commit failed", err));
                }
            }
            listen(document, "pointermove", onMove);
            listen(document, "pointerup",   onUp, { once: true });
        });
    }

    // ───── 2c. Marquee multi-select on the page background ─────────────────────
    // Marquee fires whenever the user clicks on empty space — that includes the page
    // background, the margins guide, AND empty area INSIDE any band-content. The only
    // targets that block the marquee are actual elements (.el) and the band-resize
    // handle (which has its own gesture) and the band-strip label.
    function setupPageMarquee(pageEl) {
        let marquee = null;
        let startX = 0, startY = 0;
        let started = false;

        function isEmptyCanvasTarget(target) {
            if (!target) return false;
            // Climb a few levels to see if we're inside an interactive element first.
            let el = target;
            while (el && el !== pageEl) {
                if (el.classList) {
                    if (el.classList.contains("el")) return false;              // element body
                    if (el.classList.contains("handle")) return false;          // resize handle
                    if (el.classList.contains("band-strip")) return false;      // label strip
                    if (el.classList.contains("band-resize")) return false;     // band-bottom resize
                    if (el.classList.contains("fx-badge")) return false;
                    // SubDetail "Data Member" caption row — has a <select> dropdown that
                    // must receive its native click. Without this exclusion the page-level
                    // pointerdown handler calls preventDefault and the dropdown never opens.
                    if (el.classList.contains("band-caption-row")) return false;
                }
                // Also exempt anything inside a native <select> / <option> / <optgroup> —
                // those are interactive controls regardless of which container they live in.
                if (el.tagName === "SELECT" || el.tagName === "OPTION" || el.tagName === "OPTGROUP") {
                    return false;
                }
                el = el.parentElement;
            }
            // Allow start on the page surface, page-margins overlay, band itself,
            // or band-content (the band's interior).
            return true;
        }

        listen(pageEl, "pointerdown", ev => {
            if (ev.button !== 0) return;
            if (!isEmptyCanvasTarget(ev.target)) return;
            ev.preventDefault();

            // The marquee div lives inside pageEl, which is inside the scaled .canvas-stage,
            // so the marquee renders scaled. Track positions in CSS pixels (viewport / zoom)
            // so style.left/top/width/height we assign match the cursor visually at any zoom.
            const rect = pageEl.getBoundingClientRect();
            const z = getCanvasZoom();
            startX = (ev.clientX - rect.left) / z;
            startY = (ev.clientY - rect.top) / z;
            started = false; // becomes true once the user moves more than 3 px (CSS)

            listen(document, "pointermove", onMarqueeMove);
            listen(document, "pointerup",   onMarqueeUp, { once: true });
        });

        function ensureMarquee() {
            if (marquee) return;
            marquee = document.createElement("div");
            marquee.className = "marquee";
            marquee.style.cssText =
                `position:absolute;left:${startX}px;top:${startY}px;width:0;height:0;` +
                `border:1px dashed var(--selection,#3B82F6);` +
                `background:var(--selection-soft,rgba(59,130,246,0.10));` +
                `pointer-events:none;z-index:35;`;
            pageEl.appendChild(marquee);
        }

        function onMarqueeMove(e) {
            const rect = pageEl.getBoundingClientRect();
            const z = getCanvasZoom();
            const x = (e.clientX - rect.left) / z;
            const y = (e.clientY - rect.top) / z;
            const dx = Math.abs(x - startX);
            const dy = Math.abs(y - startY);
            if (!started) {
                if (dx < 3 && dy < 3) return; // ignore micro-jiggle clicks
                started = true;
                ensureMarquee();
            }
            const left = Math.min(x, startX);
            const top  = Math.min(y, startY);
            const w = Math.abs(x - startX);
            const h = Math.abs(y - startY);
            marquee.style.left = `${left}px`;
            marquee.style.top  = `${top}px`;
            marquee.style.width  = `${w}px`;
            marquee.style.height = `${h}px`;
        }

        function onMarqueeUp(ev) {
            document.removeEventListener("pointermove", onMarqueeMove);
            // Even very small drags (3-5 px) ended with the browser firing a synthesised
            // `click` event AFTER pointerup. That click bubbles into Blazor's @onclick on
            // .band-content / .page → ClearSelection runs → erases the selection we just
            // computed. Swallow exactly one upcoming click on this page.
            if (started) {
                let consumed = false;
                const swallow = (e) => {
                    if (consumed) return;
                    consumed = true;
                    e.stopPropagation();
                    e.preventDefault();
                    pageEl.removeEventListener("click", swallow, true);
                };
                listen(pageEl, "click", swallow, true);
                // If the browser doesn't fire a click (drag was long enough to cancel it),
                // remove the handler after a short window so it doesn't eat a legitimate
                // later click. 100ms is well past Chrome/Firefox's click-synthesis delay.
                later(() => {
                    if (!consumed) pageEl.removeEventListener("click", swallow, true);
                }, 100);
            }
            if (!started) {
                // Empty pointerdown without drag → clear selection (canvas click).
                if (state.dotnetRef) {
                    state.dotnetRef.invokeMethodAsync("OnMarqueeSelect", [])
                        .catch(() => {});
                }
                return;
            }
            if (!marquee) return;

            const rect = marquee.getBoundingClientRect();
            const ids = [];
            pageEl.querySelectorAll(".el[data-element-id]").forEach(el => {
                const er = el.getBoundingClientRect();
                // Element counts as selected if it INTERSECTS the marquee rect.
                if (er.right >= rect.left && er.left <= rect.right &&
                    er.bottom >= rect.top && er.top <= rect.bottom) {
                    ids.push(el.dataset.elementId);
                }
            });
            marquee.remove();
            marquee = null;
            started = false;
            if (state.dotnetRef) {
                state.dotnetRef.invokeMethodAsync("OnMarqueeSelect", ids)
                    .catch(err => console.warn("[designer] marquee select failed", err));
            }
        }
    }

    function setupMobileWorkspace() {
        const stage = root.querySelector(".canvas-stage");
        const host = root.querySelector(".canvas-scroll");
        if (!stage || !host) return;
        const measure = new ResizeObserver(sizeZoomBox);
        measure.observe(stage);
        const scale = new MutationObserver(sizeZoomBox);
        scale.observe(stage, { attributes: true, attributeFilter: ["style"] });
        lifetime.signal.addEventListener("abort", () => { measure.disconnect(); scale.disconnect(); });
        sizeZoomBox();

        const sheets = new ResizeObserver(() => {
            if (!root.classList.contains("phone")) return;
            const panel = [...root.querySelectorAll(".workspace > aside")].find(n => n.offsetHeight);
            const height = panel && !root.classList.contains("short-screen") ? panel.offsetHeight : 0;
            host.style.setProperty("--sheet-inset", height + "px");
            if (height) window.omniDesigner.revealAboveSheet(root);
        });
        root.querySelectorAll(".workspace > aside").forEach(n => sheets.observe(n));
        lifetime.signal.addEventListener("abort", () => sheets.disconnect());

        const viewport = window.visualViewport;
        function updateViewport() {
            const active = root.contains(document.activeElement) && isTextField(document.activeElement);
            const bottom = viewport ? viewport.height + viewport.offsetTop : window.innerHeight;
            const inset = active && root.classList.contains("phone")
                ? Math.max(0, root.getBoundingClientRect().bottom - bottom) : 0;
            root.style.setProperty("--keyboard", inset + "px");
        }
        if (viewport) {
            listen(viewport, "resize", updateViewport);
            listen(viewport, "scroll", updateViewport);
        }
        listen(root, "focusin", updateViewport);
        listen(root, "focusout", () => later(updateViewport, 0));

        const fingers = new Map();
        let drag, pinch, hold, lastTap, suppressUntil = 0;
        function cancelEdit() {
            const a = state.active;
            if (!a) return;
            document.removeEventListener("pointermove", onPointerMove);
            document.removeEventListener("pointerup", onPointerUp);
            for (const item of [a, ...(a.others || [])]) {
                const el = item.element || item.el;
                el.style.left = item.origX + "px";
                el.style.top = item.origY + "px";
                if (item.origW != null) {
                    el.style.width = item.origW + "px";
                    el.style.height = item.origH + "px";
                }
            }
            clearGuides();
            state.active = null;
        }
        function pair() {
            const [a, b] = fingers.values();
            return { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2,
                distance: Math.max(1, Math.hypot(a.x - b.x, a.y - b.y)) };
        }
        function paintZoom(zoom) {
            stage.style.transform = "scale(" + zoom.toFixed(4) + ")";
            sizeZoomBox();
        }
        listen(root, "pointerdown", e => {
            if (!host.contains(e.target) || e.button !== 0 || e.target.closest(".inline-frame,input,textarea,button")) return;
            const hand = root.classList.contains("pan-mode");
            if (!hand && e.pointerType !== "touch") return;
            clearTimeout(hold);
            suppressUntil = 0;
            fingers.set(e.pointerId, { x: e.clientX, y: e.clientY });
            if (fingers.size > 1) {
                e.stopPropagation();
                cancelEdit();
                drag = null;
                if (fingers.size === 2) {
                    const center = pair(), bounds = stage.getBoundingClientRect();
                    pinch = { ...center, zoom: getCanvasZoom(), left: bounds.left, top: bounds.top };
                }
                return;
            }
            const item = e.target.closest(".el");
            const edit = !hand && item?.classList.contains("is-selected") &&
                !item.classList.contains("is-locked") && !elementOptions.get(item)?.locked;
            drag = { x: e.clientX, y: e.clientY, left: host.scrollLeft, top: host.scrollTop,
                item, edit, hand, moved: false, handle: e.target.closest(".handle") };
            if (!edit) e.stopPropagation();
            const contextTarget = item || e.target.closest(".band-strip,.band,.page");
            if (!hand && contextTarget && !drag.handle) {
                hold = setTimeout(() => {
                    if (!drag || drag.moved || !contextTarget.isConnected) return;
                    cancelEdit();
                    drag.moved = true;
                    contextTarget.dispatchEvent(new MouseEvent("contextmenu", { bubbles: true, cancelable: true,
                        clientX: e.clientX, clientY: e.clientY }));
                }, 550);
            }
        }, true);
        listen(document, "pointermove", e => {
            if (!fingers.has(e.pointerId)) return;
            fingers.set(e.pointerId, { x: e.clientX, y: e.clientY });
            if (pinch && fingers.size >= 2) {
                const p = pair();
                const z = Math.max(.25, Math.min(4, pinch.zoom * p.distance / pinch.distance));
                paintZoom(z);
                const box = stage.getBoundingClientRect();
                host.scrollBy(box.left + (pinch.x - pinch.left) * z / pinch.zoom - p.x,
                    box.top + (pinch.y - pinch.top) * z / pinch.zoom - p.y);
                return;
            }
            if (!drag) return;
            const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
            if (!drag.moved && Math.hypot(dx, dy) < 5) { e.stopImmediatePropagation(); return; }
            drag.moved = true;
            clearTimeout(hold);
            if (!drag.edit) host.scrollTo(drag.left - dx, drag.top - dy);
        }, true);
        function finish(e) {
            const cancelled = e.type === "pointercancel";
            if (cancelled && state.active && host.contains(state.active.element)) cancelEdit();
            if (!fingers.delete(e.pointerId)) return;
            clearTimeout(hold);
            if (pinch || drag?.moved || drag?.hand || cancelled || !drag) {
                suppressUntil = performance.now() + 450;
                lastTap = null;
            } else if (drag.item && !drag.handle) {
                if (lastTap?.item === drag.item && performance.now() - lastTap.time < 440) {
                    drag.item.dispatchEvent(new MouseEvent("dblclick", { bubbles: true, cancelable: true }));
                    suppressUntil = performance.now() + 450;
                    lastTap = null;
                } else lastTap = { item: drag.item, time: performance.now() };
            }
            if (pinch && fingers.size < 2) {
                if (cancelled) paintZoom(pinch.zoom);
                else state.dotnetRef?.invokeMethodAsync("CommitTouchZoom", getCanvasZoom()).catch(() => {});
                pinch = null;
            }
            drag = null;
        }
        listen(document, "pointerup", finish, true);
        listen(document, "pointercancel", finish, true);
        listen(host, "click", e => {
            if (performance.now() < suppressUntil) { e.stopPropagation(); e.preventDefault(); }
        }, true);
        lifetime.signal.addEventListener("abort", () => clearTimeout(hold));

        listen(root, "keydown", e => {
            const grip = e.target.closest(".sheet-grip");
            if (!grip || !["ArrowUp", "ArrowDown"].includes(e.key)) return;
            e.preventDefault();
            const sheet = grip.closest("aside");
            const current = sheet.offsetHeight / sheet.parentElement.clientHeight;
            const size = e.key === "ArrowUp" ? (current < .43 ? 55 : 90) : (current > .73 ? 55 : 30);
            sheet.parentElement.style.setProperty("--sheet-height", size + "%");
            grip.setAttribute("aria-valuenow", size);
        });
        listen(root, "pointerdown", e => {
            const grip = e.target.closest(".sheet-grip");
            if (!grip) return;
            const sheet = grip.closest("aside");
            const workspace = sheet.parentElement;
            const start = e.clientY, height = sheet.offsetHeight;
            grip.setPointerCapture(e.pointerId);
            grip.onpointermove = event => {
                const percent = (height + start - event.clientY) / workspace.clientHeight * 100;
                workspace.style.setProperty("--sheet-height", Math.max(30, Math.min(95, percent)) + "%");
            };
            grip.onlostpointercapture = () => {
                grip.onpointermove = null;
                const value = sheet.offsetHeight / workspace.clientHeight;
                const size = value < .43 ? 30 : value < .73 ? 55 : 90;
                workspace.style.setProperty("--sheet-height", size + "%");
                grip.setAttribute("aria-valuenow", size);
            };
        });
    }

    // One navigation tree serves the horizontal bar and the compact disclosure.
    function setupMainMenu() {
        const header = root.querySelector(".topbar");
        const toggle = header?.querySelector(".main-menu-toggle");
        const nav = header?.querySelector(".menu");
        if (!nav || !toggle) return;
        const compact = () => toggle.offsetWidth > 0;
        const expanded = () => toggle.getAttribute("aria-expanded") === "true";
        const current = () => nav.querySelector(".menu-item[aria-expanded=true]");
        const groups = () => [...nav.querySelectorAll(".menu-item")];
        const actions = host => [...host.querySelectorAll(".dropdown-item:not(:disabled)")];
        let pending = null;
        let wasCompact = compact();

        function close(restore = false) {
            pending = null;
            const trigger = current();
            if (trigger) dismissDropdowns();
            toggle.setAttribute("aria-expanded", "false");
            if (restore) (compact() ? toggle : trigger)?.focus();
        }

        function layout() {
            const small = compact();
            if (wasCompact !== small) {
                const focused = nav.contains(document.activeElement) || document.activeElement === toggle;
                close();
                if (focused) (small ? toggle : groups()[0])?.focus();
                wasCompact = small;
            }
            const bounds = root.getBoundingClientRect();
            const available = Math.min(bounds.bottom, window.innerHeight) - header.getBoundingClientRect().bottom - 6;
            header.style.setProperty("--menu-space", Math.max(0, available) + "px");
            const panel = nav.querySelector(".dropdown-panel");
            if (!panel) return;
            const trigger = current();
            if (!trigger) return;
            if (!small) {
                const x = trigger.getBoundingClientRect().left;
                panel.style.left = Math.min(0, bounds.right - x - panel.offsetWidth - 6) + "px";
            } else {
                nav.scrollTop = trigger.parentElement.offsetTop - 4;
            }
            if (pending?.trigger === trigger) {
                actions(trigger.parentElement).at(pending.index)?.focus();
                pending = null;
            }
        }

        const observer = new MutationObserver(layout);
        observer.observe(nav, { childList: true, subtree: true });
        const resize = new ResizeObserver(layout);
        resize.observe(root);
        listen(window, "resize", layout);
        lifetime.signal.addEventListener("abort", () => { resize.disconnect(); observer.disconnect(); });
        layout();

        listen(toggle, "click", event => {
            if (expanded()) close(true);
            else {
                toggle.setAttribute("aria-expanded", "true");
                nav.scrollTop = 0;
                if (event.detail === 0) groups()[0]?.focus();
            }
        });
        listen(document, "pointerdown", event => {
            if (expanded() && !nav.contains(event.target) && !toggle.contains(event.target)) close();
        }, true, true);
        listen(header, "focusout", event => {
            if (event.relatedTarget && !nav.contains(event.relatedTarget) && !toggle.contains(event.relatedTarget)
                && (expanded() || current())) close();
        });
        listen(nav, "pointerover", event => {
            const trigger = event.target.closest(".menu-item");
            if (event.pointerType === "mouse" && !compact() && trigger && current() && current() !== trigger) {
                trigger.click();
            }
        });
        listen(nav, "click", event => {
            if (event.target.closest("button.dropdown-item:not(:disabled)")) {
                if (compact()) toggle.focus();
                toggle.setAttribute("aria-expanded", "false");
            }
        });
        listen(nav, "change", event => {
            if (event.target.matches("input[type=file]")) close(true);
        });

        listen(header, "keydown", event => {
            const key = event.key;
            const target = event.target;
            const host = target.closest(".dropdown-host");
            const trigger = host?.querySelector(".menu-item");
            const action = target.closest(".dropdown-item");
            if (target === toggle && (key === "ArrowDown" || key === "ArrowUp")) {
                toggle.setAttribute("aria-expanded", "true");
                groups().at(key === "ArrowDown" ? 0 : -1)?.focus();
            } else if (key === "Escape" && (current() || expanded())) {
                if (compact() && current()) {
                    current().focus();
                    dismissDropdowns();
                } else close(true);
            } else if (target.matches("label[role=button]") && (key === "Enter" || key === " ")) {
                target.querySelector("input")?.click();
            } else if (trigger && ["ArrowRight", "ArrowLeft", "ArrowDown", "ArrowUp", "Home", "End"].includes(key)) {
                const vertical = key === "ArrowDown" || key === "ArrowUp";
                const edge = key === "Home" || key === "End";
                const step = key === "ArrowUp" || key === "ArrowLeft" ? -1 : 1;
                if (vertical && !action && !compact() && !current()) {
                    pending = { trigger, index: step === 1 ? 0 : -1 };
                    trigger.click();
                } else if (compact() && key === "ArrowRight" && !current()) {
                    pending = { trigger, index: 0 };
                    trigger.click();
                } else if (compact() && key === "ArrowLeft" && current()) {
                    current().focus();
                    dismissDropdowns();
                } else {
                    const inPanel = (vertical || edge) && (action || (trigger === current() && !edge));
                    const list = inPanel ? actions(host) : groups();
                    const index = list.indexOf(inPanel ? action : trigger);
                    const next = list[key === "Home" ? 0 : key === "End" ? list.length - 1 :
                        index < 0 ? (step > 0 ? 0 : list.length - 1) : (index + step + list.length) % list.length];
                    if (next) {
                        next.focus();
                        if (!inPanel && current() && current() !== next) {
                            if (compact()) dismissDropdowns();
                            else {
                                if (action) pending = { trigger: next, index: 0 };
                                next.click();
                            }
                        }
                    }
                }
            } else return;
            event.preventDefault();
            event.stopPropagation();
        }, true);
    }

    // ───── 2e. Outside-click listener for dropdown menus ───────────────────────
    const openDropdowns = new Set();
    function dismissDropdowns() {
        const refs = Array.from(openDropdowns);
        openDropdowns.clear();
        refs.forEach(ref => ref.invokeMethodAsync("CloseFromOutside").catch(() => {}));
    }
    function setupOutsideClick() {
        if (setupOutsideClick._installed) return;
        setupOutsideClick._installed = true;
        listen(document, "pointerdown", ev => {
            // If the click hits an open dropdown or context menu, let its own handler run.
            let el = ev.target;
            while (el) {
                if (el.classList && (el.classList.contains("dropdown-host") ||
                                     el.classList.contains("dropdown-panel") ||
                                     el.classList.contains("ctx-menu"))) {
                    return;
                }
                el = el.parentElement;
            }
            // Click was outside any open dropdown → close them all.
            dismissDropdowns();
        }, true, true);
        listen(root, "focusout", ev => {
            const host = ev.target.closest?.(".export-split .dropdown-host");
            if (host && ev.relatedTarget && !host.contains(ev.relatedTarget) &&
                host.querySelector(".split-toggle[aria-expanded=true]")) {
                dismissDropdowns();
            }
        });
    }

    // ───── 3. Theme toggle ──────────────────────────────────────────────────────
    function setTheme(theme) {
        root.setAttribute("data-theme", theme || "light");
    }

    function getTheme() {
        return root.getAttribute("data-theme") || "light";
    }

    // Binds resize handles (.handle.nw, .n, .ne, .e, .se, .s, .sw, .w) inside an element.
    // Idempotent — each handle is flagged after binding so MutationObserver re-triggers don't
    // stack listeners. Handles are dynamic: they only exist while the element is selected.
    function bindHandles(element, opts) {
        element.querySelectorAll(".handle").forEach(h => {
            if (h.dataset.omniHandleBound) return;
            const dir = (h.className.match(/handle\s+(nw|n|ne|e|se|s|sw|w)/) || [])[1];
            if (!dir) return;
            h.dataset.omniHandleBound = "1";
            listen(h, "pointerdown", ev => {
                ev.stopPropagation();
                if (ev.button !== 0) return;
                if ((elementOptions.get(element) || opts).locked) return;
                startElementResize(ev, element, dir, elementOptions.get(element) || opts);
            });
        });
    }

    // ───── 3.x. Panel splitters (resize left/right panels by dragging the .split-handle) ─
    //
    // The workspace is a CSS Grid `grid-template-columns: <left> 1fr <right>` (defaults
    // 240px / 1fr / 300px). Each panel has a `.split-handle.left|.right` strip that the user
    // grabs to resize. We override `grid-template-columns` inline on the workspace element
    // and persist the width in localStorage so layout choices survive page reloads.
    //
    // Why workspace-level (not panel-level width)? CSS Grid resolves the 1fr middle column
    // from the remaining space — pushing the side panels via grid-template avoids any race
    // between the panel's own width and the canvas region.
    const SPLITTER_STORAGE_KEY = "omniDesigner.splitterWidths." + root.dataset.preferences;
    const SPLITTER_MIN = 180;   // px — below this the panel becomes effectively unusable
    const SPLITTER_MAX_PCT = 0.45; // never let one side panel exceed 45% of the viewport
    function readSplitterStorage() {
        try {
            const raw = localStorage.getItem(SPLITTER_STORAGE_KEY);
            if (!raw) return null;
            const parsed = JSON.parse(raw);
            return (parsed && typeof parsed === "object") ? parsed : null;
        } catch { return null; }
    }
    function writeSplitterStorage(widths) {
        try { localStorage.setItem(SPLITTER_STORAGE_KEY, JSON.stringify(widths)); }
        catch { /* quota / privacy mode — non-fatal */ }
    }
    function applySplitterWidths(workspace, left, right) {
        workspace.style.setProperty("--panel-left", left + "px");
        workspace.style.setProperty("--panel-right", right + "px");
        workspace.querySelector(".split-handle.right")?.setAttribute("aria-valuenow", Math.round(left));
        workspace.querySelector(".split-handle.left")?.setAttribute("aria-valuenow", Math.round(right));
    }
    function currentSplitterWidths(workspace) {
        // Parse the live computed columns rather than the inline style — gives correct
        // numbers even on first drag before any inline override.
        const cs = getComputedStyle(workspace);
        const cols = cs.gridTemplateColumns.split(/\s+/).filter(Boolean);
        const left = parseFloat(cols[0]) || 240;
        const right = parseFloat(cols[cols.length - 1]) || 300;
        return { left, right };
    }
    function bootstrapSplitterWidths() {
        const workspace = root.querySelector(".workspace");
        if (!workspace) return;
        const saved = readSplitterStorage();
        if (saved && Number.isFinite(saved.left) && Number.isFinite(saved.right)) {
            applySplitterWidths(workspace, saved.left, saved.right);
        }
    }
    // Restore persisted widths before the first paint — even if delegation runs later.
    if (document.readyState === "loading") {
        listen(document, "DOMContentLoaded", bootstrapSplitterWidths, { once: true });
    } else {
        bootstrapSplitterWidths();
    }
    // Delegated splitter drag — works for any .split-handle that exists or appears later
    // (Blazor re-renders the panels often). Single document-level listener, idempotent.
    if (!root.dataset.omniSplitterBound) {
        root.dataset.omniSplitterBound = "1";
        listen(root, "keydown", event => {
            const handle = event.target.closest(".split-handle");
            if (!handle || !["ArrowLeft", "ArrowRight", "Home"].includes(event.key)) return;
            event.preventDefault();
            event.stopPropagation();
            const workspace = handle.closest(".workspace");
            const widths = currentSplitterWidths(workspace);
            const left = handle.classList.contains("right");
            const side = left ? "left" : "right";
            const delta = (event.key === "ArrowLeft" ? -1 : 1) * (left ? 1 : -1) * (event.shiftKey ? 40 : 10);
            widths[side] = event.key === "Home" ? (left ? 240 : 300)
                : Math.max(SPLITTER_MIN, Math.min(workspace.clientWidth * (left ? .32 : .36), widths[side] + delta));
            applySplitterWidths(workspace, widths.left, widths.right);
            writeSplitterStorage(widths);
        });
        listen(document, "pointerdown", ev => {
            const handle = ev.target?.closest?.(".split-handle");
            if (!handle || ev.button !== 0) return;
            const workspace = root.querySelector(".workspace");
            if (!workspace) return;
            ev.preventDefault();
            ev.stopPropagation();
            const side = handle.classList.contains("left") ? "left" : "right";
            const { left: leftStart, right: rightStart } = currentSplitterWidths(workspace);
            const startX = ev.clientX;
            const maxPx = workspace.clientWidth * SPLITTER_MAX_PCT;
            handle.classList.add("is-dragging");
            root.classList.add("is-splitting");

            // Capture pointer so we still receive move events even when the cursor escapes
            // the thin handle hot-zone (common when dragging fast).
            try { handle.setPointerCapture(ev.pointerId); } catch { /* old browsers */ }

            const onMove = e => {
                const dx = e.clientX - startX;
                let nextLeft = leftStart;
                let nextRight = rightStart;
                if (side === "right") {
                    // Right edge of the LEFT panel — moving right grows the panel.
                    nextLeft = Math.max(SPLITTER_MIN, Math.min(maxPx, leftStart + dx));
                } else {
                    // Left edge of the RIGHT panel — moving right shrinks the right panel.
                    nextRight = Math.max(SPLITTER_MIN, Math.min(maxPx, rightStart - dx));
                }
                applySplitterWidths(workspace, nextLeft, nextRight);
            };
            const onUp = () => {
                document.removeEventListener("pointermove", onMove);
                document.removeEventListener("pointerup", onUp);
                document.removeEventListener("pointercancel", onUp);
                handle.classList.remove("is-dragging");
                root.classList.remove("is-splitting");
                try { handle.releasePointerCapture(ev.pointerId); } catch { /* ignore */ }
                writeSplitterStorage(currentSplitterWidths(workspace));
            };
            listen(document, "pointermove", onMove);
            listen(document, "pointerup", onUp, { once: true });
            listen(document, "pointercancel", onUp, { once: true });
        });

        // Double-click resets the involved side to its default — matches VS Code / GitLens UX.
        listen(document, "dblclick", ev => {
            const handle = ev.target?.closest?.(".split-handle");
            if (!handle) return;
            const workspace = root.querySelector(".workspace");
            if (!workspace) return;
            const side = handle.classList.contains("left") ? "left" : "right";
            const cur = currentSplitterWidths(workspace);
            applySplitterWidths(workspace,
                side === "right" ? 240 : cur.left,
                side === "left"  ? 300 : cur.right);
            writeSplitterStorage(currentSplitterWidths(workspace));
        });
    }

    // ───── 3.y. Collapsible groups (toolbox + property grid sections + sidebar trees) ───
    //
    // Many UI groups have a `.chev` (chevron) inside their header. Clicking the header
    // should toggle visibility of the next-sibling content container. The Razor templates
    // render the chevrons but never wired the click — this delegated listener fills the gap
    // for every existing or future header without per-component plumbing.
    //
    // Convention: a "collapsible header" is any element with class `.tb-group-h`,
    // `.prop-section-head` or `.outline-section-head`. Adding the class
    // `is-collapsed` to the header hides every sibling up to the next header (CSS rule below).
    if (!root.dataset.omniCollapsibleBound) {
        root.dataset.omniCollapsibleBound = "1";
        const COLLAPSE_SELECTORS = [".tb-group-h", ".prop-section-head:not(summary)", ".outline-section-head"];
        listen(document, "click", ev => {
            // Don't swallow clicks on inner controls (buttons, inputs) inside the header.
            const interactive = ev.target?.closest?.("input, select, button:not(.collapse-toggle), textarea, a");
            if (interactive) return;
            for (const sel of COLLAPSE_SELECTORS) {
                const head = ev.target?.closest?.(sel);
                if (!head) continue;
                if (head.closest(".expression-filtered")) return;
                head.classList.toggle("is-collapsed");
                // Reflect on the chevron icon: down → right when collapsed.
                const chev = head.querySelector(".chev");
                if (chev) {
                    chev.style.transform = head.classList.contains("is-collapsed")
                        ? "rotate(-90deg)" : "";
                }
                return;
            }
        });
    }

    // ───── 3.z. Rulers (horizontal + vertical) ─────────────────────────────────
    // Viewport-fixed canvas rulers, the standard report-designer behaviour (DevExpress,
    // Telerik, Stimulsoft): they don't scroll with the page — instead, on every scroll /
    // zoom / resize / mouse-move they MEASURE the live page element (#designerPage) and
    // redraw ticks so "0 cm" sits exactly on the paper's top-left corner wherever it is on
    // screen. This makes them correct under any zoom, scroll position, and the page's
    // centered (margin:auto) layout. Features: 1 cm majors with cm labels, 2 mm minors, a
    // live mouse-position marker on both axes, and shading of the current selection's extent.
    const RULER_BASE_MM = 720 / 210; // px per mm at zoom 1 (matches --mm / --page-w)
    let rulerState = null;

    // Display units. major/minorMm = tick spacing; label() formats a mm value in the unit.
    const RULER_UNITS = {
        cm: { majorMm: 10,   minorMm: 2,        label: mm => trimNum(mm / 10),   abbr: "cm"  },
        mm: { majorMm: 10,   minorMm: 2,        label: mm => trimNum(mm),        abbr: "mm"  },
        in: { majorMm: 25.4, minorMm: 25.4 / 8, label: mm => trimNum(mm / 25.4), abbr: "in" },
    };
    function trimNum(v) { return String(Math.round(v * 100) / 100); }

    function cssVarValue(name, fallback) {
        const v = getComputedStyle(root).getPropertyValue(name).trim();
        return v || fallback;
    }

    function setupRulers(hCanvas, vCanvas, scrollEl) {
        if (!scrollEl) return;
        // Re-attach cleanly if called again for a different scroll host (e.g. component remount).
        if (rulerState && rulerState.scrollEl === scrollEl) { rulerState.schedule(); return; }
        teardownRulers();

        const st = {
            hCanvas, vCanvas, scrollEl,
            mouseX: null, mouseY: null, raf: 0,
            unit: "cm",
            guides: [],   // [{ axis:'v'|'h', mm, el }]
            tip: null,
        };

        function schedule() {
            if (st.raf) return;
            st.raf = requestAnimationFrame(() => { st.raf = 0; drawAll(); });
        }

        function pageEl() { return root.querySelector("[data-designer-page]"); }
        function pageRect() { const p = pageEl(); return p ? p.getBoundingClientRect() : null; }
        function pxPerMm() { return RULER_BASE_MM * getCanvasZoom(); }

        function clientToPageMm(clientX, clientY) {
            const pr = pageRect();
            if (!pr) return null;
            const k = pxPerMm();
            return { x: (clientX - pr.left) / k, y: (clientY - pr.top) / k };
        }
        function pageSizeMm() {
            const pr = pageRect(); const k = pxPerMm();
            return pr ? { w: pr.width / k, h: pr.height / k } : { w: 0, h: 0 };
        }

        // ── Guides (dragged out from the rulers; live in #designerPage page-space) ──
        function positionGuide(g) {
            if (!g.el) return;
            const px = g.mm * RULER_BASE_MM; // unscaled page px — the stage transform scales it
            if (g.axis === "v") g.el.style.left = px + "px";
            else g.el.style.top = px + "px";
        }
        function bindGuide(g) {
            listen(g.el, "pointerdown", ev => {
                if (ev.button !== 0) return;
                ev.preventDefault();
                ev.stopPropagation(); // keep the page marquee from starting
                startGuideDrag(g, ev);
            });
            listen(g.el, "dblclick", ev => { ev.stopPropagation(); removeGuide(g); schedule(); });
        }
        // Self-healing render: recreates a guide div only if Blazor's re-render removed it.
        function renderGuides() {
            const p = pageEl();
            if (!p) return;
            for (const g of st.guides) {
                if (!g.el || !g.el.isConnected || g.el.parentElement !== p) {
                    g.el = document.createElement("div");
                    g.el.className = "omni-guide " + g.axis;
                    p.appendChild(g.el);
                    bindGuide(g);
                }
                positionGuide(g);
            }
        }
        function removeGuide(g) {
            const i = st.guides.indexOf(g);
            if (i >= 0) st.guides.splice(i, 1);
            g.el?.remove();
            hideTip();
        }
        function startGuideDrag(g, ev) {
            const onMove = e => {
                const m = clientToPageMm(e.clientX, e.clientY);
                if (!m) return;
                const size = pageSizeMm();
                let v = g.axis === "v" ? m.x : m.y;
                v = Math.max(0, Math.min(v, g.axis === "v" ? size.w : size.h));
                g.mm = v;
                positionGuide(g);
                showTip(g, e.clientX, e.clientY);
            };
            const onUp = e => {
                document.removeEventListener("pointermove", onMove);
                hideTip();
                const pr = pageRect();
                // Drag a guide off the relevant paper edge to delete it (Photoshop behaviour).
                const kill = !pr || (g.axis === "v"
                    ? (e.clientX < pr.left - 6 || e.clientX > pr.right + 6)
                    : (e.clientY < pr.top - 6 || e.clientY > pr.bottom + 6));
                if (kill) removeGuide(g);
                schedule();
            };
            listen(document, "pointermove", onMove);
            listen(document, "pointerup", onUp, { once: true });
        }
        // Pointer-down on a ruler creates a guide (perpendicular axis) and starts dragging it.
        // A plain click (no drag) drops it at the clicked coordinate.
        function beginGuideCreate(axis, ev) {
            if (ev.button !== 0) return;
            ev.preventDefault();
            const m = clientToPageMm(ev.clientX, ev.clientY);
            const g = { axis, mm: m ? Math.max(0, axis === "v" ? m.x : m.y) : 0, el: null };
            st.guides.push(g);
            renderGuides();
            startGuideDrag(g, ev);
            showTip(g, ev.clientX, ev.clientY);
        }

        function showTip(g, clientX, clientY) {
            if (!st.tip) {
                st.tip = document.createElement("div");
                st.tip.className = "omni-guide-tip";
                root.appendChild(st.tip);
            }
            const u = RULER_UNITS[st.unit] || RULER_UNITS.cm;
            st.tip.textContent = u.label(g.mm) + " " + u.abbr;
            st.tip.style.left = (clientX + 14) + "px";
            st.tip.style.top = (clientY + 14) + "px";
            st.tip.style.display = "block";
        }
        function hideTip() { if (st.tip) st.tip.style.display = "none"; }

        // ── Drawing ─────────────────────────────────────────────────────────────
        function selectionSpan(isH) {
            const els = root.querySelectorAll("[data-designer-page] .el.is-selected");
            if (!els.length) return null;
            let lo = Infinity, hi = -Infinity;
            els.forEach(el => {
                const r = el.getBoundingClientRect();
                if (isH) { lo = Math.min(lo, r.left); hi = Math.max(hi, r.right); }
                else { lo = Math.min(lo, r.top); hi = Math.max(hi, r.bottom); }
            });
            return hi > lo ? { lo, hi } : null;
        }

        function drawAll() {
            sizeZoomBox();   // reserva (via margem) a caixa escalada p/ o scroll no zoom
            const pr = pageRect();
            const k = pxPerMm();
            drawAxis(hCanvas, true, pr, k);
            drawAxis(vCanvas, false, pr, k);
            renderGuides();
        }

        function drawAxis(canvas, isH, pr, k) {
            if (!canvas) return;
            const rect = canvas.getBoundingClientRect();
            if (rect.width < 1 || rect.height < 1) return; // hidden (e.g. preview mode)
            const dpr = window.devicePixelRatio || 1;
            canvas.width = Math.round(rect.width * dpr);
            canvas.height = Math.round(rect.height * dpr);
            const ctx = canvas.getContext("2d");
            if (!ctx) return;
            ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
            ctx.clearRect(0, 0, rect.width, rect.height);

            const thickness = isH ? rect.height : rect.width;
            const lenPx = isH ? rect.width : rect.height;
            const canvasStart = isH ? rect.left : rect.top;
            const pageStart = pr ? (isH ? pr.left : pr.top) : canvasStart;
            const originPx = pageStart - canvasStart; // local px where page coordinate 0 sits

            // Selection extent shading (drawn first, behind the ticks).
            const span = selectionSpan(isH);
            if (span) {
                ctx.fillStyle = cssVarValue("--selection-soft", "rgba(59,130,246,0.14)");
                const a = span.lo - canvasStart, b = span.hi - canvasStart;
                if (isH) ctx.fillRect(a, 0, b - a, thickness);
                else ctx.fillRect(0, a, thickness, b - a);
            }

            const u = RULER_UNITS[st.unit] || RULER_UNITS.cm;
            const tickColor = cssVarValue("--ruler-tick", "#A8A395");
            const textColor = cssVarValue("--ruler-text", "#6B675D");
            ctx.strokeStyle = tickColor;
            ctx.lineWidth = 1;
            ctx.font = "8px ui-monospace, SFMono-Regular, Menlo, Consolas, monospace";
            ctx.textBaseline = "alphabetic";

            // Iterate by integer minor-tick index so inch fractions stay exact.
            const ratio = Math.max(1, Math.round(u.majorMm / u.minorMm));
            const i0 = Math.floor(((0 - originPx) / k) / u.minorMm) - 1;
            const i1 = Math.ceil(((lenPx - originPx) / k) / u.minorMm) + 1;

            ctx.beginPath();
            for (let i = i0; i <= i1; i++) {
                const p = originPx + (i * u.minorMm) * k;
                if (p < -1 || p > lenPx + 1) continue;
                const major = (i % ratio) === 0;
                const tl = major ? thickness * 0.55 : thickness * 0.30;
                const q = Math.round(p) + 0.5; // crisp 1px line
                if (isH) { ctx.moveTo(q, thickness); ctx.lineTo(q, thickness - tl); }
                else { ctx.moveTo(thickness, q); ctx.lineTo(thickness - tl, q); }
            }
            ctx.stroke();

            // Labels at non-negative majors, formatted in the active unit.
            ctx.fillStyle = textColor;
            for (let i = i0; i <= i1; i++) {
                if (i % ratio !== 0) continue;
                const mmv = i * u.minorMm;
                if (mmv < 0) continue;
                const p = originPx + mmv * k;
                if (p < 6 || p > lenPx) continue;
                const label = u.label(mmv);
                if (isH) {
                    ctx.fillText(label, Math.round(p) + 2, 9);
                } else {
                    ctx.save();
                    ctx.translate(9, Math.round(p) - 2);
                    ctx.rotate(-Math.PI / 2);
                    ctx.fillText(label, 0, 0);
                    ctx.restore();
                }
            }

            // Live mouse-position marker.
            const mpos = isH ? st.mouseX : st.mouseY;
            if (mpos != null) {
                const local = mpos - canvasStart;
                if (local >= 0 && local <= lenPx) {
                    ctx.strokeStyle = cssVarValue("--accent", "#C2410C");
                    ctx.beginPath();
                    const q = Math.round(local) + 0.5;
                    if (isH) { ctx.moveTo(q, 0); ctx.lineTo(q, thickness); }
                    else { ctx.moveTo(0, q); ctx.lineTo(thickness, q); }
                    ctx.stroke();
                }
            }
        }

        st.schedule = schedule;
        st.draw = drawAll;
        st.onScroll = () => schedule();
        st.onMove = e => { st.mouseX = e.clientX; st.mouseY = e.clientY; schedule(); };
        st.onLeave = () => { st.mouseX = null; st.mouseY = null; schedule(); };
        st.onWinResize = () => schedule();
        st.onHDown = e => beginGuideCreate("v", e); // horizontal ruler → vertical guide
        st.onVDown = e => beginGuideCreate("h", e); // vertical ruler → horizontal guide

        listen(scrollEl, "scroll", st.onScroll, { passive: true });
        listen(scrollEl, "pointermove", st.onMove, { passive: true });
        listen(scrollEl, "pointerleave", st.onLeave, { passive: true });
        listen(window, "resize", st.onWinResize, { passive: true });
        if (hCanvas) { listen(hCanvas, "pointerdown", st.onHDown); hCanvas.style.cursor = "ew-resize"; }
        if (vCanvas) { listen(vCanvas, "pointerdown", st.onVDown); vCanvas.style.cursor = "ns-resize"; }
        if (typeof ResizeObserver !== "undefined") {
            st.ro = new ResizeObserver(() => schedule());
            st.ro.observe(scrollEl);
            if (hCanvas) st.ro.observe(hCanvas);
            if (vCanvas) st.ro.observe(vCanvas);
        }
        rulerState = st;
        schedule();
    }

    function teardownRulers() {
        const st = rulerState;
        if (!st) return;
        try {
            st.scrollEl.removeEventListener("scroll", st.onScroll);
            st.scrollEl.removeEventListener("pointermove", st.onMove);
            st.scrollEl.removeEventListener("pointerleave", st.onLeave);
            window.removeEventListener("resize", st.onWinResize);
            st.hCanvas?.removeEventListener("pointerdown", st.onHDown);
            st.vCanvas?.removeEventListener("pointerdown", st.onVDown);
            st.ro?.disconnect();
            if (st.raf) cancelAnimationFrame(st.raf);
            st.guides.forEach(g => g.el?.remove());
            st.tip?.remove();
        } catch { /* best-effort cleanup */ }
        rulerState = null;
    }

    // ───── 4. Public API ────────────────────────────────────────────────────────
    return {
        dispose() {
            root.closeFontPicker?.(false);
            root.closeColorPicker?.(false);
            lifetime.abort();
            teardownRulers();
            for (const observer of observers.values()) observer.disconnect();
            removedNodes.disconnect();
            for (const controller of elementLifetimes.values()) controller.abort();
            elementLifetimes.clear();
            for (const timer of timers) clearTimeout(timer);
            observers.clear(); timers.clear(); openDropdowns.clear();
            state.active = null; state.dotnetRef = null;
        },
        openFile() { root.querySelector("[data-designer-open]")?.click(); },
        register(dotnetRef) { state.dotnetRef = dotnetRef; setupMainMenu(); setupMobileWorkspace(); },
        unregister() { state.dotnetRef = null; },

        attachElement(element, options) {
            if (!element) return;
            const opts = options || { snap: true, snapMm: 1, locked: false };
            elementOptions.set(element, opts);
            // Element-level pointerdown: idempotent — guard with a dataset flag so re-calls
            // (after Blazor re-renders the element subtree) don't stack duplicate listeners.
            if (!element.dataset.omniMoveBound) {
                element.dataset.omniMoveBound = "1";
                listen(element, "pointerdown", ev => {
                    if (ev.target.closest?.(".inline-frame, .handle")) return;
                    if (ev.button !== 0) return;
                    // Shift- or Ctrl/Cmd-click toggles multi-selection (industry standard).
                    // Both keys delegate to the same .NET method — selection semantics are
                    // identical from the server's perspective; the modifier just signals
                    // "add to selection" instead of "set selection".
                    if ((ev.shiftKey || ev.ctrlKey || ev.metaKey) && state.dotnetRef) {
                        state.dotnetRef.invokeMethodAsync("OnShiftClickElement", element.dataset.elementId)
                            .catch(err => console.warn("[designer] shift/ctrl-click failed", err));
                        return;
                    }
                    if ((elementOptions.get(element) || opts).locked) return; // locked elements ignore drag
                    startElementMove(ev, element, elementOptions.get(element) || opts);
                });
            }
            // Handles only exist while the element is selected — Blazor creates them on demand.
            // Use a MutationObserver to bind whenever new .handle children appear; the observer
            // is itself one-per-element via a dataset flag.
            bindHandles(element, opts);
            if (!element.dataset.omniHandleObserver) {
                element.dataset.omniHandleObserver = "1";
                const mo = new MutationObserver(() => bindHandles(element, opts));
                mo.observe(element, { childList: true, subtree: true });
                observers.set(element, mo);
            }
        },

        attachToolbox(item, kind)               { setupToolboxDrag(item, kind); },
        attachField(element, fieldName)         { setupFieldDrag(element, fieldName); },
        attachBandResize(handle, bandKind)      { setupBandResize(handle, bandKind); },
        attachPageMarquee(pageEl)               { setupPageMarquee(pageEl); },
        attachRulers(hCanvas, vCanvas, scrollEl){ setupRulers(hCanvas, vCanvas, scrollEl); },
        refreshRulers()                         { rulerState?.schedule?.(); },
        setSnap(enabled)                        { snapEnabled = !!enabled; },
        setRulerUnit(unit)                      { if (rulerState && RULER_UNITS[unit]) { rulerState.unit = unit; rulerState.schedule(); } },
        detachRulers()                          { teardownRulers(); },
        registerOutsideClick(dotnetRef) {
            setupOutsideClick();
            openDropdowns.clear();
            openDropdowns.add(dotnetRef);
        },

        positionContextMenu(menu, x, y) {
            const bounds = menu.getBoundingClientRect();
            menu.style.left = Math.max(8, Math.min(x, window.innerWidth - bounds.width - 8)) + "px";
            menu.style.top = Math.max(8, Math.min(y, window.innerHeight - bounds.height - 8)) + "px";
        },

        setTheme,
        getTheme,
        toggleTheme() {
            const cur = getTheme();
            setTheme(cur === "dark" ? "light" : "dark");
            return getTheme();
        },

        // Focus shim — needed so global keyboard shortcuts work inside WebView.
        focus(rootEl) { rootEl?.focus?.(); },
        focusInline(input) {
            if (!input) return;
            input.addEventListener("keydown", ev => {
                if (ev.isComposing) {
                    ev.stopPropagation();
                    return;
                }
                if (ev.key === "Enter" && !ev.shiftKey) ev.preventDefault();
                if (ev.key === "F5" || ((ev.ctrlKey || ev.metaKey) && ["p", "s"].includes(ev.key.toLowerCase()))) {
                    input.blur();
                }
                if (ev.key === "F8") {
                    const button = input.parentElement.querySelector(".inline-fx");
                    if (!button) return;
                    ev.preventDefault();
                    ev.stopPropagation();
                    button.click();
                }
            });
            input.focus({ preventScroll: true });
            input.select();
        },
    };
    }
    function rootOf(element) { return element?.closest?.(".report-designer") || null; }
    function resolve(args) {
        for (const arg of args) { const root = rootOf(arg); if (root) return root; }
        const roots = document.querySelectorAll(".report-designer");
        if (roots.length === 1) return roots[0];
        throw new Error("An explicit designer root is required.");
    }
    function instance(root) {
        let value = instances.get(root);
        if (!value) { value = createInstance(root); instances.set(root, value); }
        return value;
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

    // The popup lives in the top layer, so scrollable panels cannot clip it.
    function openFontPicker(host, model) {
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

    const colorPickerUrl = new URL("colorPicker.js", document.currentScript?.src || document.baseURI).href;
    const api = {
        openFontPicker,
        async openColorPicker(host, model) {
            const picker = await import(colorPickerUrl);
            picker.open(host, model);
        },
        stepOutline(tree, id, offset) {
            const rows = [...tree.querySelectorAll("[data-outline-id]")];
            const index = rows.findIndex(row => row.dataset.outlineId === id);
            if (index >= 0) rows[index + offset]?.querySelector(".outline-label")?.focus();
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
            instance(rootOf(root) || root).register(reference);
        },
        unregister(root) {
            root = rootOf(root) || root;
            if (!root) return;
            root.workspaceObserver?.disconnect();
            instances.get(root)?.dispose();
            instances.delete(root);
        }
    };
    for (const method of ["attachElement", "attachToolbox", "attachField", "attachBandResize", "attachPageMarquee", "attachRulers", "focus", "focusInline", "openFile", "positionContextMenu", ...scoped]) {
        api[method] = (...args) => {
            const root = resolve(args);
            if (scoped.has(method) && rootOf(args.at(-1))) args.pop();
            return instance(root)[method](...args);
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
