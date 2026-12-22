/* Application requests for the existing partner wizard. */
(() => {
    const { state, set } = HubStore;
    let cityIds = new Map();
    let busy = false;

    async function refresh() {
        const response = await fetch('/api/partner-applications/mine', { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw Error('Could not load your application.');
        const { application, cities } = await response.json();
        HubData.cities = cities.map(city => city.name);
        cityIds = new Map(cities.map(city => [city.name, city.id]));
        HubData.cityIds = cityIds;
        const own = application && { ...application, id: String(application.id),
            submitted: new Date(application.submitted).toLocaleDateString(),
            proof: Object.fromEntries(Object.entries(application.proof).map(([kind, proof]) =>
                [kind, proof.downloadUrl ? proof : proof.text])) };
        const samples = state.requests.filter(request => /^s\d+$/.test(request.id));
        set({ requests: own ? [own, ...samples] : samples, myApplicationIds: own ? [own.id] : [],
            applicationId: own?.id ?? null, editingId: null });
        return own;
    }

    async function initialize() {
        const query = new URLSearchParams(location.search);
        if (query.has('organizer') && query.get('workspace') !== 'true') {
            await HubEventProfile.openPublic(query.get('organizer'));
            return;
        }
        if (!window.gatherCurrentUser) return;
        try {
            const own = await refresh();
            if (own) {
                if (query.get('workspace') === 'true' && own.partnerId) {
                    state.workspaces[own.id] = await HubApi.load(own.partnerId);
                    HubAccounts.open(own.id);
                    const workspace = state.workspaces[own.id];
                    const request = query.get('request');
                    if (request && workspace.inquiries.some(item => item.id === request)) {
                        set({ wsTab: 'inquiries' });
                        HubWorkspace.actions['inq-reply']({ dataset: { id: request } }, workspace);
                    }
                    if (workspace.partnerId && !workspace.setup.done && workspace.setup.step === 3 && workspace.menu)
                        HubApi.loadMenu(workspace);
                } else set({ view: 'status' });
            } else if (query.has('apply')) set({ view: 'choose' });
        } catch (error) { HubShell.toast(error.message); }
    }

    async function submit() {
        if (busy) return;
        const type = HubData.types[state.typeId], draft = state.draft;
        const form = new FormData();
        const answers = Object.fromEntries(type.specifics.map(field => [field.key, draft[field.key]]));
        for (const [key, value] of Object.entries({
            typeId: type.id, owner: draft.owner, business: draft.business, email: draft.email,
            phone: draft.phone, whatsapp: draft.whatsapp, cityId: cityIds.get(draft.city),
            area: draft.area, streetAddress: draft.streetAddress, mapLocation: GatherPartnerLocation.url(draft.mapLocation),
            consent: draft.consent, answers: JSON.stringify(answers), authority: draft.authority, portfolio: draft.portfolio
        })) if (value != null) form.append(key, value);
        for (const field of type.proof)
            if (draft[field.key] instanceof File) form.append(field.key, draft[field.key]);
        busy = true;
        const button = document.querySelector('[data-nav="next"]');
        if (button) button.disabled = true;
        try {
            await window.gatherPost('/api/partner-applications', form);
            await refresh();
            set({ view: 'status', draft: {}, errors: [], enter: true });
        } catch (error) {
            HubShell.toast(error.message);
        } finally {
            busy = false;
            if (button) button.disabled = false;
        }
    }

    window.HubApplications = { initialize, submit };
})();
