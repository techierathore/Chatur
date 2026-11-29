// Chatur — the main window's keyboard shortcuts (ShortcutInterop.cs). Each is Ctrl+key on Windows and ⌘+key on a
// Mac; either modifier is accepted everywhere, as the menu items that show them say (REQ-UI-073):
//   Ctrl+,  / ⌘,   Tools ▸ Settings
//   Ctrl+B  / ⌘B   Project ▸ Build
//   Ctrl+R  / ⌘R   Project ▸ Run
//   Ctrl+Shift+R / ⇧⌘R   Project ▸ Stop
// Listened for in the capture phase, so the editor does not eat them. Ctrl+R and ⌘R are always kept from the page
// (even while Run is greyed): in a browser or a web view they would reload the window and throw the work away.
const shortcuts = [
    { key: ',', shift: false, method: 'OnSettingsShortcut' },
    { key: 'b', shift: false, method: 'OnBuildShortcut' },
    { key: 'r', shift: false, method: 'OnRunShortcut' },
    { key: 'r', shift: true, method: 'OnStopShortcut' },
];

export function listen(dotNetRef) {
    const onKey = (e) => {
        if (e.altKey || !(e.ctrlKey || e.metaKey) || typeof e.key !== 'string') {
            return;
        }
        const key = e.key.toLowerCase();
        const match = shortcuts.find(s => s.key === key && s.shift === e.shiftKey);
        if (!match) {
            return;
        }
        e.preventDefault();
        e.stopPropagation();
        dotNetRef.invokeMethodAsync(match.method);
    };
    window.addEventListener('keydown', onKey, true);
    return { dispose: () => window.removeEventListener('keydown', onKey, true) };
}
