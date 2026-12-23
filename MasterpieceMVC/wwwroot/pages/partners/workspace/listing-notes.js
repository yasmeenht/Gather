// listing-notes.js
/* The note under a listing that Gather moderation has hidden, and the button that asks for a review.
   A dish its owner hid (canShow) gets no note: the owner can show it again. */
(() => {
    'use strict';
    const { esc } = HubVisuals, WS = HubWorkspace;
    WS.itemNote = item => item.mod?.status === 'hidden' && !item.canShow ? `<div class="h-itemnote"><span class="chip coral sm">Hidden by Gather</span><small class="h-modwhy">${esc(item.mod.reason || '')}</small>${item.mod.review
        ? '<span class="chip sm">Review requested</span>' : `<button class="h-linkbtn" data-ws="mod-review" data-id="${item.id}">Request a review</button>`}</div>` : '';
    WS.actions['mod-review'] = (target, ws) => HubApi.change(ws, 'listings/' + target.dataset.id + '/request-review', {}, 'Review requested.');
})();
