// accounts.js
(() => {
    'use strict';
    const store = HubStore, s = store.state;
    // Opens the applicant's own workspace in the workspace shell.
    function open(id) { const ws = s.workspaces[id]; if (!ws) return;
        store.set({ role: 'applicant', view: 'workspace', wsId: id, wsTab: ws.eventProfile ? 'about' : 'profile', tourEdit: null, enter: true, openId: null }); }
    window.HubAccounts = { open };
})();
