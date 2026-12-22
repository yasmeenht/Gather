/* Keeps an unfinished create-room draft and an invitation code for this browser tab only.
   Everything that is saved for good lives on the server. */
(() => {
    const memory = new Map();
    let storage = null;
    try {
        sessionStorage.setItem('gather.test', '1');
        sessionStorage.removeItem('gather.test');
        storage = sessionStorage;
    } catch { /* Storage is blocked: keep values for this page only. */ }
    window.GatherPreviewState = {
        getItem: key => storage ? storage.getItem(key) : memory.get(key) ?? null,
        setItem: (key, value) => storage ? storage.setItem(key, String(value)) : memory.set(key, String(value)),
        removeItem: key => storage ? storage.removeItem(key) : memory.delete(key),
        clear: () => {
            if (!storage) return memory.clear();
            for (const key of Object.keys(storage)) if (key.startsWith('gather.')) storage.removeItem(key);
        }
    };
})();
