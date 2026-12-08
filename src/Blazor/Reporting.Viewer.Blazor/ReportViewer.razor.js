export function getZoomPercent(page, baseWidth) {
    return page?.isConnected ? page.getBoundingClientRect().width * 100 / baseWidth : 0;
}
