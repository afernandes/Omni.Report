export function createMobileWorkspace({
    root, listen, lifetime, later, state, elementOptions,
    getCanvasZoom, sizeZoomBox, isTextField, clearGuides, onPointerMove, onPointerUp
}) {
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
            if (!host.contains(e.target) || e.button !== 0 || e.target.closest(".inline-frame,.tablix-surface,input,textarea,button")) return;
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

    return { setupMobileWorkspace };
}
