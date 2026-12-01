/* Temporary front-end state for pages that are not connected to the database yet.
   It lasts until the browser tab closes. Remove this file once no script uses GatherPreviewState. */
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
