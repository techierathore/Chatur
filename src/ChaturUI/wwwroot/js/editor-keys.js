// Chatur — Ctrl+S on Windows, ⌘S on a Mac, saves the open file (EditorInterop.cs, REQ-FN-044). Listened for in the
// capture phase so the editor does not eat it, and kept from the browser, whose own Ctrl+S saves the web page.
export function listen(dotNetRef) {
    const onKey = (e) => {
        if (e.altKey || e.shiftKey || !(e.ctrlKey || e.metaKey) || typeof e.key !== 'string' || e.key.toLowerCase() !== 's') {
            return;
        }
        if (!document.querySelector('[data-testid="editor"] textarea')) {
            return;
        }
        e.preventDefault();
        e.stopPropagation();
        dotNetRef.invokeMethodAsync('OnSaveShortcut');
    };
    window.addEventListener('keydown', onKey, true);
    return { dispose: () => window.removeEventListener('keydown', onKey, true) };
}
