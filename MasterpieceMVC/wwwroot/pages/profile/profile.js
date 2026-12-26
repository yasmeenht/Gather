/* The profile page. Razor draws everything, and every change is a form (Views/Profile).
   This file only helps: it shows the tabs, opens photos and dialogs, and keeps what is open after a saved change. */
(() => {
    'use strict';
    const find = (selector, root = document) => root.querySelector(selector);
    const findAll = (selector, root = document) => [...root.querySelectorAll(selector)];

    // What is open on the page. It survives a saved change, because the server draws the page again.
    const state = { tab: 'posts', pinned: [] };

    function show() {
        findAll('.ptab').forEach(button => button.classList.toggle('on', button.dataset.tab === state.tab));
        findAll('[data-tab-panel]').forEach(panel => { panel.hidden = panel.dataset.tabPanel !== state.tab; });
        findAll('a.hl1').forEach(gather => { if (state.pinned.includes(gather.dataset.room)) gather.style.display = ''; });
    }

    const addFiles = files => gatherPhotos.open(find('#pprof').dataset.addPhotos, files);

    const actions = {
        tab(button) { state.tab = button.dataset.tab; show(); },
        open(photo) {
            const ids = findAll('[data-photo]', photo.closest('.pgrid')).map(item => item.dataset.photo);
            gatherLightbox.open(ids, photo.dataset.photo);
        },
        add() { gatherPhotos.choose(addFiles); },
        picture() { find('#pictureForm input[type=file]').click(); },
        pin(button) { state.pinned.push(button.dataset.room); show(); gatherToast('Highlight selected'); },
        share() { gatherLightbox.close(); }
    };
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-act]');
        if (button && !button.disabled) actions[button.dataset.act]?.(button);
    });

    // Photos are figures, so Enter and Space must open them the way a click does.
    document.addEventListener('keydown', event => {
        if (event.target.matches?.('.pt[role=button]') && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); event.target.click(); }
    });

    // A new caption and a new profile picture are saved at once.
    document.addEventListener('change', event => {
        if (event.target.matches('.lbcap:not([readonly]), #pictureForm input[type=file]')) event.target.form.requestSubmit();
    });
    document.addEventListener('input', event => {
        if (event.target.id !== 'savedPlaceQuery') return;
        const search = find('#searchPlaces');
        search.dataset.dialog = search.dataset.dialog.split('?')[0] + '?q=' + encodeURIComponent(event.target.value);
    });

    // Files dropped anywhere on the page open the same dialog as "Add photo".
    document.addEventListener('dragover', event => {
        if ([...(event.dataTransfer?.types || [])].includes('Files')) event.preventDefault();
    });
    document.addEventListener('drop', event => {
        if (!event.dataTransfer?.files.length) return;
        event.preventDefault();
        addFiles(event.dataTransfer.files);
    });

    document.addEventListener('gather:updated', () => {
        const page = find('#pprof');
        if (!page) return;
        // The top bar is outside the replaced part, so give it the new picture too.
        find('.nav .av').innerHTML = find('.pavw .av').innerHTML;
        gatherLightbox.refresh();
        if (page.dataset.justAdded) {
            gatherPhotos.finish(Number(page.dataset.justAdded));
            if (page.dataset.justAdded !== '0') state.tab = 'posts';
        } else if (find('#searchPlaces')) {
            find('#searchPlaces').click(); // draws the Save and Remove buttons again
        } else if (!page.dataset.keepDialog) {
            gatherPhotos.close();
        }
        show();
    });
})();
