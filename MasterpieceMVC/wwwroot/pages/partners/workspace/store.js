// store.js
/* The page's shared screen state. Applications and workspaces are loaded from the server
   (partner-applications.js and hub-api.js); a refresh loads them again. */
(() => {
    'use strict';
    const listeners = [];
    const state = {
        role: 'applicant', view: 'landing', typeId: null, step: 0, enter: true, errors: [],
        draft: {}, applicationId: null, myApplicationIds: [], editingId: null, requests: [],
        wsId: null, workspaces: {}, wsTab: 'profile', openId: null
    };
    // state.workspace always points at the workspace of the current account (state.wsId).
    Object.defineProperty(state, 'workspace', { enumerable: true,
        get() { return state.workspaces[state.wsId] || null; },
        set(value) { if (state.wsId) state.workspaces[state.wsId] = value; } });
    const subscribe = listener => listeners.push(listener);
    function set(changes) { Object.assign(state, changes); listeners.forEach(listener => listener()); }

    function submitApplication() { return window.HubApplications.submit(); }

    const myApplication = () => state.requests.find(request => request.id === state.applicationId);
    // Every application this browser has sent, oldest first.
    const myApplications = () => state.myApplicationIds.map(id => state.requests.find(request => request.id === id)).filter(Boolean);
    // Switches the applicant to one of their own applications (status page, setup or workspace).
    function openApplication(id) {
        if (!state.requests.some(request => request.id === id)) return;
        set({ role: 'applicant', applicationId: id, view: 'status', openId: null, tourEdit: null, enter: true });
    }
    // Starts a blank application for another business.
    function startNewApplication() {
        set({ role: 'applicant', view: 'choose', typeId: null, step: 0, draft: {}, errors: [], editingId: null, openId: null, enter: true });
    }
    const currentRequest = () => state.requests.find(request => request.id === state.wsId);
    window.HubStore = { state, subscribe, set, submitApplication, myApplication, myApplications, openApplication, startNewApplication, currentRequest };
})();
