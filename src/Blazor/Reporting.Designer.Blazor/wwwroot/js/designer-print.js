// Preserve the Designer's public JS entry points for existing hosts.
(function () {
    const moduleUrl = new URL("_content/Reporting.Viewer.Blazor/reporting-print.js", document.baseURI);

    window.omniDesignerPrint = Object.freeze({
        async printPdfBlob(bytes, options) {
            const { printPdf } = await import(moduleUrl.href);
            await printPdf(bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes), options?.title);
        },
        describeHost() {
            return { directPrintSupported: false, userAgent: navigator.userAgent || "" };
        }
    });
})();
