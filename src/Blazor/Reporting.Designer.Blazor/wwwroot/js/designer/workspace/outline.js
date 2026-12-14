export function bindOutline({ root, listen }) {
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
}
