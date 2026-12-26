/* Keeps an open page up to date without a reload by hand.
   <main data-live="studio" data-live-id="7" data-live-stamp="12" data-live-url="/Studio/Stamp/7" data-live-part="#studio">
   The server only says "something changed". The page then asks for the stamp, and loads the part again when the number is new.
   Without a live connection it asks by itself: every 15 seconds, or every minute while the connection works. */
(() => {
    'use strict';
    const place = () => document.querySelector('[data-live]');
    if (!place()) return;
    let connected = false;
    let busy = false;
    let again = false;
    let last = Date.now();

    // What the person typed but did not send survives the swap, and so does the place where they were.
    function remember(root) {
        const focused = document.activeElement;
        const key = field => field.id || field.name || (field.hasAttribute('data-find') ? 'find' : '');
        return {
            texts: [...root.querySelectorAll('textarea, input[type=search]')].filter(key).map(field => [key(field), field.value]),
            focus: root.contains(focused) ? key(focused) : '',
            range: focused?.selectionStart ?? null,
            scrolls: [...root.querySelectorAll('[data-keep-scroll]')].map(box => [box.dataset.keepScroll, box.scrollTop]),
            open: [...root.querySelectorAll('details[id][open]')].map(box => box.id)
        };
    }

    function restore(root, was) {
        const fields = [...root.querySelectorAll('textarea, input[type=search]')];
        const find = name => fields.find(field => field.id === name || field.name === name || (name === 'find' && field.hasAttribute('data-find')));
        for (const [name, value] of was.texts) {
            const field = find(name);
            if (field && value) { field.value = value; field.dispatchEvent(new Event('input', { bubbles: true })); }
        }
        const field = was.focus && find(was.focus);
        if (field) { field.focus({ preventScroll: true }); if (was.range !== null) field.setSelectionRange?.(was.range, was.range); }
        for (const [name, top] of was.scrolls) root.querySelector(`[data-keep-scroll="${name}"]`)?.scrollTo(0, top);
        for (const id of was.open) document.getElementById(id)?.setAttribute('open', '');
    }

    async function load() {
        const old = place();
        await window.gatherBeforeLive?.();
        const response = await fetch(location.href, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok || new URL(response.url).pathname !== location.pathname) { location.reload(); return; }
        const fresh = new DOMParser().parseFromString(await response.text(), 'text/html').querySelector(old.dataset.livePart);
        // A form that was just sent has replaced the part already.
        if (!fresh || place() !== old) return;
        const was = remember(old);
        old.replaceWith(fresh);
        restore(fresh, was);
        document.dispatchEvent(new CustomEvent('gather:updated', { detail: { element: fresh, live: true } }));
    }

    async function check() {
        if (busy) { again = true; return; }
        // Nothing moves under the hand of someone who is dragging or typing a number.
        if (document.hidden || window.gatherLiveWaits?.()) { again = true; return; }
        busy = true;
        again = false;
        last = Date.now();
        try {
            const response = await fetch(place().dataset.liveUrl, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
            if (response.status === 401 || response.status === 404) { location.reload(); return; }
            if (response.ok && String(await response.json()) !== place().dataset.liveStamp) await load();
        } catch { /* Offline. The next check tries again. */ }
        finally { busy = false; }
    }

    window.gatherLiveCheck = check;
    setInterval(() => { if (again || Date.now() - last > (connected ? 60000 : 15000)) check(); }, 1000);
    document.addEventListener('visibilitychange', () => { if (!document.hidden) check(); });

    if (!window.signalR) return;
    const connection = new signalR.HubConnectionBuilder().withUrl('/live/studio').withAutomaticReconnect([0, 2000, 10000, 30000, 60000])
        .configureLogging(signalR.LogLevel.None).build();
    const watch = async () => {
        const { live, liveId } = place().dataset;
        await connection.invoke(live === 'studio' ? 'WatchStudio' : 'WatchEvent', Number(liveId));
        connected = true;
        check();   // something may have changed while there was no connection
    };
    connection.on('changed', check);
    connection.onreconnecting(() => { connected = false; });
    connection.onreconnected(() => watch().catch(() => { connected = false; }));
    connection.onclose(() => { connected = false; });
    connection.start().then(watch).catch(() => { connected = false; });
})();
