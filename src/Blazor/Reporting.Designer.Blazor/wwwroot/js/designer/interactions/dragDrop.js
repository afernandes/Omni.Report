export function bindDragDrop({ root, listen, state, getCanvasZoom, px2mm }) {
    // HTML5 drag/drop from toolbox to canvas
    // Per-item wiring (rarely needed — kept for API compatibility). The toolbox markup
    // already has draggable="true" and data-kind, so the delegated handler below catches
    // every dragstart without needing attachToolbox() calls from .NET.
    function setupToolboxDrag(item, kind) {
        item.setAttribute("draggable", "true");
        if (kind && !item.dataset.kind) item.dataset.kind = kind;
        listen(item, "dragstart", ev => {
            ev.dataTransfer.setData("application/x-omni-toolbox-kind", item.dataset.kind || kind);
            ev.dataTransfer.effectAllowed = "copy";
            item.classList.add("is-drag-source");
        });
        listen(item, "dragend", () => item.classList.remove("is-drag-source"));
    }

    // Delegated dragstart for every toolbox item. The Razor markup emits
    // `<div class="tbx-item" draggable="true" data-kind="...">` so a single document-level
    // listener handles all items — present and future — without needing per-item interop.
    // Items marked `aria-disabled="true"` (the "(em breve)" placeholders) are skipped.
    listen(document, "dragstart", ev => {
        const item = ev.target.closest?.('.tbx-item[draggable="true"][data-kind]');
        if (!item) return;
        if (item.getAttribute("aria-disabled") === "true") { ev.preventDefault(); return; }
        ev.dataTransfer.setData("application/x-omni-toolbox-kind", item.dataset.kind);
        ev.dataTransfer.effectAllowed = "copy";
        item.classList.add("is-drag-source");
    });
    listen(document, "dragend", ev => {
        const item = ev.target.closest?.('.tbx-item');
        if (item) item.classList.remove("is-drag-source");
    });

    let sourceField;
    let destination;
    function clearTarget() {
        destination?.classList.remove("field-over");
        destination = null;
    }
    listen(document, "dragend", () => {
        clearTarget();
        sourceField = null;
    });

    // Delegated dragstart for fields in DataSourcesTree. Reads data-field-name + companion
    // data-source-name/data-ambiguous from the DOM each drag so renames take effect without
    // a re-attach. The qualified form "Source.Field" only flies when ambiguous; otherwise
    // single-source reports keep their natural short "Field" token.
    listen(document, "dragstart", ev => {
        const item = ev.target?.closest?.('.is-field[draggable="true"][data-field-name]');
        if (!item) return;
        sourceField = root.contains(item) ? item : null;
        const fieldName = item.dataset.fieldName;
        const sourceName = item.dataset.sourceName || "";
        const ambiguous = item.dataset.ambiguous === "1";
        // Token that the .NET drop handler will wrap inside {Fields.<token>}.
        const token = ambiguous && sourceName ? `${sourceName}.${fieldName}` : fieldName;
        ev.dataTransfer.setData("application/x-omni-field", token);
        // Always include the source name so receivers (selection, smart inserts) know the origin
        // even in unambiguous drops.
        if (sourceName) ev.dataTransfer.setData("application/x-omni-field-source", sourceName);
        ev.dataTransfer.effectAllowed = "copy";
    });

    // Blazor can reuse a band node for a different band when the report changes.
    // Resolve the live target for each event, including drops over child elements.
    function tableDrop(ev, commit) {
        if (!ev.dataTransfer?.types.includes("application/x-omni-field")) return false;
        const host = ev.target.closest?.(".tablix-surface, .matrix-editor");
        const target = ev.target.closest?.("[data-field-target]");
        if (target !== destination) clearTarget();
        if (!host) return false;
        ev.preventDefault();
        host.closest(".band-content")?.classList.remove("is-drop-target");
        const allowed = target && sourceField && host.dataset.tableSource &&
            host.dataset.tableSource.toLowerCase() === sourceField.dataset.sourceName?.toLowerCase();
        ev.dataTransfer.dropEffect = allowed ? "copy" : "none";
        if (allowed && !commit) {
            destination = target;
            target.classList.add("field-over");
        }
        if (commit) {
            clearTarget();
            const receiver = host.querySelector(".field-receiver");
            if (allowed && receiver) {
                receiver.value = target.dataset.fieldTarget + "|" + sourceField.dataset.fieldName;
                receiver.dispatchEvent(new Event("change", { bubbles: true }));
            }
        }
        return true;
    }

    function dropZone(ev) {
        const types = ev.dataTransfer?.types;
        if (!types?.includes("application/x-omni-toolbox-kind") && !types?.includes("application/x-omni-field")) return null;
        return ev.target.closest?.(".band-content[data-band-kind]");
    }

    listen(root, "dragover", ev => {
        if (tableDrop(ev, false)) return;
        const band = dropZone(ev);
        if (!band) return;
        ev.preventDefault();
        ev.dataTransfer.dropEffect = "copy";
        band.classList.add("is-drop-target");
    });

    listen(root, "dragleave", ev => {
        if (destination && !destination.contains(ev.relatedTarget)) clearTarget();
        const band = ev.target.closest?.(".band-content.is-drop-target");
        if (band && !band.contains(ev.relatedTarget)) band.classList.remove("is-drop-target");
    });

    listen(root, "drop", ev => {
        if (tableDrop(ev, true)) return;
        const band = dropZone(ev);
        if (!band) return;
        ev.preventDefault();
        band.classList.remove("is-drop-target");
        if (!state.dotnetRef) return;

        const rect = band.getBoundingClientRect();
        const zoom = getCanvasZoom();
        const position = {
            bandKind: band.dataset.bandKind,
            xMm: px2mm((ev.clientX - rect.left) / zoom),
            yMm: px2mm((ev.clientY - rect.top) / zoom),
        };
        const kind = ev.dataTransfer.getData("application/x-omni-toolbox-kind");
        const fieldName = ev.dataTransfer.getData("application/x-omni-field");
        if (kind) {
            state.dotnetRef.invokeMethodAsync("OnToolboxDrop", { kind, ...position })
                .catch(err => console.warn("[designer] toolbox drop failed", err));
        } else if (fieldName) {
            state.dotnetRef.invokeMethodAsync("OnFieldDrop", { fieldName, ...position })
                .catch(err => console.warn("[designer] field drop failed", err));
        }
    });

    function setupFieldDrag(element, fieldName) {
        element.setAttribute("draggable", "true");
        listen(element, "dragstart", ev => {
            ev.dataTransfer.setData("application/x-omni-field", fieldName);
            ev.dataTransfer.effectAllowed = "copy";
        });
    }

    return { setupToolboxDrag, setupFieldDrag };
}
