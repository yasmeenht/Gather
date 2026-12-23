// provider-kinds.js
/* Provider kinds: every provider type (restaurant, activity, guide, events) registers one entry in HubWS.kinds:
     tabs, completion(ws), listings(ws), board (request board wording), profilePanel (its own profile fields).
   Shared screens (gallery, requests, setup) read from the entry for ws.type. */
(() => {
    'use strict';
    const W = HubWS, kinds = {};
    const kind = ws => kinds[(ws && ws.type) || 'restaurant'];
    const visible = item => !(item && item.mod && item.mod.status === 'hidden');
    const dayLabel = iso => new Date(iso + 'T12:00:00').toLocaleDateString('en-GB', { weekday: 'short', day: 'numeric', month: 'short' });
    const left = (capacity, booked) => Math.max(0, capacity - booked);
    // [chip colour, label] describing how full a session is.
    const fill = (capacity, booked) => { const l = left(capacity, booked);
        return l === 0 ? ['coral', 'Full'] : l <= Math.max(1, Math.floor(capacity * .2)) ? ['but', `Only ${l} left`] : ['mint', `${l} spots left`]; };
    const meter = (capacity, booked) => `<div class="h-meter" role="img" aria-label="${booked} of ${capacity} booked"><i style="width:${Math.min(100, capacity ? (booked / capacity) * 100 : 0)}%"></i></div>`;

    const photoTask = ws => ({ id: 'photos', label: 'Add 3+ photos', hint: `${ws.gallery.length} added`, done: ws.gallery.length >= 3, tab: 'gallery', required: true });
    const storyTask = ws => ({ id: 'description', label: 'Write your story', hint: 'A short description (40+ characters)', done: ws.profile.description.trim().length >= 40, tab: 'profile', required: true });
    const finish = items => { const doneCount = items.filter(i => i.done).length;
        return { items, doneCount, percent: Math.round((doneCount / items.length) * 100), missing: items.filter(i => i.required && !i.done) }; };

    kinds.restaurant = {
        tabs: [['profile', 'Profile'], ['gallery', 'Gallery'], ['menu', 'Menu Studio'], ['offers', 'Offers'], ['inquiries', 'Inquiries']],
        completion: W.completion,
        listings: ws => ws.offers.map(o => ({ id: o.id, title: o.title, sub: W.offerLabel(o), item: o, kind: 'Offer' }))
    };

    Object.assign(W, { kinds, kind, visible, dayLabel, left, fill, meter, photoTask, storyTask, finish,
        completion: ws => kind(ws).completion(ws),
        upcoming: iso => iso >= W.TODAY });
})();
