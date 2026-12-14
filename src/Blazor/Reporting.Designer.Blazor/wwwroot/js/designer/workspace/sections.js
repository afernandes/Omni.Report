export function bindSections({ listen }) {
    // Collapsible groups (toolbox + property grid sections + sidebar trees)
    //
    // Many UI groups have a `.chev` (chevron) inside their header. Clicking the header
    // should toggle visibility of the next-sibling content container. The Razor templates
    // render the chevrons but never wired the click — this delegated listener fills the gap
    // for every existing or future header without per-component plumbing.
    //
    // Convention: a "collapsible header" is any element with class `.tb-group-h`,
    // `.prop-section-head` or `.outline-section-head`. Adding the class
    // `is-collapsed` to the header hides every sibling up to the next header (CSS rule below).
    const COLLAPSE_SELECTORS = [".tb-group-h", ".prop-section-head:not(summary)", ".outline-section-head"];
    listen(document, "click", ev => {
        // Don't swallow clicks on inner controls (buttons, inputs) inside the header.
        const interactive = ev.target?.closest?.("input, select, button:not(.collapse-toggle), textarea, a");
        if (interactive) return;
        for (const sel of COLLAPSE_SELECTORS) {
            const head = ev.target?.closest?.(sel);
            if (!head) continue;
            if (head.closest(".expression-filtered")) return;
            head.classList.toggle("is-collapsed");
            // Reflect on the chevron icon: down → right when collapsed.
            const chev = head.querySelector(".chev");
            if (chev) {
                chev.style.transform = head.classList.contains("is-collapsed")
                    ? "rotate(-90deg)" : "";
            }
            return;
        }
    });
}
