import { localVector } from "./frame.js";
export function createElementGestures({ root, listen, state, elementOptions, getCanvasZoom, mm, px2mm, computeSmartGuides, clearGuides }) {
    let snapEnabled = true;
    function setSnap(enabled) { snapEnabled = !!enabled; }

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

    // Element move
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
        const [dx, dy] = localVector(a.element.closest(".band-content"),
            (ev.clientX - a.startX) / z, (ev.clientY - a.startY) / z);

        if (a.kind === "move") {
            let nx = snap(a.origX + dx, a.gridPx, a.snap);
            let ny = snap(a.origY + dy, a.gridPx, a.snap);
            // Smart-guide snap to other elements within threshold when snapping is enabled.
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
            // A frame has one local coordinate system. Restrict the shared delta before
            // moving the leader so children keep their spacing at every edge.
            if (limits && a.element.closest(".group-surface")) {
                for (const other of a.others || []) {
                    const right = other.origX + parseFloat(other.el.style.width);
                    const bottom = other.origY + parseFloat(other.el.style.height);
                    nx = Math.max(a.origX - other.origX, Math.min(nx, a.origX + limits.width - right));
                    ny = Math.max(a.origY - other.origY, Math.min(ny, a.origY + limits.height - bottom));
                }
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
        if (ev?.altKey && a.kind === "move" && !a.others?.length) {
            const surface = a.element.closest(".band-content");
            const target = document.elementsFromPoint(ev.clientX, ev.clientY)
                .find(el => el !== a.element && el.parentElement === surface && el.dataset.container);
            if (target) payload.destinationId = target.dataset.elementId;
        }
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

    return { startElementMove, bindHandles, onPointerMove, onPointerUp, setSnap };
}
