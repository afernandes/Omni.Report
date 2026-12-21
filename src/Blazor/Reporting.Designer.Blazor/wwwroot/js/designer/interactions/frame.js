// Translate viewport vectors and drop locations into local axes after undoing zoom.
export function localVector(surface, x, y) {
    switch (Number(surface?.dataset.frameAngle)) {
        case 90: return [y, -x];
        case 180: return [-x, -y];
        case 270: return [-y, x];
        default: return [x, y];
    }
}

export function localPoint(surface, event, zoom) {
    const rect = surface.getBoundingClientRect();
    const [x, y] = localVector(surface, event.clientX - rect.left, event.clientY - rect.top);
    const [w, h] = localVector(surface, rect.width, rect.height);
    return [(x - Math.min(0, w)) / zoom, (y - Math.min(0, h)) / zoom];
}
