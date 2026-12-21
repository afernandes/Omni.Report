export function bindKeyboard({ root, listen, later, state }) {
    listen(root, "keydown", ev => {
        const tab = ev.target.closest?.("[data-page-setup-tabs] [role=tab], [data-report-view-tabs] [role=tab], .panel-tabs [role=tab], .tabbar [role=tab]");
        if (!tab || ev.altKey || ev.ctrlKey || ev.metaKey) return;
        if (ev.target.closest(".tab-close")) return;
        if (tab.matches(".tab") && [" ", "Enter"].includes(ev.key)) { ev.preventDefault(); tab.click(); return; }
        const tabs = Array.from(tab.parentElement.querySelectorAll("[role=tab]:not(:disabled)"));
        const index = tabs.indexOf(tab);
        let next;
        switch (ev.key) {
            case "ArrowLeft": next = (index + tabs.length - 1) % tabs.length; break;
            case "ArrowRight": next = (index + 1) % tabs.length; break;
            case "Home": next = 0; break;
            case "End": next = tabs.length - 1; break;
            default: return;
        }
        ev.preventDefault();
        ev.stopPropagation();
        tabs[next].focus({ preventScroll: true });
        tabs[next].click();
    });

    // ───── Preview-mode keyboard scroll ──────────────────────────────────────────
    // When the user is inside the preview region (.preview-scroll is rendered), arrow
    // keys / PageUp / PageDown / Home / End scroll the paper rectangle — same behaviour
    // as Acrobat, Foxit, and the SSRS Report Viewer. The handler is gated so it doesn't
    // hijack the design-mode arrow-key move of selected elements.
    listen(document, "keydown", ev => {
        const preview = root.querySelector(".preview-scroll");
        if (!preview) return;                                  // not in preview mode
        if (ev.ctrlKey || ev.metaKey || ev.altKey) return;     // leave shortcuts alone
        // Don't fight inputs / editors that might be focused (export filename prompts, etc.)
        if (ev.target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor')) return;

        const lineStep = 60;                                   // px per arrow press
        const pageStep = preview.clientHeight - 40;            // overlap of 40 px like PDF viewers
        let dx = 0, dy = 0, absolute = null;

        switch (ev.key) {
            case "ArrowUp":    dy = -lineStep; break;
            case "ArrowDown":  dy = +lineStep; break;
            case "ArrowLeft":  dx = -lineStep; break;
            case "ArrowRight": dx = +lineStep; break;
            case "PageUp":     dy = -pageStep; break;
            case "PageDown":   dy = +pageStep; break;
            case " ":          dy = ev.shiftKey ? -pageStep : +pageStep; break; // Space / Shift+Space
            case "Home":       absolute = { top: 0,                     left: 0 }; break;
            case "End":        absolute = { top: preview.scrollHeight,  left: 0 }; break;
            default: return;
        }
        ev.preventDefault();
        if (absolute) {
            preview.scrollTo({ ...absolute, behavior: "smooth" });
        } else {
            preview.scrollBy({ left: dx, top: dy, behavior: "smooth" });
        }
    }, { capture: true });

    listen(root, "keydown", ev => {
        const actions = ev.target?.closest?.(".tablix-surface .cell-actions");
        if (actions && ["ArrowDown", "ArrowUp", "Home", "End"].includes(ev.key)) {
            const buttons = Array.from(actions.querySelectorAll("button:enabled"));
            if (!buttons.length) return;
            ev.preventDefault();
            const step = ev.key === "ArrowDown" ? 1 : -1;
            const next = (buttons.indexOf(ev.target) + step + buttons.length) % buttons.length;
            buttons[ev.key === "Home" ? 0 : ev.key === "End" ? buttons.length - 1 : next].focus();
            return;
        }
        if (ev.target?.closest?.(".tablix-surface [role=grid]") && !ev.target.matches("input") &&
            (((ev.ctrlKey || ev.metaKey) && ["y", "z", "a", "c", "v"].includes(ev.key.toLowerCase())) ||
             ev.key.startsWith("Arrow") || ["Home", "End", "ContextMenu", "F2", "Enter", "Delete"].includes(ev.key) || (ev.shiftKey && ev.key === "F10"))) {
            ev.preventDefault();
        }
    });

    // ───── Text fields keep their keys ──────────────────────────────────────────
    // A key typed in a text field belongs to the field: Backspace erases a character, arrows move the caret, Ctrl+Z
    // undoes typing. The root's .NET keyboard handler cannot see the event target, so it is told when focus enters
    // or leaves a text field and skips the canvas shortcuts (Delete, arrows, Ctrl+Z…) meanwhile — before this,
    // Backspace in the property grid deleted the selected element. Checkboxes and buttons are not text fields:
    // Ctrl+Z after ticking one still undoes it. Only transitions are sent, not every focus change.
    function isTextField(target) {
        const field = target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor, .monaco-host');
        if (!field) return false;
        if (field.tagName !== "INPUT") return true;
        return !/^(checkbox|radio|button|submit|reset|file|color|range|image)$/i.test(field.type);
    }
    let focusInTextField = false;
    listen(document, "focusin", ev => {
        const inField = isTextField(ev.target);
        if (inField === focusInTextField || !state.dotnetRef) return;
        focusInTextField = inField;
        state.dotnetRef.invokeMethodAsync("OnTextFieldFocusChanged", inField)
            .catch(err => console.warn("[designer] field focus notification failed", err));
    });

    // ───── Browser-shortcut interceptor ─────────────────────────────────────────
    // Blazor's @onkeydown processes the event AFTER the browser's default, so the browser's own action for a
    // shortcut the Designer owns must be cancelled here, at the capture phase. Save, open, print, palette and
    // shortcuts work from anywhere in the Designer, text fields included; select-all and duplicate only outside a
    // text field, where Ctrl+A must keep selecting the field's text.
    listen(document, "keydown", ev => {
        if (!ev.target?.closest?.(".report-designer")) return;
        if (!(ev.ctrlKey || ev.metaKey) || ev.altKey) return;
        const k = ev.key.toLowerCase();
        // Browser would otherwise save the page, open a file, print the page, focus the address bar.
        const designerWide = k === "s" || k === "o" || k === "p" || k === "k" || k === "/";
        // Browser would otherwise select the whole page, bookmark it.
        const canvasOnly = k === "a" || k === "d" || k === "g";
        if (designerWide || (canvasOnly && !isTextField(ev.target))) {
            ev.preventDefault();
        }
    }, { capture: true });

    // ───── Keep keyboard focus on the designer host ───────────────────────────
    // Every shortcut (Delete, arrows, Ctrl+Z…) reaches Blazor via the @onkeydown on the
    // .report-designer host, which only fires when focus is inside that subtree. Clicking a
    // NON-focusable canvas element (an SVG node) drops focus to <body>, so Delete then did
    // nothing. After any pointerdown on a non-editable designer surface, pull focus back to the
    // host (deferred past the browser's own focus/blur).
    listen(document, "pointerdown", ev => {
        const host = ev.target?.closest?.(".report-designer");
        if (!host) return;
        // Canvas drag and marquee handlers cancel the browser's normal focus transfer.
        const active = document.activeElement;
        if (active?.matches(".inline-editor") && !active.parentElement.contains(ev.target)) active.blur();
        if (ev.target?.closest?.('input, textarea, select, [contenteditable="true"], .monaco-editor, .monaco-host')) return;
        later(() => {
            if (!host.contains(document.activeElement)) {
                try { host.focus({ preventScroll: true }); } catch { /* host gone */ }
            }
        }, 0);
    }, { capture: true });

    // ───── Context menu (right-click on element / band / page) ─────────────────
    // Delegated handler. Determines what was clicked from the closest matching element
    // and dispatches to the .NET side via OnContextMenuRequest. The browser's own context
    // menu is suppressed only for our specific targets — other right-clicks (link, image
    // outside canvas, devtools needs) keep their native menus.
    listen(document, "contextmenu", ev => {
        if (!state.dotnetRef) return;
        const tgt = ev.target?.closest?.(".el[data-element-id], .band-content[data-band-kind], .band-strip, .page");
        if (!tgt) return;
        ev.preventDefault();
        let target, id = null;
        if (tgt.matches(".el[data-element-id]")) {
            target = "element";
            id = tgt.dataset.elementId;
        } else if (tgt.classList.contains("band-strip")) {
            target = "band";
            id = tgt.closest(".band")?.dataset?.bandKind || null;
        } else if (tgt.matches(".band-content[data-band-kind]")) {
            target = "band";
            id = tgt.dataset.bandKind;
        } else {
            target = "page";
        }
        state.dotnetRef.invokeMethodAsync("OnContextMenuRequest", target, id, ev.clientX, ev.clientY)
            .catch(err => console.warn("[designer] context menu open failed", err));
    });

    return { isTextField };
}
