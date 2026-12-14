export function createMenus({ root, listen, lifetime }) {
    // One navigation tree serves the horizontal bar and the compact disclosure.
    function setupMainMenu() {
        const header = root.querySelector(".topbar");
        const toggle = header?.querySelector(".main-menu-toggle");
        const nav = header?.querySelector(".menu");
        if (!nav || !toggle) return;
        const compact = () => toggle.offsetWidth > 0;
        const expanded = () => toggle.getAttribute("aria-expanded") === "true";
        const current = () => nav.querySelector(".menu-item[aria-expanded=true]");
        const groups = () => [...nav.querySelectorAll(".menu-item")];
        const actions = host => [...host.querySelectorAll(".dropdown-item:not(:disabled)")];
        let pending = null;
        let wasCompact = compact();

        function close(restore = false) {
            pending = null;
            const trigger = current();
            if (trigger) dismissDropdowns();
            toggle.setAttribute("aria-expanded", "false");
            if (restore) (compact() ? toggle : trigger)?.focus();
        }

        function layout() {
            const small = compact();
            if (wasCompact !== small) {
                const focused = nav.contains(document.activeElement) || document.activeElement === toggle;
                close();
                if (focused) (small ? toggle : groups()[0])?.focus();
                wasCompact = small;
            }
            const bounds = root.getBoundingClientRect();
            const available = Math.min(bounds.bottom, window.innerHeight) - header.getBoundingClientRect().bottom - 6;
            header.style.setProperty("--menu-space", Math.max(0, available) + "px");
            const panel = nav.querySelector(".dropdown-panel");
            if (!panel) return;
            const trigger = current();
            if (!trigger) return;
            if (!small) {
                const x = trigger.getBoundingClientRect().left;
                panel.style.left = Math.min(0, bounds.right - x - panel.offsetWidth - 6) + "px";
            } else {
                nav.scrollTop = trigger.parentElement.offsetTop - 4;
            }
            if (pending?.trigger === trigger) {
                actions(trigger.parentElement).at(pending.index)?.focus();
                pending = null;
            }
        }

        const observer = new MutationObserver(layout);
        observer.observe(nav, { childList: true, subtree: true });
        const resize = new ResizeObserver(layout);
        resize.observe(root);
        listen(window, "resize", layout);
        lifetime.signal.addEventListener("abort", () => { resize.disconnect(); observer.disconnect(); });
        layout();

        listen(toggle, "click", event => {
            if (expanded()) close(true);
            else {
                toggle.setAttribute("aria-expanded", "true");
                nav.scrollTop = 0;
                if (event.detail === 0) groups()[0]?.focus();
            }
        });
        listen(document, "pointerdown", event => {
            if (expanded() && !nav.contains(event.target) && !toggle.contains(event.target)) close();
        }, true, true);
        listen(header, "focusout", event => {
            if (event.relatedTarget && !nav.contains(event.relatedTarget) && !toggle.contains(event.relatedTarget)
                && (expanded() || current())) close();
        });
        listen(nav, "pointerover", event => {
            const trigger = event.target.closest(".menu-item");
            if (event.pointerType === "mouse" && !compact() && trigger && current() && current() !== trigger) {
                trigger.click();
            }
        });
        listen(nav, "click", event => {
            if (event.target.closest("button.dropdown-item:not(:disabled)")) {
                if (compact()) toggle.focus();
                toggle.setAttribute("aria-expanded", "false");
            }
        });
        listen(nav, "change", event => {
            if (event.target.matches("input[type=file]")) close(true);
        });

        listen(header, "keydown", event => {
            const key = event.key;
            const target = event.target;
            const host = target.closest(".dropdown-host");
            const trigger = host?.querySelector(".menu-item");
            const action = target.closest(".dropdown-item");
            if (target === toggle && (key === "ArrowDown" || key === "ArrowUp")) {
                toggle.setAttribute("aria-expanded", "true");
                groups().at(key === "ArrowDown" ? 0 : -1)?.focus();
            } else if (key === "Escape" && (current() || expanded())) {
                if (compact() && current()) {
                    current().focus();
                    dismissDropdowns();
                } else close(true);
            } else if (target.matches("label[role=button]") && (key === "Enter" || key === " ")) {
                target.querySelector("input")?.click();
            } else if (trigger && ["ArrowRight", "ArrowLeft", "ArrowDown", "ArrowUp", "Home", "End"].includes(key)) {
                const vertical = key === "ArrowDown" || key === "ArrowUp";
                const edge = key === "Home" || key === "End";
                const step = key === "ArrowUp" || key === "ArrowLeft" ? -1 : 1;
                if (vertical && !action && !compact() && !current()) {
                    pending = { trigger, index: step === 1 ? 0 : -1 };
                    trigger.click();
                } else if (compact() && key === "ArrowRight" && !current()) {
                    pending = { trigger, index: 0 };
                    trigger.click();
                } else if (compact() && key === "ArrowLeft" && current()) {
                    current().focus();
                    dismissDropdowns();
                } else {
                    const inPanel = (vertical || edge) && (action || (trigger === current() && !edge));
                    const list = inPanel ? actions(host) : groups();
                    const index = list.indexOf(inPanel ? action : trigger);
                    const next = list[key === "Home" ? 0 : key === "End" ? list.length - 1 :
                        index < 0 ? (step > 0 ? 0 : list.length - 1) : (index + step + list.length) % list.length];
                    if (next) {
                        next.focus();
                        if (!inPanel && current() && current() !== next) {
                            if (compact()) dismissDropdowns();
                            else {
                                if (action) pending = { trigger: next, index: 0 };
                                next.click();
                            }
                        }
                    }
                }
            } else return;
            event.preventDefault();
            event.stopPropagation();
        }, true);
    }

    // ───── 2e. Outside-click listener for dropdown menus ───────────────────────
    const openDropdowns = new Set();
    function dismissDropdowns() {
        const refs = Array.from(openDropdowns);
        openDropdowns.clear();
        refs.forEach(ref => ref.invokeMethodAsync("CloseFromOutside").catch(() => {}));
    }
    function setupOutsideClick() {
        if (setupOutsideClick._installed) return;
        setupOutsideClick._installed = true;
        listen(document, "pointerdown", ev => {
            // If the click hits an open dropdown or context menu, let its own handler run.
            let el = ev.target;
            while (el) {
                if (el.classList && (el.classList.contains("dropdown-host") ||
                                     el.classList.contains("dropdown-panel") ||
                                     el.classList.contains("ctx-menu"))) {
                    return;
                }
                el = el.parentElement;
            }
            // Click was outside any open dropdown → close them all.
            dismissDropdowns();
        }, true, true);
        listen(root, "focusout", ev => {
            const host = ev.target.closest?.(".export-split .dropdown-host");
            if (host && ev.relatedTarget && !host.contains(ev.relatedTarget) &&
                host.querySelector(".split-toggle[aria-expanded=true]")) {
                dismissDropdowns();
            }
        });
    }

    return { setupMainMenu, setupOutsideClick, openDropdowns };
}
