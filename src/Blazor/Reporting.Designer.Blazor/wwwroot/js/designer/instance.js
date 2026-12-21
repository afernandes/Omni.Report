import { bindTablixResize } from "./interactions/tablixResize.js";
import { bindZoom } from "./canvas/zoom.js";
import { bindRotation } from "./interactions/rotation.js";
import { bindKeyboard } from "./interactions/keyboard.js";
import { bindOutline } from "./workspace/outline.js";
import { createRulers } from "./canvas/rulers.js";
import { createGuides } from "./canvas/guides.js";
import { createElementGestures } from "./interactions/elementGestures.js";
import { bindDragDrop } from "./interactions/dragDrop.js";
import { createBandResize } from "./interactions/bandResize.js";
import { createMarquee } from "./interactions/marquee.js";
import { createMobileWorkspace } from "./interactions/touch.js";
import { createMenus } from "./workspace/menus.js";
import { bindSplitters } from "./workspace/splitters.js";
import { bindSections } from "./workspace/sections.js";

export function createInstance(root, anchorZoom) {
    let registered = false;
    const lifetime = new AbortController();
    bindTablixResize(root, lifetime.signal);
    const observers = new Map();
    const elementLifetimes = new Map();
    const elementOptions = new WeakMap();
    const timers = new Set();
    function listen(target, event, callback, options, outsideRoot = false) {
        // Root-bound events isolate keyboard, toolbar, splitter and drag initiation.
        // Continuation events stay on document so a gesture can finish outside its root.
        if (!outsideRoot && target === document && !["pointermove", "pointerup", "pointercancel"].includes(event)) target = root;
        const settings = typeof options === "boolean" ? { capture: options } : (options || {});
        let controller = lifetime;
        if (target instanceof Element && target !== root) {
            controller = elementLifetimes.get(target);
            if (!controller) { controller = new AbortController(); elementLifetimes.set(target, controller); }
        }
        target.addEventListener(event, callback, { ...settings, signal: controller.signal });
    }
    function later(callback, delay) {
        const id = setTimeout(() => { timers.delete(id); if (!lifetime.signal.aborted) callback(); }, delay);
        timers.add(id);
        return id;
    }

    let lastTrigger;
    listen(root, "focusin", event => {
        if (!event.target.closest(".dlg-overlay")) lastTrigger = event.target;
    });
    const removedNodes = new MutationObserver(records => {
        if (records.some(record => [...record.removedNodes].some(node => node.matches?.(".dlg-overlay"))) &&
            !root.querySelector(".dlg-overlay") && document.activeElement === document.body) {
            (lastTrigger?.isConnected ? lastTrigger : root).focus({ preventScroll: true });
        }
        for (const [element, controller] of elementLifetimes) {
            if (root.contains(element)) continue;
            controller.abort(); elementLifetimes.delete(element);
            observers.get(element)?.disconnect(); observers.delete(element);
            for (const key of Object.keys(element.dataset)) if (key.startsWith("omni")) delete element.dataset[key];
        }
    });
    removedNodes.observe(root, { childList: true, subtree: true });
    const mm = 3.43; // px per mm (matches --mm in tokens.css with --page-w=720)
    const state = {
        active: null,        // active gesture descriptor
        dotnetRef: null,     // .NET reference for callback
    };

    function px2mm(px) { return px / mm; }

    const { getCanvasZoom, sizeZoomBox, offsetWithin } = bindZoom({ root, listen, state, anchorZoom });
    bindRotation(root, state, lifetime.signal);
    const { isTextField } = bindKeyboard({ root, listen, later, state });
    bindOutline({ root, listen });
    const { setupRulers, teardownRulers, refreshRulers, setRulerUnit, getGuides } = createRulers({ root, listen, getCanvasZoom, sizeZoomBox });
    const { computeSmartGuides, clearGuides } = createGuides({ root, offsetWithin, getGuides });
    const { startElementMove, bindHandles, onPointerMove, onPointerUp, setSnap } = createElementGestures({
        root, listen, state, elementOptions,
        getCanvasZoom, mm, px2mm, computeSmartGuides, clearGuides
    });
    const { setupToolboxDrag, setupFieldDrag } = bindDragDrop({ root, listen, state, getCanvasZoom, px2mm });
    const { setupBandResize } = createBandResize({ listen, state, getCanvasZoom, mm, px2mm });
    const { setupPageMarquee } = createMarquee({ listen, later, state, getCanvasZoom });
    const { setupMobileWorkspace } = createMobileWorkspace({
        root, listen, lifetime, later, state, elementOptions,
        getCanvasZoom, sizeZoomBox, isTextField, clearGuides, onPointerMove, onPointerUp
    });
    const { setupMainMenu, setupOutsideClick, openDropdowns } = createMenus({ root, listen, lifetime });
    bindSplitters({ root, listen });
    bindSections({ listen });

    // Theme toggle
    function setTheme(theme) {
        root.setAttribute("data-theme", theme || "light");
    }

    function getTheme() {
        return root.getAttribute("data-theme") || "light";
    }

    // Public API
    return {
        dispose() {
            root.closeFontPicker?.(false);
            root.closeColorPicker?.(false);
            lifetime.abort();
            clearGuides();
            teardownRulers();
            for (const observer of observers.values()) observer.disconnect();
            removedNodes.disconnect();
            for (const [element, controller] of elementLifetimes) {
                controller.abort();
                delete element.dataset.omniMoveBound;
                delete element.dataset.omniHandleObserver;
                delete element.dataset.omniHandleBound;
            }
            elementLifetimes.clear();
            for (const timer of timers) clearTimeout(timer);
            observers.clear(); timers.clear(); openDropdowns.clear();
            state.active = null; state.dotnetRef = null;
        },
        openFile() { root.querySelector("[data-designer-open]")?.click(); },
        register(dotnetRef) {
            state.dotnetRef = dotnetRef;
            if (registered) return;
            registered = true;
            setupMainMenu();
            setupMobileWorkspace();
        },
        unregister() { state.dotnetRef = null; },

        attachElement(element, options) {
            if (!element) return;
            const opts = options || { snap: true, snapMm: 1, locked: false };
            elementOptions.set(element, opts);
            // Element-level pointerdown: idempotent — guard with a dataset flag so re-calls
            // (after Blazor re-renders the element subtree) don't stack duplicate listeners.
            if (!element.dataset.omniMoveBound) {
                element.dataset.omniMoveBound = "1";
                listen(element, "pointerdown", ev => {
                    if (ev.target.closest?.(".inline-frame, .tablix-surface, .handle, .rotation-handle")) return;
                    if (ev.button !== 0) return;
                    // Shift- or Ctrl/Cmd-click toggles multi-selection (industry standard).
                    // Both keys delegate to the same .NET method — selection semantics are
                    // identical from the server's perspective; the modifier just signals
                    // "add to selection" instead of "set selection".
                    if ((ev.shiftKey || ev.ctrlKey || ev.metaKey) && state.dotnetRef) {
                        state.dotnetRef.invokeMethodAsync("OnShiftClickElement", element.dataset.elementId)
                            .catch(err => console.warn("[designer] shift/ctrl-click failed", err));
                        return;
                    }
                    if ((elementOptions.get(element) || opts).locked) return; // locked elements ignore drag
                    startElementMove(ev, element, elementOptions.get(element) || opts);
                });
            }
            // Handles only exist while the element is selected — Blazor creates them on demand.
            // Use a MutationObserver to bind whenever new .handle children appear; the observer
            // is itself one-per-element via a dataset flag.
            bindHandles(element, opts);
            if (!element.dataset.omniHandleObserver) {
                element.dataset.omniHandleObserver = "1";
                const mo = new MutationObserver(() => bindHandles(element, opts));
                mo.observe(element, { childList: true, subtree: true });
                observers.set(element, mo);
            }
        },

        attachToolbox(item, kind)               { setupToolboxDrag(item, kind); },
        attachField(element, fieldName)         { setupFieldDrag(element, fieldName); },
        attachBandResize(handle, bandKind)      { setupBandResize(handle, bandKind); },
        attachPageMarquee(pageEl)               { setupPageMarquee(pageEl); },
        attachRulers(hCanvas, vCanvas, scrollEl){ setupRulers(hCanvas, vCanvas, scrollEl); },
        refreshRulers,
        setSnap,
        setRulerUnit,
        detachRulers()                          { teardownRulers(); },
        registerOutsideClick(dotnetRef) {
            setupOutsideClick();
            openDropdowns.clear();
            openDropdowns.add(dotnetRef);
        },

        positionContextMenu(menu, x, y) {
            const bounds = menu.getBoundingClientRect();
            menu.style.left = Math.max(8, Math.min(x, window.innerWidth - bounds.width - 8)) + "px";
            menu.style.top = Math.max(8, Math.min(y, window.innerHeight - bounds.height - 8)) + "px";
        },

        setTheme,
        getTheme,
        toggleTheme() {
            const cur = getTheme();
            setTheme(cur === "dark" ? "light" : "dark");
            return getTheme();
        },

        // Focus shim — needed so global keyboard shortcuts work inside WebView.
        focus(rootEl) { rootEl?.focus?.(); },
        focusInline(input) {
            if (!input) return;
            input.addEventListener("keydown", ev => {
                if (ev.isComposing) {
                    ev.stopPropagation();
                    return;
                }
                if (ev.key === "Enter" && !ev.shiftKey) ev.preventDefault();
                if (ev.key === "F5" || ((ev.ctrlKey || ev.metaKey) && ["p", "s"].includes(ev.key.toLowerCase()))) {
                    input.blur();
                }
                if (ev.key === "F8") {
                    const button = input.parentElement.querySelector(".inline-fx");
                    if (!button) return;
                    ev.preventDefault();
                    ev.stopPropagation();
                    button.click();
                }
            });
            input.focus({ preventScroll: true });
            input.select();
        },
    };
}
