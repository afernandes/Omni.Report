// Some PDF viewers continue reading the document after print() returns.
// Keep the last printed PDF alive until the next one is ready.
let releaseLastDocument;

export async function printPdf(source, title) {
    if (navigator.pdfViewerEnabled === false) {
        throw new Error("This browser cannot display PDF documents.");
    }

    const bytes = source instanceof Uint8Array ? source : await source.arrayBuffer();
    const frame = document.createElement("iframe");
    frame.title = title || "Print report";
    frame.tabIndex = -1;
    frame.setAttribute("aria-hidden", "true");
    frame.style.cssText = "position:fixed;bottom:0;right:0;width:1px;height:1px;border:0;opacity:0;pointer-events:none";
    const url = URL.createObjectURL(new Blob([bytes], { type: "application/pdf" }));
    const release = () => {
        frame.remove();
        URL.revokeObjectURL(url);
    };

    try {
        await new Promise((resolve, reject) => {
            const timer = setTimeout(() => reject(new Error("The PDF did not load in time.")), 30_000);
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
        frame.contentWindow.print();
        releaseLastDocument?.();
        releaseLastDocument = release;
    } catch (error) {
        release();
        throw error;
    } finally {
        frame.onload = null;
        frame.onerror = null;
    }
}
