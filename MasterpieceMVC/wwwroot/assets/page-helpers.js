/* Small helpers every page shares. _Layout loads this file right after api.js.
   - GatherPage.escape(text): makes text safe to put into markup. Use it for everything a person typed.
   - GatherPage.avatar(member) and avatarStack(list): the round picture, or initials when there is no picture.
   - GatherPage.money(amount): "5 JD", "Free" for 0, "Price unavailable" when the price is unknown.
   - GatherPage.unavailable(option): the notice for a saved option that can no longer be booked (the server decides).
   - GatherPage.imageUrl(url): the address when it is a normal picture address, otherwise an empty text.
   - GatherPage.reasons(list): the "why this place" lines, with a tick or a cross.
   A picture that cannot be loaded (deleted, or no longer allowed) is replaced by initials or by a short note. */
(() => {
    'use strict';
    const entities = { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' };
    const escape = (value) => String(value ?? '').replace(/[&<>"']/g, (char) => entities[char]);

    const initials = (name) => String(name ?? '').trim().split(/\s+/)
        .map((word) => word.charAt(0)).join('').slice(0, 2).toUpperCase();

    // Only web pages, files of this site, and pictures the person has just chosen. No scripts and no SVG data.
    function imageUrl(url) {
        const text = String(url ?? '').trim();
        if (/^data:/i.test(text)) return /^data:image\/(png|jpe?g|webp|gif|avif);/i.test(text) ? text : '';
        if (/^[a-z][a-z0-9+.-]*:/i.test(text)) return /^(https?|blob):/i.test(text) ? text : '';
        return text;
    }

    // The server decides whose picture this person may see: without an address the page shows initials.
    function avatarContent(member) {
        const letters = escape(initials(member.name));
        const url = imageUrl(member.avatar || (member.id === 'me' ? window.gatherCurrentUser?.avatar : ''));
        return url ? `<img src="${escape(url)}" alt="" data-initials="${letters}">` : letters;
    }

    function avatar(member, className = '', extra = '') {
        return `<span class="av c${Number(member.c) || 0} ${className}" title="${escape(member.name)}" ${extra}>${avatarContent(member)}</span>`;
    }

    function avatarStack(members, className = '', shown = 6) {
        const more = members.length - shown;
        return `<span class="stack ${className}">${members.slice(0, shown)
            .map((member, index) => avatar(member, '', `style="--i:${index}"`)).join('')}${more > 0
            ? `<span class="av sm c2" style="margin-left:-9px">+${more}</span>` : ''}</span>`;
    }

    function money(amount) {
        if (amount === null || amount === undefined || amount === '' || !Number.isFinite(Number(amount))) return 'Price unavailable';
        return Number(amount) === 0 ? 'Free' : Number(amount) + ' JD';
    }

    // available is true, false, or missing when the server did not check (older results and locked plans).
    function unavailable(option) {
        return option?.available === false
            ? `<p class="optionUnavailable"><b>No longer available.</b> ${escape(option.unavailableReason || '')}</p>` : '';
    }

    // The "why" list. Reasons that speak against a place get a cross instead of a tick (texts from RuleScorer).
    const against = /^(Over|Outside|Not|Does not|In another|City unknown)\b|above|shortens|further|Misses|Limited|Sits|Closes/i;
    const reasons = (list) => (list || [])
        .map((text) => `<li class="${against.test(text) ? 'no' : ''}">${escape(text)}</li>`).join('');

    // "error" does not bubble, so this listens in the capture phase and covers markup added later too.
    document.addEventListener('error', (event) => {
        const image = event.target;
        if (!(image instanceof HTMLImageElement)) return;
        if (image.dataset.initials !== undefined) {
            image.replaceWith(image.dataset.initials);
        } else if (image.matches('.provider-photo img, .ph img.ok')) {
            const note = document.createElement('span');
            note.className = 'photoMissing';
            note.textContent = 'Photo not available';
            image.replaceWith(note);
        }
    }, true);

    window.GatherPage = { escape, initials, imageUrl, avatarContent, avatar, avatarStack, money, unavailable, reasons };
})();
