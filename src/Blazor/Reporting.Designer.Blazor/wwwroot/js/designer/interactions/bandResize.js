export function createBandResize({ listen, state, getCanvasZoom, mm, px2mm }) {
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

    return { setupBandResize };
}
