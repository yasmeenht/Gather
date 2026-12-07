// partners-store.js
/* The ONE shared place where Gather's partner data is saved.

   The Partner Hub already keeps its data in one object (HubStore.state): applications,
   workspaces, reports and promotions. This file does not create a second copy. It makes that
   same object last, so the whole journey survives a refresh:

   Partner Application -> Admin Review -> Approval -> Partner Setup -> Partner Hub -> Ongoing Management

   What this file does, in order:
   1. SETTINGS         the storage key and the partner statuses
   2. SAMPLE PARTNERS  12 extra applications so the admin has 20 to review
   3. SAVE AND LOAD    copy the state to window.GatherPreviewState and back
   4. OTHER TABS       the Gather admin tab and the Hub tab stay in sync
   5. RESET            a "Reset demo" button in the demo bar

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

    /* ---------- 2. SAMPLE PARTNERS ---------- */

    // Same field names as the 8 applications already in hub-data.js, so every screen can read them.
    function makeSample(id, typeId, status, business, owner, city, area, details, proof, submitted, reason = '') {
        const firstName = owner.split(' ')[0].toLowerCase();
        const phoneDigits = String(7000000 + id.length * 90001 + business.length * 137).slice(0, 7);
        return { id, typeId, status, business, owner, city, area, email: firstName + '@example.com',
            phone: '07 9' + phoneDigits, details, proof, submitted, reason };
    }

    // Ids s9 to s20 continue the s1 to s8 applications from hub-data.js: 20 partners in total.
    function createExtraSamples() {
        return [
            makeSample('s9', 'restaurant', 'pending', 'Sufra Garden Kitchen', 'Maha Tarawneh', 'Amman', 'Abdoun',
                { cuisine: ['Levantine', 'Café & desserts'], price: '$$ · 8–18 JD' }, { registration: '1204455', permit: 'HP-2026-071' }, '5 hours ago'),
            makeSample('s10', 'activity', 'pending', 'Jump Zone Aqaba', 'Yazan Rawashdeh', 'Aqaba', 'South Beach',
                { category: 'Sports', groupSize: '16+' }, { license: 'BL-61820', insurance: 'Delta Insurance' }, 'Yesterday'),
            makeSample('s11', 'guide', 'pending', 'Petra by Night · Lina Shaer', 'Lina Shaer', 'Wadi Musa (Petra)', 'Petra Gate',
                { languages: ['Arabic', 'English', 'Spanish'], expertise: ['History', 'Hiking'] }, { license: 'TG-30129', authority: 'Ministry of Tourism' }, '2 days ago'),
            makeSample('s12', 'restaurant', 'approved', 'Madaba Mosaic Kitchen', 'Ibrahim Nasser', 'Madaba', 'Church Street',
                { cuisine: ['Levantine', 'Grill'], price: '$ · under 8 JD' }, { registration: '1190377', permit: 'HP-2025-310' }, '3 weeks ago'),
            makeSample('s13', 'activity', 'approved', 'Clay & Co. Pottery Workshop', 'Rania Oweis', 'Amman', 'Weibdeh',
                { category: 'Workshop', groupSize: '7–15' }, { license: 'BL-44019', insurance: 'Jordan Insurance' }, '3 weeks ago'),
            makeSample('s14', 'guide', 'approved', 'Jerash Stories · Omar Zoubi', 'Omar Zoubi', 'Jerash', 'Old Town',
                { languages: ['Arabic', 'English', 'French'], expertise: ['History', 'Religious sites'] }, { license: 'TG-22190', authority: 'Ministry of Tourism' }, '1 month ago'),
            makeSample('s15', 'events', 'approved', 'Golden Hour Events', 'Salma Faouri', 'Amman', 'Khalda',
                { eventTypes: ['Graduations', 'Corporate'], guests: '80+' }, { registration: '2011950', portfolio: 'instagram.com/goldenhour.jo' }, '1 month ago'),
            makeSample('s16', 'restaurant', 'rejected', 'Quick Bite Corner', 'Hamza Dabbas', 'Irbid', 'University Street',
                { cuisine: ['Burgers'], price: '$ · under 8 JD' }, { registration: '12', permit: 'N/A' }, '4 days ago',
                'The commercial registration number is too short. Please send the full number and your health permit.'),
            makeSample('s17', 'events', 'rejected', 'Party Pals', 'Aya Mansour', 'Salt', 'Main Square',
                { eventTypes: ['Birthdays'], guests: 'Up to 30' }, { registration: '', portfolio: 'facebook.com/partypals' }, '5 days ago',
                'We could not verify a business registration. Please add the registration number and a portfolio link.'),
            makeSample('s18', 'activity', 'rejected', 'Midnight Racers', 'Tariq Haddad', 'Amman', 'Sweileh',
                { category: 'Sports', groupSize: '16+' }, { license: 'BL-00001', insurance: 'None' }, 'Last week',
                'Insurance is required for activities with equipment. Please add a valid insurance provider.'),
            makeSample('s19', 'guide', 'rejected', 'Desert Whisper Tours', 'Nadia Kayed', 'Aqaba', 'Marina',
                { languages: ['English'], expertise: ['Desert'] }, { license: 'TG-77777', authority: 'Unknown' }, 'Last week',
                'The issuing authority could not be confirmed. Please resubmit with your Ministry of Tourism license.'),
            makeSample('s20', 'restaurant', 'suspended', 'Blue Door Seafood', 'Fadi Khoury', 'Aqaba', 'Corniche',
                { cuisine: ['Seafood', 'Grill'], price: '$$$ · 18 JD+' }, { registration: '1175520', permit: 'HP-2024-209' }, '2 months ago',
                'Several groups reported prices that did not match the listing. Please update your offers and contact us.')
        ];
    }

    /* ---------- 3. SAVE AND LOAD ---------- */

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
            return null; // damaged text: start again from the sample data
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
        // First visit: add the extra samples to the 8 from hub-data.js, then save the starting point.
        state.requests = state.requests.concat(createExtraSamples());
        saveNow();
    }

    /* ---------- 4. OTHER TABS ---------- */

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

    /* ---------- 5. RESET ---------- */

    function resetDemo() {
        try { window.GatherPreviewState.removeItem(STORAGE_KEY); } catch (error) { /* nothing to remove */ }
        location.reload();
    }

    document.addEventListener('click', event => {
        if (!event.target.closest('[data-reset-demo]')) return;
        HubUI.confirm({ title: 'Reset the partner demo?',
            message: 'This removes every application, workspace and change saved in this browser and restores the 20 sample partners.',
            yesLabel: 'Yes, reset', onYes: resetDemo });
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
    window.PartnersStore = { STORAGE_KEY, STATUSES, save: saveNow, reset: resetDemo, getSummary };
})();
