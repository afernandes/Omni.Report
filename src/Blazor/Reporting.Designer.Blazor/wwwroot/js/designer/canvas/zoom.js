export function bindZoom({ root, listen, state, anchorZoom }) {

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

    return { getCanvasZoom, sizeZoomBox, offsetWithin };
}
