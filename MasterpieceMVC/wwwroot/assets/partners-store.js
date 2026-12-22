// partners-store.js
/* The ONE shared place where Gather's partner data is saved.

   The Partner Hub already keeps its data in one object (HubStore.state): applications,
   workspaces, reports and promotions. This file does not create a second copy. It makes that
   same object last, so the whole journey survives a refresh:

   Partner Application -> Admin Review -> Approval -> Partner Setup -> Partner Hub -> Ongoing Management

   What this file does, in order:
   1. SETTINGS         the storage key and the partner statuses
   2. SAVE AND LOAD    copy the state to window.GatherPreviewState and back
   3. OTHER TABS       the Gather admin tab and the Hub tab stay in sync

   window.GatherPreviewState is a small key/value box inside the browser. It keeps text, so we turn the
   state into JSON text with JSON.stringify and back into objects with JSON.parse.
   Load this file AFTER the Hub store and workspace scripts, and BEFORE hub-shell.js. */
(() => {
    'use strict';

    /* ---------- 1. SETTINGS ---------- */

    const STORAGE_KEY = 'gather.partners.v1';
    const SNAPSHOT_VERSION = 1;
    // The four statuses an application can have. "suspended" is an approved partner the admin paused.
    const STATUSES = ['pending', 'approved', 'rejected', 'suspended'];

    const store = HubStore;
    const state = store.state;
    let lastSavedText = '';   // the last JSON text we wrote or read, so we never save the same thing twice
    let lastSavedData = '';   // compare the data without its timestamp to prevent cross-tab save loops
    let storageIsFull = false; // true after the browser refuses a save, so we warn only once

    /* ---------- 2. SAVE AND LOAD ---------- */

    // Only the data that must last. Screen details (current tab, open dialog) are not saved.
    function createSnapshot() {
        return { version: SNAPSHOT_VERSION, savedAt: new Date().toISOString(),
            requests: state.requests.filter(request => /^s\d+$/.test(request.id)),
            applicationId: null, myApplicationIds: [],
            workspaces: Object.fromEntries(Object.entries(state.workspaces).filter(([id]) => /^s\d+$/.test(id))),
            reports: state.reports, promos: state.promos };
    }

    // blob: addresses only work until the tab closes, so they are dropped before saving.
    // Photos chosen in the Hub are saved as small data: images instead (see hub-ui.js).
    function dropTemporaryAddresses(key, value) {
        return (typeof value === 'string' && value.startsWith('blob:')) ? '' : value;
    }

    function saveNow() {
        let text, data;
        try {
            const snapshot = createSnapshot();
            data = snapshotData(snapshot);
            if (data === lastSavedData) return;
            text = JSON.stringify(snapshot, dropTemporaryAddresses);
        } catch (error) {
            return console.warn('Partners store: could not turn the state into text.', error);
        }
        if (text === lastSavedText) return; // nothing changed
        try {
            window.GatherPreviewState.setItem(STORAGE_KEY, text);
            lastSavedText = text;
            lastSavedData = data;
            storageIsFull = false;
        } catch (error) {
            // Private mode, blocked storage or a full box. The demo keeps working in memory.
            if (!storageIsFull && window.HubShell) HubShell.toast('Could not save in this browser. Changes will reset on refresh.');
            storageIsFull = true;
        }
    }

    // A timestamp changes on every call, even when the partner data has not changed.
    function snapshotData(snapshot) {
        return JSON.stringify({ ...snapshot, savedAt: undefined }, dropTemporaryAddresses);
    }

    function readSnapshot(text) {
        try {
            const snapshot = JSON.parse(text);
            const isValid = snapshot && snapshot.version === SNAPSHOT_VERSION && Array.isArray(snapshot.requests);
            return isValid ? snapshot : null;
        } catch (error) {
            return null; // damaged text: start empty
        }
    }

    // Replace the saved workspaces too, so removed data cannot linger in another tab.
    function applySnapshot(snapshot) {
        const real = state.requests.filter(request => /^\d+$/.test(request.id));
        const workspaces = Object.entries(state.workspaces).filter(([id]) => /^\d+$/.test(id));
        state.requests = [...real, ...snapshot.requests.filter(request => /^s\d+$/.test(request.id))];
        state.workspaces = { ...Object.fromEntries(Object.entries(snapshot.workspaces || {}).filter(([id]) => /^s\d+$/.test(id))),
            ...Object.fromEntries(workspaces) };
        for (const request of snapshot.requests) {
            const profile = state.workspaces[request.id]?.profile;
            if (!profile) continue;
            profile.streetAddress ??= request.streetAddress || '';
            profile.mapLocation ??= request.mapLocation || '';
            if (profile.mapCoordinates === undefined) {
                profile.mapCoordinates = window.GatherPartnerLocation.coordinates(profile.mapLocation);
            }
        }
        state.reports = snapshot.reports || [];
        state.promos = snapshot.promos || [];
    }

    function loadSavedState() {
        let text = null;
        try { text = window.GatherPreviewState.getItem(STORAGE_KEY); } catch (error) { /* storage blocked */ }
        const snapshot = text ? readSnapshot(text) : null;
        if (snapshot) {
            applySnapshot(snapshot);
            lastSavedText = text;
            lastSavedData = snapshotData(snapshot);
            // Someone who already applied returns to their status page, not the landing page.
            if (state.applicationId && state.requests.some(request => request.id === state.applicationId)) state.view = 'status';
            return;
        }
        saveNow();
    }

    /* ---------- 3. OTHER TABS ---------- */

    // The "storage" event fires in every OTHER tab when one tab saves. This is how an admin tab
    // sees a new application from the Hub tab without a server.
    window.addEventListener('storage', event => {
        if (event.key !== STORAGE_KEY && event.key !== null) return;
        // Reset in one Hub tab must also discard old state in the other Hub tabs.
        if (event.newValue === null) { location.reload(); return; }
        if (event.newValue === lastSavedText) return;
        const snapshot = readSnapshot(event.newValue);
        if (!snapshot) return;
        lastSavedText = event.newValue; // set first so our own save does not echo the same data back
        lastSavedData = snapshotData(snapshot);
        applySnapshot(snapshot);
        store.set({});                  // redraw the current screen with the new data
    });

    // The few counts other pages (like the Gather admin sidebar) may want to show.
    function getSummary() {
        const countStatus = status => state.requests.filter(request => request.status === status).length;
        return Object.fromEntries(STATUSES.map(status => [status, countStatus(status)]).concat([['total', state.requests.length]]));
    }

    /* ---------- WORKSPACES FOR APPROVED PARTNERS ---------- */

    // Every approved (or suspended) partner needs a workspace, because the admin can open it,
    // send notices to it, or suspend it. Partners who have not done their setup yet get a blank
    // one: HubSetup.fresh (hub-onboarding script) builds it, and its setup flow starts at step 1.
    function ensureWorkspaces() {
        state.requests.forEach(request => {
            const hasAccess = request.status === 'approved' || request.status === 'suspended';
            if (!hasAccess || state.workspaces[request.id] || !HubWS.kinds[request.typeId]) return;
            state.workspaces[request.id] = HubSetup.fresh(request);
        });
    }

    /* ---------- START ---------- */

    loadSavedState();
    ensureWorkspaces();
    saveNow();
    store.subscribe(saveNow); // runs after every store.set(), so every change is saved
    window.PartnersStore = { STORAGE_KEY, STATUSES, save: saveNow, getSummary };
})();
