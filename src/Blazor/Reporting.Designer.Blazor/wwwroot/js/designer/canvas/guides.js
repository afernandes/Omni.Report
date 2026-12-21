import { RULER_BASE_MM } from "./rulers.js";

export function createGuides({ root, offsetWithin, getGuides }) {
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
    function computeSmartGuides(target, nx, ny) {
        const local = target.closest(".group-surface");
        const pageEl = local ?? root.querySelector(".page");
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
        const userGuides = local ? [] : getGuides();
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

    return { computeSmartGuides, clearGuides };
}
