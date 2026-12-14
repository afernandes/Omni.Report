export function bindSplitters({ root, listen }) {
    // Panel splitters (resize left/right panels by dragging the .split-handle)
    //
    // The workspace is a CSS Grid `grid-template-columns: <left> 1fr <right>` (defaults
    // 240px / 1fr / 300px). Each panel has a `.split-handle.left|.right` strip that the user
    // grabs to resize. We override `grid-template-columns` inline on the workspace element
    // and persist the width in localStorage so layout choices survive page reloads.
    //
    // Why workspace-level (not panel-level width)? CSS Grid resolves the 1fr middle column
    // from the remaining space — pushing the side panels via grid-template avoids any race
    // between the panel's own width and the canvas region.
    const SPLITTER_STORAGE_KEY = "omniDesigner.splitterWidths." + root.dataset.preferences;
    const SPLITTER_MIN = 180;   // px — below this the panel becomes effectively unusable
    const SPLITTER_MAX_PCT = 0.45; // never let one side panel exceed 45% of the viewport
    function readSplitterStorage() {
        try {
            const raw = localStorage.getItem(SPLITTER_STORAGE_KEY);
            if (!raw) return null;
            const parsed = JSON.parse(raw);
            return (parsed && typeof parsed === "object") ? parsed : null;
        } catch { return null; }
    }
    function writeSplitterStorage(widths) {
        try { localStorage.setItem(SPLITTER_STORAGE_KEY, JSON.stringify(widths)); }
        catch { /* quota / privacy mode — non-fatal */ }
    }
    function applySplitterWidths(workspace, left, right) {
        workspace.style.setProperty("--panel-left", left + "px");
        workspace.style.setProperty("--panel-right", right + "px");
        workspace.querySelector(".split-handle.right")?.setAttribute("aria-valuenow", Math.round(left));
        workspace.querySelector(".split-handle.left")?.setAttribute("aria-valuenow", Math.round(right));
    }
    function currentSplitterWidths(workspace) {
        // Parse the live computed columns rather than the inline style — gives correct
        // numbers even on first drag before any inline override.
        const cs = getComputedStyle(workspace);
        const cols = cs.gridTemplateColumns.split(/\s+/).filter(Boolean);
        const left = parseFloat(cols[0]) || 240;
        const right = parseFloat(cols[cols.length - 1]) || 300;
        return { left, right };
    }
    function bootstrapSplitterWidths() {
        const workspace = root.querySelector(".workspace");
        if (!workspace) return;
        const saved = readSplitterStorage();
        if (saved && Number.isFinite(saved.left) && Number.isFinite(saved.right)) {
            applySplitterWidths(workspace, saved.left, saved.right);
        }
    }
    // Restore persisted widths before the first paint — even if delegation runs later.
    if (document.readyState === "loading") {
        listen(document, "DOMContentLoaded", bootstrapSplitterWidths, { once: true });
    } else {
        bootstrapSplitterWidths();
    }
    // Delegated splitter drag — works for any .split-handle that exists or appears later
    // (Blazor re-renders the panels often). Single document-level listener, idempotent.
    listen(root, "keydown", event => {
        const handle = event.target.closest(".split-handle");
        if (!handle || !["ArrowLeft", "ArrowRight", "Home"].includes(event.key)) return;
        event.preventDefault();
        event.stopPropagation();
        const workspace = handle.closest(".workspace");
        const widths = currentSplitterWidths(workspace);
        const left = handle.classList.contains("right");
        const side = left ? "left" : "right";
        const delta = (event.key === "ArrowLeft" ? -1 : 1) * (left ? 1 : -1) * (event.shiftKey ? 40 : 10);
        widths[side] = event.key === "Home" ? (left ? 240 : 300)
            : Math.max(SPLITTER_MIN, Math.min(workspace.clientWidth * (left ? .32 : .36), widths[side] + delta));
        applySplitterWidths(workspace, widths.left, widths.right);
        writeSplitterStorage(widths);
    });
    listen(document, "pointerdown", ev => {
        const handle = ev.target?.closest?.(".split-handle");
        if (!handle || ev.button !== 0) return;
        const workspace = root.querySelector(".workspace");
        if (!workspace) return;
        ev.preventDefault();
        ev.stopPropagation();
        const side = handle.classList.contains("left") ? "left" : "right";
        const { left: leftStart, right: rightStart } = currentSplitterWidths(workspace);
        const startX = ev.clientX;
        const maxPx = workspace.clientWidth * SPLITTER_MAX_PCT;
        handle.classList.add("is-dragging");
        root.classList.add("is-splitting");

        // Capture pointer so we still receive move events even when the cursor escapes
        // the thin handle hot-zone (common when dragging fast).
        try { handle.setPointerCapture(ev.pointerId); } catch { /* old browsers */ }

        const onMove = e => {
            const dx = e.clientX - startX;
            let nextLeft = leftStart;
            let nextRight = rightStart;
            if (side === "right") {
                // Right edge of the LEFT panel — moving right grows the panel.
                nextLeft = Math.max(SPLITTER_MIN, Math.min(maxPx, leftStart + dx));
            } else {
                // Left edge of the RIGHT panel — moving right shrinks the right panel.
                nextRight = Math.max(SPLITTER_MIN, Math.min(maxPx, rightStart - dx));
            }
            applySplitterWidths(workspace, nextLeft, nextRight);
        };
        const onUp = () => {
            document.removeEventListener("pointermove", onMove);
            document.removeEventListener("pointerup", onUp);
            document.removeEventListener("pointercancel", onUp);
            handle.classList.remove("is-dragging");
            root.classList.remove("is-splitting");
            try { handle.releasePointerCapture(ev.pointerId); } catch { /* ignore */ }
            writeSplitterStorage(currentSplitterWidths(workspace));
        };
        listen(document, "pointermove", onMove);
        listen(document, "pointerup", onUp, { once: true });
        listen(document, "pointercancel", onUp, { once: true });
    });

    // Double-click resets the involved side to its default — matches VS Code / GitLens UX.
    listen(document, "dblclick", ev => {
        const handle = ev.target?.closest?.(".split-handle");
        if (!handle) return;
        const workspace = root.querySelector(".workspace");
        if (!workspace) return;
        const side = handle.classList.contains("left") ? "left" : "right";
        const cur = currentSplitterWidths(workspace);
        applySplitterWidths(workspace,
            side === "right" ? 240 : cur.left,
            side === "left"  ? 300 : cur.right);
        writeSplitterStorage(currentSplitterWidths(workspace));
    });
}
