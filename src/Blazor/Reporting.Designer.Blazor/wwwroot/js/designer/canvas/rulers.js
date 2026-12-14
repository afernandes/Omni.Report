export const RULER_BASE_MM = 720 / 210; // px per mm at zoom 1 (matches --mm / --page-w)

export function createRulers({ root, listen, getCanvasZoom, sizeZoomBox }) {
    // Rulers (horizontal + vertical)
    // Viewport-fixed canvas rulers, the standard report-designer behaviour (DevExpress,
    // Telerik, Stimulsoft): they don't scroll with the page — instead, on every scroll /
    // zoom / resize / mouse-move they MEASURE the live page element (#designerPage) and
    // redraw ticks so "0 cm" sits exactly on the paper's top-left corner wherever it is on
    // screen. This makes them correct under any zoom, scroll position, and the page's
    // centered (margin:auto) layout. Features: 1 cm majors with cm labels, 2 mm minors, a
    // live mouse-position marker on both axes, and shading of the current selection's extent.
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
                startGuideDrag(g);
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
        function startGuideDrag(g) {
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
            startGuideDrag(g);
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

    function getGuides() { return rulerState?.guides; }
    function refreshRulers() { rulerState?.schedule(); }
    function setRulerUnit(unit) {
        if (!rulerState || !RULER_UNITS[unit]) return;
        rulerState.unit = unit;
        refreshRulers();
    }

    return { setupRulers, teardownRulers, refreshRulers, setRulerUnit, getGuides };
}
