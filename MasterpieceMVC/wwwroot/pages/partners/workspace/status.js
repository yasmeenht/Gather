// status.js
/* What the applicant sees after sending: under review, approved, or rejected.
   The status comes from the same shared request the admin screen changes. */
(() => {
    'use strict';
    const { esc } = HubVisuals, store = HubStore;
    function timeline(status) {
        const decided = status !== 'pending';
        const decision = status === 'approved' ? 'Approved: welcome aboard' : status === 'rejected' ? 'Not approved this time' : 'Waiting for the review';
        return `<ol class="h-timeline"><li class="done"><i></i><b>Submitted</b><span>We received your application</span></li>
            <li class="${decided ? 'done' : 'now'}"><i></i><b>Admin review</b><span>${decided ? 'Reviewed by the Gather team' : 'In progress · usually within a day'}</span></li>
            <li class="${status === 'approved' ? 'done' : status === 'rejected' ? 'bad' : ''}"><i></i><b>Decision</b><span>${decision}</span></li></ol>`;
    }

    function render() {
        const request = store.myApplication(), type = HubData.types[request.typeId];
        const card = HubLanding.listingCard({ business: request.business, city: request.city, details: request.details }, type, '★ ' + (request.status === 'approved' ? 'Approved partner' : 'Preview'));
        const nav = `<nav class="h-nav dark"><a class="h-brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><span class="h-nav-tag">application status</span><button class="btn ghost" data-new-application>Apply with another business</button></nav>`;
        let headline, text, extra;
        if (request.status === 'pending') {
            headline = 'Application in review'; text = `Thanks, ${esc(request.owner.split(' ')[0])}! The Gather team is checking your details for ${esc(request.business)}.`;
            extra = `<div class="h-note"><b>What happens next</b><ol><li>We verify your private details (admins only).</li><li>You get a decision here.</li><li>Approved partners unlock their workspace.</li></ol></div>`;
        } else if (request.status === 'approved') {
            headline = 'Application approved'; text = `${esc(request.business)} is now a Gather partner. Here is your setup checklist.`;
            const workspace = store.state.workspaces[request.id];
            const completed = Boolean(workspace?.setup?.done);
            const step = workspace?.setup?.step || 0;
            const progress = HubSetup.steps(workspace || {type: type.id});
            extra = `<section class="approval-progress" aria-labelledby="approval-progress-title">
                <h2 id="approval-progress-title">Listing creation progress</h2>
                <ol>${progress.map((item, index) => `<li ${!completed && index === step ? 'aria-current="step"' : ''}><span>${completed || index < step ? '✓' : index + 1}</span>${esc(item.title)}</li>`).join('')}</ol>
                <button class="btn y" data-open-ws="1">${completed ? 'Open my workspace' : step ? 'Resume listing setup' : 'Start listing setup'} →</button></section>`;
        } else if (request.status === 'suspended') {
            headline = 'Listing suspended'; text = 'Review the decision in your workspace.';
            extra = '<button class="btn y" data-open-ws="1">Open my workspace →</button>';
        } else {
            headline = 'Not approved yet'; text = 'Thanks for applying. The team left you a note:';
            extra = `<blockquote class="h-reason">${esc(request.reason)}</blockquote><button class="btn" data-edit="1">Edit and resubmit</button>`;
        }
        return `<section class="h-status ${request.status}" style="--tc:${type.color};--tc2:${type.color2}">${nav}
            <div class="h-status-grid"><div class="h-status-copy"><div class="h-stamp">${request.status === 'pending' ? 'IN REVIEW' : request.status.toUpperCase()}</div>
                <div class="hand">${{ approved: 'welcome to the crew', pending: 'sit tight' }[request.status] || 'a note for you'}</div><h1>${headline}</h1><p>${text}</p>${timeline(request.status)}${extra}</div>
                <aside class="h-live-col"><div class="hand">your card on Gather</div><div class="h-tilt">${card}</div></aside></div></section>`;
    }

    document.querySelector('#hub').addEventListener('click', event => {
        if (event.target.closest('[data-open-ws]')) {
            location.href = '/pages/partners/partners.html?workspace=true';
            return;
        }
        if (!event.target.closest('[data-edit]')) return;
        const request = store.myApplication(); // load the application back into the form
        store.set({ view: 'apply', step: 0, enter: true, typeId: request.typeId, editingId: request.id,
            draft: { owner: request.owner, email: request.email, phone: request.phone, whatsapp: request.whatsapp, business: request.business, city: request.city, area: request.area, streetAddress: request.streetAddress, mapLocation: request.mapLocation, ...request.details, ...request.proof } });
    });
    window.HubStatus = { render };
})();
