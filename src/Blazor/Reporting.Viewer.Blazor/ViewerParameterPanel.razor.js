export function openParameterDialog(dialog) {
    if (!dialog?.isConnected || dialog.open) return;
    dialog.addEventListener("cancel", event => {
        event.preventDefault();
        dialog.querySelector("[data-dismiss]")?.click();
    });
    dialog.showModal();
    dialog.querySelector("h2")?.focus();
}
