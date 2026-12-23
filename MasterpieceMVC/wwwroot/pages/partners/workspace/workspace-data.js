// workspace-data.js
/* Restaurant workspace data and the small calculations the screens share
   (completion checklist, offer status). The workspace itself comes from GET /api/hub/{partnerId}. */
(() => {
    'use strict';
    const TODAY = [new Date()].map(d => [d.getFullYear(), d.getMonth() + 1, d.getDate()].map(n => String(n).padStart(2, '0')).join('-'))[0];
    const palettes = HUB_ART_PALETTES;
    const jd = amount => `${Number(amount).toFixed(2)} JD`;

    function offerStatus(offer) { return GatherProviders.offerStatus(offer); }
    function offerLabel(offer) { return offer.kind === 'percent' ? `${offer.value}% off` : offer.kind === 'free' ? `Free ${offer.value}` : `${jd(offer.value)} per person`; }

    function hoursSummary(ws) {
        const open = ws.profile.hours.filter(day => !day.closed);
        return open.length ? `Open ${open.length} days · ${open[0].open}–${open[0].close}` : 'Hours not set';
    }

    // The checklist drives the completion ring and what is required to publish.
    function completion(ws) {
        const items = [
            { id: 'description', label: 'Write your story', hint: 'A short description (40+ characters)', done: ws.profile.description.trim().length >= 40, tab: 'profile', required: true },
            { id: 'photos', label: 'Add 3+ photos', hint: `${ws.gallery.length} added`, done: ws.gallery.length >= 3, tab: 'gallery', required: true },
            { id: 'menu', label: 'Build your menu', hint: `${ws.menu.items.filter(i => !i.hidden).length} of 5 dishes added (5 are needed to publish)`, done: ws.menu.items.filter(i => !i.hidden).length >= 5, tab: 'menu', required: true },
            { id: 'hours', label: 'Set opening hours', hint: hoursSummary(ws), done: ws.profile.hours.some(day => !day.closed), tab: 'profile', required: false },
            { id: 'capacity', label: 'Set group capacity', hint: `Up to ${ws.profile.capacity.maxGroup} guests`, done: ws.profile.capacity.maxGroup > 0, tab: 'profile', required: false },
            { id: 'offer', label: 'Publish a group offer', hint: 'One live or scheduled offer', done: ws.offers.some(offer => offerStatus(offer) !== 'expired'), tab: 'offers', required: false }
        ];
        const doneCount = items.filter(item => item.done).length;
        return { items, doneCount, percent: Math.round((doneCount / items.length) * 100), missing: items.filter(item => item.required && !item.done) };
    }

    window.HubWS = { TODAY, palettes, jd, offerStatus, offerLabel, hoursSummary, completion };
})();
