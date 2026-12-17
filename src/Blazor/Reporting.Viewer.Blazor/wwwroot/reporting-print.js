// Some PDF viewers continue reading the document after print() returns.
// Keep the last printed PDF alive until the next one is ready.
let releaseLastDocument;

export async function printPdf(source, title, id, owner) {
    const controller = new AbortController();
    if (id) window.omniViewer?.transfers?.set(id, controller);
    try {
        await openPreview(source, title, controller.signal, owner);
    } finally {
        if (id) window.omniViewer?.transfers?.delete(id);
    }
}

async function openPreview(source, title, signal, owner) {
    if (navigator.pdfViewerEnabled === false) {
        throw new Error("This browser cannot display PDF documents.");
    }

    const blob = window.omniViewer?.readOutput
        ? await window.omniViewer.readOutput(source, "application/pdf", signal)
        : new Blob([source.stream ? await new Response(await source.stream()).blob() : source], { type: "application/pdf" });
    signal.throwIfAborted();
    const frame = document.createElement("iframe");
    frame.title = title || "Print report";
    frame.tabIndex = -1;
    frame.setAttribute("aria-hidden", "true");
    frame.style.cssText = "position:fixed;bottom:0;right:0;width:1px;height:1px;border:0;opacity:0;pointer-events:none";
    const url = URL.createObjectURL(blob);
    let expiry;
    const release = () => {
        clearTimeout(expiry);
        if (releaseLastDocument === release) releaseLastDocument = undefined;
        frame.remove();
        URL.revokeObjectURL(url);
    };

    try {
        await new Promise((resolve, reject) => {
            const timer = setTimeout(() => reject(new Error("The PDF did not load in time.")), 30_000);
            signal.addEventListener("abort", () => {
                clearTimeout(timer);
                reject(signal.reason);
            }, { once: true });
            frame.onload = () => {
                clearTimeout(timer);
                resolve();
            };
            frame.onerror = () => {
                clearTimeout(timer);
                reject(new Error("The PDF could not be opened."));
            };
            frame.src = url;
            document.body.appendChild(frame);
        });
        // Give the embedded PDF viewer a turn to install its print handler.
        await new Promise(resolve => setTimeout(resolve, 0));
        signal.throwIfAborted();
        if (owner && !owner.isConnected) {
            release();
            return;
        }
        frame.contentWindow.print();
        releaseLastDocument?.();
        releaseLastDocument = release;
        expiry = setTimeout(release, 300_000);
    } catch (error) {
        release();
        throw error;
    } finally {
        frame.onload = null;
        frame.onerror = null;
    }
}
