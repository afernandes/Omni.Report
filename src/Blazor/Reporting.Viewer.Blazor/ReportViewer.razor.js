export function getZoomPercent(page, baseWidth) {
    return page?.isConnected ? page.getBoundingClientRect().width * 100 / baseWidth : 0;
}

// Let the browser start text selection on the SVG. A stationary click in a detail
// cell invokes the same button as keyboard activation, including on its empty area.
export function enableSvgInteraction(stage) {
    if (!stage || stage.hasAttribute("data-selectable-details")) return;
    stage.setAttribute("data-selectable-details", "");
    stage.addEventListener("copy", copyFormattedSelection);
    let start;
    stage.addEventListener("pointerdown", event => {
        const selection = stage.ownerDocument.getSelection();
        start = {
            x: event.clientX, y: event.clientY, page: event.target.closest('.page-wrap[data-format="Svg"]'),
            anchor: selection?.anchorNode, offset: selection?.anchorOffset,
            focus: selection?.focusNode, end: selection?.focusOffset
        };
    });
    stage.addEventListener("pointercancel", () => { start = null; });
    stage.addEventListener("click", event => {
        const down = start;
        start = null;
        const page = event.target.closest('.page-wrap[data-format="Svg"]');
        if (!page || down?.page !== page || event.button !== 0 || event.detail === 0 || event.shiftKey
            || Math.hypot(event.clientX - down.x, event.clientY - down.y) > 4) return;

        const selection = page.ownerDocument.getSelection();
        if (selection && !selection.isCollapsed && selection.containsNode(page, true)
            && (selection.anchorNode !== down.anchor || selection.anchorOffset !== down.offset
                || selection.focusNode !== down.focus || selection.focusOffset !== down.end)) return;

        detailAt(page, event)?.click();
    });

    let hovered;
    stage.addEventListener("pointerover", event => {
        const page = event.target.closest('.page-wrap[data-format="Svg"]');
        const button = page && detailAt(page, event);
        if (hovered === button) return;
        clearHover();
        if (button && !button.disabled) {
            hovered = button;
            button.setAttribute("data-hovered", "");
            page.title = button.title;
        }
    });
    stage.addEventListener("pointerleave", clearHover);

    function clearHover() {
        if (!hovered) return;
        hovered.removeAttribute("data-hovered");
        hovered.closest(".page-wrap")?.removeAttribute("title");
        hovered = null;
    }
}

function detailAt(page, event) {
    const buttons = page.querySelectorAll(".detail-cell");
    for (let i = buttons.length - 1; i >= 0; i--) {
        const bounds = buttons[i].getBoundingClientRect();
        if (event.clientX >= bounds.left && event.clientX < bounds.right
            && event.clientY >= bounds.top && event.clientY < bounds.bottom) return buttons[i];
    }
    return null;
}

// Skia emits separate SVG text nodes for each style. Native copy inserts a newline
// between them. Reconstruct only unambiguous selections inside one clipped block.
function copyFormattedSelection(event) {
    const selection = event.currentTarget.ownerDocument.getSelection();
    if (!event.clipboardData || !selection || selection.isCollapsed || selection.rangeCount !== 1) return;
    const range = selection.getRangeAt(0);
    // Each rotated run can have its own clip inside the block clip.
    let group = range.startContainer.parentElement?.closest("g[clip-path]");
    while (group && !group.contains(range.endContainer)) {
        group = group.parentElement?.closest("g[clip-path]");
    }
    const layout = group?.closest(".page-svg")?.dataset.copyLayout;
    if (!layout) return;

    const nodes = Array.from(group.querySelectorAll("text"));
    const candidates = JSON.parse(layout).filter(({lengths}) =>
        lengths.length === nodes.length && nodes.every((node, i) => node.textContent.length === lengths[i]));
    if (!candidates.length || candidates.some(c => String(c.breaks) !== String(candidates[0].breaks))) return;

    const breaks = new Set(candidates[0].breaks);
    let value = "", offset = 0, previous = 0;
    for (const node of nodes) {
        while (breaks.has(offset)) offset++;
        const text = node.textContent;
        if (range.intersectsNode(node)) {
            const from = node.contains(range.startContainer) ? range.startOffset : 0;
            const to = node.contains(range.endContainer) ? range.endOffset : text.length;
            if (to > from) {
                if (value) value += "\n".repeat(offset - previous);
                value += text.slice(from, to);
                previous = offset + text.length;
            }
        }
        offset += text.length;
    }
    if (value) {
        event.clipboardData.setData("text/plain", value);
        event.preventDefault();
    }
}
