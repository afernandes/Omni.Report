export function createMarquee({ listen, later, state, getCanvasZoom }) {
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

        function onMarqueeUp() {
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

    return { setupPageMarquee };
}
