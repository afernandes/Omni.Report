const lists = new WeakMap();

export function mount(list, receiver, count, height, current) {
    if (!list) return;
    let previous = "";
    let frame = 0;
    let visible = false;
    function update() {
        frame = 0;
        if (!list.isConnected) {
            unmount(list);
            return;
        }
        const size = list.clientHeight;
        const start = size ? Math.max(0, Math.floor(list.scrollTop / height) - 1) : 0;
        const end = size ? Math.min(count, Math.ceil((list.scrollTop + size) / height) + 1) : 0;
        const key = start + ":" + end;
        if (key === previous) return;
        previous = key;
        receiver.invokeMethodAsync("ShowWindowAsync", start, end - start).catch(error => {
            if (list.isConnected && lists.has(list)) console.error(error);
        });
    }
    function schedule() {
        if (!frame) frame = requestAnimationFrame(update);
    }
    function show(index) {
        const top = index * height;
        if (top < list.scrollTop || top + height > list.scrollTop + list.clientHeight)
            list.scrollTop = Math.max(0, top - (list.clientHeight - height) / 2);
        schedule();
    }
    const resize = new ResizeObserver(() => {
        if (!visible && list.clientHeight) show(current);
        visible = list.clientHeight > 0;
        schedule();
    });
    function onKey(event) {
        if (event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return;
        const row = event.target.closest(".thumbnail-row");
        const index = row ? Number(row.dataset.page) - 1 : Math.round(list.scrollTop / height);
        let next;
        switch (event.key) {
            case "Home": next = 0; break;
            case "End": next = count - 1; break;
            case "ArrowDown": next = Math.min(count - 1, index + 1); break;
            case "ArrowUp": next = Math.max(0, index - 1); break;
            default: return;
        }
        event.preventDefault();
        event.stopPropagation();
        focusIndex = next;
        show(next);
        focusRow();
    }
    let focusIndex = null;
    function focusRow() {
        if (focusIndex === null) return;
        const button = list.querySelector('[data-page="' + (focusIndex + 1) + '"] button');
        if (!button) return;
        if (list.contains(document.activeElement) || document.activeElement === document.body)
            button.focus({ preventScroll: true });
        focusIndex = null;
    }
    const rows = new MutationObserver(focusRow);
    rows.observe(list, { childList: true, subtree: true });
    list.addEventListener("keydown", onKey);
    function dispose() {
        rows.disconnect();
        list.removeEventListener("keydown", onKey);
        resize.disconnect();
        list.removeEventListener("scroll", schedule);
        cancelAnimationFrame(frame);
    }
    lists.set(list, { show: index => { current = index; show(index); }, dispose });
    list.addEventListener("scroll", schedule, { passive: true });
    resize.observe(list);
    list.focus({ preventScroll: true });
    show(current);
}

export function reveal(list, index) {
    lists.get(list)?.show(index);
}

export function unmount(list) {
    lists.get(list)?.dispose();
    lists.delete(list);
}
