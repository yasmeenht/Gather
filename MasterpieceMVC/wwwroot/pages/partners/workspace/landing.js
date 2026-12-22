// landing.js
/* Partner landing page and the "choose your provider type" screen. */
(() => {
    'use strict';
    const { esc, art } = HubVisuals, types = HubData.types;

    // A recommendation-style card, reused by the landing hero, the wizard and the status screens.
    function listingCard(data, type, badge = '★ Best match for your group') {
        const tags = Object.values(data.details || {}).flat().filter(Boolean);
        const chips = tags.length ? tags.map(tag => `<span class="chip sm">${esc(tag)}</span>`).join('') : '<span class="chip sm">Your tags appear here</span>';
        return `<article class="h-card">
            <div class="h-card-art">${art(type.art, type.color, type.color2)}<span class="chip h-badge">${badge}</span></div>
            <div class="h-card-body"><span class="cap">${esc(type.short)} · ${esc(data.city || 'Your city')}</span>
            <h3>${esc(data.business || 'Your business name')}</h3><div class="h-tags">${chips}</div></div></article>`;
    }

    function renderLanding() {
        const steps = [
            ['Tell us what you offer', 'Choose your partner type, then add contact, location, and verification details.'],
            ['Build your listing', 'After approval, add photos and the details groups need, from menu prices to the places you guide.'],
            ['Publish and reply', 'Publish your listing when it’s ready and manage requests from your workspace.']
        ];
        const tools = [
            ['Give groups a feel for your place', 'Add photos, prices, and what’s included so people can choose with confidence.', 'terrace'],
            ['Keep your listing current', 'Update menus, hours, activities, or the destinations you cover whenever they change.', 'castle'],
            ['Get the details with every request', 'See the proposed date, time, and group size before you reply.', 'friends4']
        ];
        return `<div class="partner-landing">
            <header class="partner-header"><nav class="partner-container partner-landing-nav" aria-label="Partner navigation">
                <a class="h-brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a>
                <div class="partner-nav-links"><a href="#how">How it works</a><a href="#partner-tools">Partner tools</a></div>
                <div class="partner-nav-actions"><a href="login.html">Sign in</a><button type="button" class="partner-primary" data-go="choose">Become a partner</button></div>
            </nav></header>
            <section class="partner-hero"><div class="partner-container partner-hero-grid">
                <div class="partner-hero-copy">
                    <p class="partner-kicker">For restaurants, activities, guides, and event organizers</p>
                    <h1>Be the place <em>they pick.</em></h1>
                    <p>Get your business in front of groups planning their next outing in Jordan. Show them what you offer and manage their requests in one place.</p>
                    <div class="partner-hero-actions"><button type="button" class="partner-primary" data-go="choose">Start your application</button><a href="#how">See how it works ↓</a></div>
                </div>
                <div class="partner-hero-visual h-hero-art" aria-hidden="true"><div class="h-sun"></div><div class="h-orbit"></div>
                    <div class="h-polaroid p1">${art('picnic', '#FF6A4D', '#FFB199')}<span class="hand">mezze night</span></div>
                    <div class="h-polaroid p2">${art('castle', '#3FAE84', '#9BE3C4')}<span class="hand">Jerash, sunset</span></div>
                    <div class="h-live">${listingCard({business: 'Olive & Ember Grill', city: 'Amman', details: {cuisine: ['Levantine', 'Grill'], price: '$$ · 8–18 JD'}}, types.restaurant)}</div></div>
            </div></section>
            <section class="partner-process" id="how" aria-labelledby="partner-process"><div class="partner-container">
                <h2 id="partner-process">From application to your first group</h2>
                <ol class="partner-steps">
                    ${steps.map(([title, description], index) => `<li><span class="partner-step-number" aria-hidden="true">${index + 1}</span><h3>${title}</h3><p>${description}</p></li>`).join('')}
                </ol>
            </div></section>
            <section class="partner-tools" id="partner-tools"><div class="partner-container">
                <h2>What you can do on Gather</h2>
                <div class="partner-tool-grid">
                    ${tools.map(([title, description, photo]) => `<article><img src="../../assets/img/providers/${photo}.jpg" alt="" loading="lazy"><div><h3>${title}</h3><p>${description}</p></div></article>`).join('')}
                </div>
                <button type="button" class="partner-primary" data-go="choose">Choose how to partner</button>
            </div></section>
        </div>`;
    }

    function renderChooser() {
        const cards = Object.values(types).map(type => `<button class="h-type" style="--tc:${type.color};--tc2:${type.color2}" data-type="${type.id}">
            <span class="partner-type-label">${type.hand}</span><h3>${type.name}</h3>
            <p>${type.blurb}</p><ul>${type.perks.map(perk => `<li>${esc(perk)}</li>`).join('')}</ul><span class="btn">Apply as ${type.short.toLowerCase()}</span></button>`).join('');
        return `<section class="h-choose"><nav class="h-nav dark"><a class="h-brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a>
            <button class="btn ghost" data-go="landing">Back</button></nav>
            <div class="h-choose-head"><h1>How will you partner with Gather?</h1><p>Pick the option that fits what you offer. We’ll tailor the application to you.</p></div><div class="h-types">${cards}</div></section>`;
    }

    document.querySelector('#hub').addEventListener('click', event => {
        const go = event.target.closest('[data-go]'), pickedType = event.target.closest('[data-type]');
        if ((pickedType || go?.dataset.go === 'choose') && !window.gatherCurrentUser) {
            location.href = '/pages/login/login.html?returnUrl=' + encodeURIComponent('/pages/partners/partners.html?apply=1');
            return;
        }
        if (go) HubStore.set({ view: go.dataset.go === 'choose' && HubStore.state.applicationId ? 'status' : go.dataset.go, enter: true });
        if (pickedType) HubStore.set({ view: 'apply', typeId: pickedType.dataset.type, step: 0, draft: {}, errors: [], editingId: null, enter: true });
    });
    window.HubLanding = { renderLanding, renderChooser, listingCard };
})();
