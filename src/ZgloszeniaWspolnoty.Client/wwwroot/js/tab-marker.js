// Marks the browser tab, so SessionStore can tell its own session from one copied into a
// duplicated tab: browsers copy sessionStorage when duplicating a tab, but not window.name.
const prefix = "zgloszenia-tab:";

export function getTabMarker() {
    return window.name.startsWith(prefix) ? window.name.substring(prefix.length) : null;
}

export function setTabMarker(marker) {
    window.name = prefix + marker;
}
