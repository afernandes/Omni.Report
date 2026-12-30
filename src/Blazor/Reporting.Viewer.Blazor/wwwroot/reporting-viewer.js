// OmniReport.Viewer · client-side helpers.
// Loaded automatically by hosts that wire the static-web-asset:
//   <script src="_content/Reporting.Viewer.Blazor/reporting-viewer.js"></script>
window.omniViewer = window.omniViewer || {
    transfers: new Map(),
    openExcelDialog(dialog) {
        window.omniViewer.openExportDialog(dialog);
    },
    openExportDialog(dialog) {
        dialog.addEventListener("cancel", event => {
            event.preventDefault();
            dialog.querySelector("[data-dismiss]")?.click();
        });
        dialog.showModal();
        dialog.querySelector("h2").focus();
    },
    cancelOutput(id) {
        window.omniViewer.transfers.get(id)?.abort();
    },
    async readOutput(source, mimeType, signal) {
        if (!source.stream) {
            const bytes = source instanceof Uint8Array ? source : new Uint8Array(source);
            return new Blob([bytes], { type: mimeType });
        }
        const stream = await source.stream();
        const body = stream.pipeThrough(new TransformStream(), { signal });
        return new Response(body, { headers: { "Content-Type": mimeType } }).blob();
    },
    async download(fileName, mimeType, source, id, owner) {
        const controller = new AbortController();
        if (id) window.omniViewer.transfers.set(id, controller);
        try {
            const blob = await window.omniViewer.readOutput(source, mimeType, controller.signal);
            controller.signal.throwIfAborted();
            if (owner && !owner.isConnected) return;
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement("a");
            try {
                anchor.href = url;
                anchor.download = fileName;
                anchor.style.display = "none";
                document.body.appendChild(anchor);
                anchor.click();
            } finally {
                anchor.remove();
                setTimeout(() => URL.revokeObjectURL(url), 60_000);
            }
        } finally {
            if (id) window.omniViewer.transfers.delete(id);
        }
    }
};

(() => {
    if (window.omniViewer.updateSearch) return;

    document.addEventListener("keydown", event => {
        const root = event.target.closest?.(".omni-viewer");
        if (!root || event.target.closest("dialog") || event.defaultPrevented || event.isComposing) return;
        const row = event.target.closest(".section-row");
        if (row && event.key !== "Escape" && !event.ctrlKey && !event.metaKey && !event.altKey && !event.shiftKey) {
            const map = row.closest(".section-map");
            const toggle = row.querySelector(".branch-toggle");
            const expanded = toggle?.getAttribute("aria-expanded") === "true";
            let next;
            switch (event.key) {
                case "ArrowDown": next = row.nextElementSibling; break;
                case "ArrowUp": next = row.previousElementSibling; break;
                case "Home": next = map.firstElementChild; break;
                case "End": next = map.lastElementChild; break;
                case "ArrowLeft":
                    if (expanded) toggle.click();
                    else next = map.querySelector('[data-index="' + row.dataset.parent + '"]');
                    break;
                case "ArrowRight":
                    if (!expanded) toggle?.click();
                    else next = row.nextElementSibling;
                    break;
                default: return;
            }
            event.preventDefault();
            event.stopPropagation();
            next?.querySelector(".section-link")?.focus();
            return;
        }
        let button;
        if (event.key === "Escape") {
            button = root.querySelector(".close-search");
        } else if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey &&
                   event.key.toLowerCase() === "f" &&
                   !event.target.closest("input, textarea, select, [contenteditable=true]")) {
            button = root.querySelector(".search-trigger");
        }
        if (!button || button.disabled) return;
        event.preventDefault();
        event.stopPropagation();
        button.click();
    }, true);

    // Refine the block only for a single, unambiguous SVG text run in page coordinates.
    function refine(block, fragment) {
        const page = block.closest(".page-wrap");
        const bounds = block.getBoundingClientRect();
        const box = (fragment.closest(".search-region") ?? page).getBoundingClientRect();
        const start = Number(fragment.dataset.start);
        const found = fragment.dataset.found;
        const end = start + found.length;
        let target;
        for (const node of page.querySelectorAll(".page-svg text")) {
            const text = node.textContent;
            if (node.childElementCount || text.slice(start, end) !== found ||
                text.length !== node.getNumberOfChars()) continue;
            const matrix = node.getScreenCTM();
            if (!matrix) continue;
            const first = node.getExtentOfChar(start);
            const last = node.getExtentOfChar(end - 1);
            const x1 = Math.min(first.x, last.x);
            const x2 = Math.max(first.x + first.width, last.x + last.width);
            const y1 = Math.min(first.y, last.y);
            const y2 = Math.max(first.y + first.height, last.y + last.height);
            const points = [[x1, y1], [x2, y1], [x2, y2], [x1, y2]]
                .map(([x, y]) => new DOMPoint(x, y).matrixTransform(matrix));
            const left = Math.max(bounds.left, Math.min(...points.map(p => p.x)));
            const right = Math.min(bounds.right, Math.max(...points.map(p => p.x)));
            const top = Math.max(bounds.top, Math.min(...points.map(p => p.y)));
            const bottom = Math.min(bounds.bottom, Math.max(...points.map(p => p.y)));
            if (right <= left || bottom <= top) continue;
            if (target) return;
            target = {
                left: (left - box.left) * 100 / box.width + "%",
                top: (top - box.top) * 100 / box.height + "%",
                width: (right - left) * 100 / box.width + "%",
                height: (bottom - top) * 100 / box.height + "%",
                clipPath: "polygon(" + points.map(p =>
                    ((p.x - left) * 100 / (right - left)) + "% " +
                    ((p.y - top) * 100 / (bottom - top)) + "%").join(", ") + ")"
            };
        }
        if (target) Object.assign(fragment.style, target);
    }

    window.omniViewer.revealSection = map => {
        map?.querySelector(".section-row.current")?.scrollIntoView({ block: "nearest" });
    };

    window.omniViewer.readPosition = stage => [stage.scrollLeft, stage.scrollTop];

    window.omniViewer.updateSearch = (root, focus, reveal, restore, position) => {
        const stage = root.querySelector(".omni-viewer-stage");
        const panel = root.querySelector(".report-search");
        if (restore || (reveal && !panel?.clientWidth)) stage?.focus({ preventScroll: true });
        if (restore && position) stage?.scrollTo(position[0], position[1]);
        if (focus) {
            const input = panel?.querySelector(".search-query input");
            const destination = panel?.querySelector(".section-link[aria-current]") || panel?.querySelector(".section-link");
            (input || destination)?.focus();
            input?.select();
        }
        if (!reveal || !stage) return;
        panel?.querySelector(".search-hit[aria-current=true]")?.scrollIntoView({ block: "nearest" });
        const block = stage.querySelector(".search-block.active");
        if (!block) return;
        const fragments = stage.querySelectorAll(".search-fragment");
        for (const fragment of fragments) {
            fragment.removeAttribute("style");
            try { refine(fragment.closest(".search-region") ?? block, fragment); } catch { /* SVG metrics unavailable. Keep the block. */ }
        }
        const fragment = fragments[0];
        const hit = (fragment?.offsetWidth ? fragment : block).getBoundingClientRect();
        const viewport = stage.getBoundingClientRect();
        stage.scrollTop += hit.top - viewport.top + (hit.height - stage.clientHeight) / 2;
        stage.scrollLeft += hit.left - viewport.left + (hit.width - stage.clientWidth) / 2;
    };
})();
