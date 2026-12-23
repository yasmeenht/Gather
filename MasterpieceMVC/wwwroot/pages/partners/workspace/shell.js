// shell.js
/* Draws the right screen for the current view. */
(() => {
    'use strict';
    const { esc } = HubVisuals, store = HubStore, hub = document.querySelector('#hub');
    let lastScreen = '';

    function toast(message, subscriptionUrl) {
        const el = document.createElement('div');
        el.className = 'h-toast'; el.textContent = message;
        if (subscriptionUrl) {
            const link = document.createElement('a');
            link.href = subscriptionUrl;
            link.textContent = 'Subscription';
            el.append(' ', link);
        }
        document.querySelector('#toastHost').append(el);
        setTimeout(() => el.remove(), 3500);
    }

    function render() {
        const s = store.state;
        let screen;
        if (s.view === 'landing') screen = HubLanding.renderLanding(s);
        else if (s.view === 'choose') screen = HubLanding.renderChooser(s);
        else if (s.view === 'apply') screen = HubWizard.render(s);
        else if (s.view === 'workspace') screen = HubWorkspace.render(s);
        else screen = HubStatus.render(s);
        hub.innerHTML = screen;
        if (s.workspace?.readOnly && s.view === 'workspace') {
            hub.querySelectorAll('main button:not([data-ws="tab"]), main input, main textarea, main select').forEach(control => { control.disabled = true; });
        }
        // The workspace draws its own <main>; the other screens use the container as the main landmark.
        hub.toggleAttribute('role', false);
        if (!hub.querySelector('main')) hub.setAttribute('role', 'main');
        window.GatherProviderHub.animateLanding(hub);
        const screenKey = s.role + s.view + s.step + (s.workspace?.setup?.step ?? '') + s.wsTab + s.wsId + (s.view === 'status' ? store.myApplication()?.status : '') + (s.tourEdit || '');
        if (screenKey !== lastScreen && !s.openId) {
            window.scrollTo({top: 0, behavior: 'instant'});
            const content = hub.querySelector('.h-step, .setup-content, .approval-progress');
            if (content && !matchMedia('(prefers-reduced-motion: reduce)').matches) {
                content.animate([{opacity: .8}, {opacity: 1}], {duration: 230, easing: 'ease-out'});
            }
        }
        lastScreen = screenKey;
    }

    hub.addEventListener('click', event => {
        const myApp = event.target.closest('[data-my-app]');
        if (myApp) return store.openApplication(myApp.dataset.myApp);
        if (event.target.closest('[data-new-application]')) return store.openApplication(store.state.applicationId);
        const role = event.target.closest('[data-role]');
        if (!role || role.dataset.role !== "applicant") return;
        // The applicant view shows the status screen once an application exists.
        const st = store.state;
        let view = st.view;
        if (st.applicationId && view === 'landing') view = 'status';
        store.set({ role: role.dataset.role, view, openId: null, enter: true });
    });

    window.HubShell = { toast };
    if (location.hash === "#admin") location.replace("/pages/admin/partners/partners.html");
    store.subscribe(render);
    render();
    window.HubApplications.initialize();
})();
