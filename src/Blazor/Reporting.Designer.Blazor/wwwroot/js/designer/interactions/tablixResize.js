// The preview is local to the grid. Only the final split is sent to Blazor.
export function bindTablixResize(root, signal) {
    root.addEventListener("pointerdown", event => {
        const divider = event.target.closest(".tablix-surface :is(.column-divider, .row-divider)");
        if (!divider || event.button !== 0 || !event.isPrimary) return;
        const grid = divider.closest(".cells");
        const row = divider.dataset.row !== undefined;
        const index = Number(row ? divider.dataset.row : divider.dataset.left);
        const scale = Number(divider.dataset.scale);
        const minimum = Number(divider.dataset.min);
        const headers = Array.from(grid.querySelectorAll(".axis.column"));
        const widths = headers.map(node => node.getBoundingClientRect().width);
        const pair = widths[index] + widths[index + 1];
        if (!row && !(pair > 0)) return;
        const property = row ? "gridTemplateRows" : "gridTemplateColumns";
        const guide = row ? "--guide-width" : "--guide-height";

        event.preventDefault();
        const pointer = event.pointerId;
        const controller = new AbortController();
        const options = { signal: controller.signal };
        const original = grid.style[property];
        const tracks = row ? original.split(" ") : [];
        const initial = row ? Number(divider.getAttribute("aria-valuenow")) : widths[index] / pair;
        let value = initial;
        divider.setPointerCapture(pointer);
        divider.style.setProperty(guide, (row ? grid.offsetWidth : grid.offsetHeight) + "px");
        divider.classList.add("resizing");
        const finish = commit => {
            controller.abort();
            divider.style.removeProperty(guide);
            divider.classList.remove("resizing");
            if (divider.hasPointerCapture(pointer)) divider.releasePointerCapture(pointer);
            grid.style[property] = original;
            if (!commit || Math.abs(value - initial) < 0.00001) return;
            const input = divider.querySelector("input");
            input.value = String(value);
            input.dispatchEvent(new Event("change", { bubbles: true }));
        };
        divider.addEventListener("pointermove", move => {
            if (move.pointerId !== pointer) return;
            if (row) {
                const mm = initial + (move.clientY - event.clientY) / scale;
                value = Math.max(0.1, Math.min(10000, Math.round(mm * 10) / 10));
                tracks[index + 1] = Math.max(24, value * scale) + "px";
                grid.style.gridTemplateRows = tracks.join(" ");
                return;
            }
            const next = initial + (move.clientX - event.clientX) / pair;
            value = Math.max(minimum, Math.min(1 - minimum, next));
            widths[index] = pair * value;
            widths[index + 1] = pair - widths[index];
            grid.style.gridTemplateColumns = "var(--row-axis,var(--axis)) " + widths.map(w => "minmax(0," + w + "fr)").join(" ");
        }, options);
        divider.addEventListener("pointerup", up => {
            if (up.pointerId === pointer) finish(true);
        }, options);
        divider.addEventListener("lostpointercapture", () => finish(false), options);
        divider.addEventListener("pointercancel", () => finish(false), options);
        document.addEventListener("keydown", key => {
            if (key.key === "Escape") {
                key.stopPropagation();
                finish(false);
            }
        }, { capture: true, signal: controller.signal });
        signal.addEventListener("abort", () => finish(false), options);
    }, { signal });
}
