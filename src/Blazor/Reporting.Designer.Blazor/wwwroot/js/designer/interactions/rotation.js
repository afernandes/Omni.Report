// All pointer geometry is in viewport pixels, so scrolling and canvas zoom need no conversion.
export function bindRotation(root, state, signal) {
    let drag;
    const pending = new WeakMap();
    const options = { capture: true, signal };
    const normalize = angle => (Math.round(angle * 100) % 36000 + 36000) % 36000 / 100;
    const selection = () => Array.from(root.querySelectorAll(".el.is-selected[data-element-id]"));
    const ids = items => items.map(item => item.dataset.elementId);
    const polar = (event, center) => Math.atan2(event.clientY - center.y, event.clientX - center.x) * 180 / Math.PI;

    function commit(items, angle) {
        return state.dotnetRef?.invokeMethodAsync("RotateSelection", ids(items), angle)
            .catch(error => { if (!signal.aborted) console.warn("[designer] rotation failed", error); });
    }

    function cancel(keepCapture = false) {
        if (!drag) return;
        const { handle, initial, pointer, frames } = drag;
        drag = null;
        for (const { content, style } of frames) content.style.cssText = style;
        handle.removeAttribute("data-dragging");
        handle.querySelector(".rotation-value").textContent = initial + "°";
        if (keepCapture !== true && handle.hasPointerCapture(pointer)) handle.releasePointerCapture(pointer);
    }

    root.addEventListener("pointerdown", event => {
        const handle = event.target.closest(".rotation-handle");
        if (!handle || event.button !== 0 || !event.isPrimary || drag || state.active) return;
        event.preventDefault();
        event.stopPropagation();
        const rect = handle.closest(".el").getBoundingClientRect();
        const center = { x: rect.left + rect.width / 2, y: rect.top + rect.height / 2 };
        const items = selection();
        const initial = Number(handle.getAttribute("aria-valuenow"));
        drag = {
            center, handle, items, initial, pointer: event.pointerId, angle: initial,
            start: polar(event, center), x: event.clientX, y: event.clientY,
            frames: items.map(item => {
                const content = item.querySelector(":scope > .el-children") ?? item.querySelector(":scope > .el-content");
                return { content, style: content.style.cssText, width: item.clientWidth, height: item.clientHeight };
            })
        };
        handle.focus({ preventScroll: true });
        handle.setPointerCapture(event.pointerId);
        handle.setAttribute("data-dragging", "");
    }, options);

    function update(event) {
        if (!drag || event.pointerId !== drag.pointer) return;
        event.stopPropagation();
        if (!drag.moved && Math.hypot(event.clientX - drag.x, event.clientY - drag.y) < 3) return;
        drag.moved = true;
        const step = Number(drag.handle.dataset.step) || (event.shiftKey ? 15 : 0);
        let angle = drag.initial + polar(event, drag.center) - drag.start;
        if (step) angle = Math.round(angle / step) * step;
        drag.angle = normalize(angle);
        const swap = drag.angle === 90 || drag.angle === 270;
        drag.handle.querySelector(".rotation-value").textContent = drag.angle + "°";
        for (const { content, width, height } of drag.frames) {
            Object.assign(content.style, {
                position: "absolute", inset: "auto", left: "50%", top: "50%",
                width: (swap ? height : width) + "px", height: (swap ? width : height) + "px",
                transform: "translate(-50%, -50%) rotate(" + drag.angle + "deg)"
            });
        }
    }

    root.addEventListener("pointermove", update, options);
    root.addEventListener("pointerup", event => {
        if (!drag || event.pointerId !== drag.pointer) return;
        update(event);
        const { items, moved, angle, initial } = drag;
        cancel();
        if (moved && angle !== initial) commit(items, angle);
        if (!moved) {
            const step = Number(event.target.closest(".rotation-handle")?.dataset.step) || 90;
            commit(items, normalize((Math.floor(initial / step) + 1) * step));
        }
    }, options);
    for (const name of ["pointercancel", "lostpointercapture"]) {
        root.addEventListener(name, event => {
            if (drag?.pointer === event.pointerId) cancel();
        }, options);
    }
    window.addEventListener("blur", cancel, { signal });
    signal.addEventListener("abort", cancel, { once: true });

    root.addEventListener("keydown", event => {
        if (drag && event.key === "Escape") {
            event.stopImmediatePropagation();
            event.preventDefault();
            // Keep capture until pointerup so the synthesized click cannot clear the selection.
            cancel(true);
            return;
        }
        const handle = event.target.closest(".rotation-handle");
        if (!handle || event.ctrlKey || event.altKey || event.metaKey) return;
        const step = Number(handle.dataset.step);
        const small = step || (event.shiftKey ? 15 : 1);
        const large = Math.max(step, 90);
        const current = pending.get(handle) ?? Number(handle.getAttribute("aria-valuenow"));
        const delta = { ArrowUp: small, ArrowRight: small, ArrowLeft: -small, ArrowDown: -small,
            PageUp: large, PageDown: -large, Home: -current, End: (360 - (step || 1)) - current,
            Enter: large, " ": large }[event.key];
        if (delta === undefined) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        if (drag) return;
        const angle = normalize(step && current % step && delta !== 0 && !["Home", "End"].includes(event.key)
            ? (delta > 0 ? Math.ceil(current / step) : Math.floor(current / step)) * step
            : current + delta);
        pending.set(handle, angle);
        commit(selection(), angle)?.finally(() => { if (pending.get(handle) === angle) pending.delete(handle); });
    }, options);
}
