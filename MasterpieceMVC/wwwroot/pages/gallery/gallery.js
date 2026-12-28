/* The gallery studio. Razor draws every photo, panel and dialog, and every change is a form (Views/Memories).
   This file only helps: it shows panels, previews what is typed, filters, drags, animates and opens the large view. */
(() => {
    'use strict';
    const find = (selector, root = document) => root.querySelector(selector);
    const findAll = (selector, root = document) => [...root.querySelectorAll(selector)];
    const readOnlyMessage = 'This room is suspended. Its gallery is read-only.';

    // What is open on the page. It survives a saved change, because the server draws the page again.
    const state = { panel: null, photo: null, person: '', preview: false, hint: true };

    /* ---------- showing the state ---------- */
    function photosShown() {
        return findAll('#gwall .gi').filter(photo => !photo.hidden);
    }

    function show() {
        const page = find('#gpage');
        page.classList.toggle('pv', state.preview);
        findAll('.gtog button').forEach(button => button.classList.toggle('on', (button.dataset.mode === 'preview') === state.preview));
        findAll('#gwall .gi').forEach(photo => photo.classList.toggle('sel', photo.dataset.id === state.photo));
        findAll('#gdock [data-panel]').forEach(button => button.classList.toggle('on', button.dataset.panel === state.panel));
        find('#gdock [data-panel="photo"]').disabled = !state.photo;
        if (!state.hint) find('#gdock .hint')?.remove();
        findAll('[data-panel-of]').forEach(panel => {
            panel.hidden = panel.dataset.panelOf !== state.panel || (state.panel === 'photo' && panel.dataset.photo !== state.photo);
        });
    }

    // Show only the photos with one person. The note follows the second photo and the ticket the fourth.
    function filter() {
        findAll('[data-act="filter"]').forEach(button => button.classList.toggle('on', button.dataset.person === state.person));
        const wall = find('#gwall');
        for (const photo of findAll('.gi', wall)) {
            photo.hidden = state.person !== '' && !photo.dataset.people.split('|').includes(state.person);
            photo.style.display = photo.hidden ? 'none' : '';
        }
        const shown = photosShown();
        shown.forEach((photo, index) => photo.style.setProperty('--n', index));
        const place = (extra, after) => {
            if (!extra) return;
            extra.style.display = after ? '' : 'none';
            after?.after(extra);
        };
        place(find('.gx.sticky', wall), shown[1]);
        place(find('.gx.tkt', wall), shown[3]);
        find('.gempty[data-nobody]', wall)?.remove();
        if (!shown.length && state.person) {
            wall.append(find('#nobodyFound').content.cloneNode(true));
            find('.gempty', wall).dataset.nobody = 'true';
        }
    }

    function enterPhotos() {
        const wall = find('#gwall');
        wall.classList.add('anim');
        setTimeout(() => wall.classList.remove('anim'), 1800);
    }

    /* ---------- after a saved change ---------- */
    let before = null, scrolled = 0;
    // Remember where every photo is, so that a moved photo can glide from its old place to its new one.
    document.addEventListener('submit', event => {
        scrolled = find('[data-panel-of]:not([hidden]) .gpanel')?.scrollTop || 0;
        before = event.target.matches('[data-motion="flip"]')
            ? new Map(photosShown().map(photo => [photo.dataset.id, photo.getBoundingClientRect()])) : null;
    }, true);

    function glide() {
        for (const photo of photosShown()) {
            const old = before.get(photo.dataset.id), now = photo.getBoundingClientRect();
            if (!old || Math.abs(old.left - now.left) + Math.abs(old.top - now.top) <= 2) continue;
            photo.animate([{ translate: old.left - now.left + 'px ' + (old.top - now.top) + 'px' }, { translate: '0 0' }],
                { duration: 650, easing: 'cubic-bezier(.2,.8,.2,1)' });
        }
    }

    document.addEventListener('gather:updated', () => {
        if (!find('#gpage')) return;
        find('#gwall').classList.remove('anim');
        if (state.photo && !find(`.gi[data-id="${state.photo}"]`)) { state.photo = null; state.panel = null; }
        const added = find('#gpage').dataset.justAdded;
        if (added) finishUpload(Number(added)); else gatherPhotos.close();
        show();
        filter();
        const panel = find('[data-panel-of]:not([hidden]) .gpanel');
        if (panel) panel.scrollTop = scrolled;
        if (before) glide();
        before = null;
        gatherLightbox.refresh();
        loadRecap();
    });

    /* ---------- typing shows at once; leaving the field saves ---------- */
    const live = {
        title: input => { find('#gtitle').textContent = input.value || 'Untitled'; },
        note: input => findAll('.gx .sn').forEach(note => { note.textContent = '“' + input.value + '”'; note.parentElement.hidden = !input.value.trim(); }),
        caption: input => { find(`.gi[data-id="${state.photo}"] .gcap`).textContent = input.value; },
        tilt: input => {
            find(`.gi[data-id="${state.photo}"]`).style.setProperty('--r', input.value + 'deg');
            input.previousElementSibling.textContent = 'Tilt · ' + input.value + '°';
        },
        background: input => {
            const rgb = parseInt(input.value.slice(1), 16);
            const dark = (rgb >> 16) * .299 + ((rgb >> 8) & 255) * .587 + (rgb & 255) * .114 < 140;
            find('#gpage').style.setProperty('--gb', input.value);
            find('#gpage').style.setProperty('--gi', dark ? '#fff' : '#0E1630');
        },
        accent: input => find('#gpage').style.setProperty('--ga', input.value)
    };
    document.addEventListener('input', event => live[event.target.dataset.live]?.(event.target));
    document.addEventListener('change', event => {
        if (event.target.form?.matches('[data-autosave]') && !event.target.readOnly) event.target.form.requestSubmit();
    });

    /* ---------- the large view (photo-lightbox.js) and adding photos (photo-upload.js) ---------- */
    function openLightbox(id) {
        gatherLightbox.open(photosShown().map(photo => photo.dataset.id), id);
    }

    function addFiles(files) {
        if (find('#gpage').dataset.readOnly === 'true') { gatherToast(readOnlyMessage); return; }
        gatherPhotos.open(find('#addPhotosAddress').dataset.dialogAddress, files);
    }

    function finishUpload(added) {
        gatherPhotos.finish(added);
        state.person = '';
        if (added) enterPhotos();
    }

    /* ---------- dragging: reorder photos and drop files ---------- */
    let dragged = null;
    const hasFiles = event => [...(event.dataTransfer?.types || [])].includes('Files');

    document.addEventListener('dragstart', event => {
        const photo = event.target.closest?.('.gi[data-id]');
        if (!photo) return;
        if (state.preview) { event.preventDefault(); return; }
        dragged = photo.dataset.id;
        photo.classList.add('drag');
        event.dataTransfer.effectAllowed = 'move';
        event.dataTransfer.setData('text/plain', dragged);
    });
    document.addEventListener('dragover', event => {
        if (hasFiles(event)) { event.preventDefault(); find('#gpage').classList.add('dropping'); return; }
        const photo = event.target.closest?.('.gi[data-id]');
        if (!photo || !dragged) return;
        event.preventDefault();
        findAll('.gi.over').forEach(other => other.classList.remove('over'));
        if (photo.dataset.id !== dragged) photo.classList.add('over');
    });
    document.addEventListener('dragleave', event => { if (!event.relatedTarget) find('#gpage').classList.remove('dropping'); });
    document.addEventListener('dragend', () => {
        dragged = null;
        findAll('.gi.drag,.gi.over').forEach(photo => photo.classList.remove('drag', 'over'));
    });
    document.addEventListener('drop', event => {
        find('#gpage').classList.remove('dropping');
        if (event.dataTransfer?.files.length) { event.preventDefault(); addFiles(event.dataTransfer.files); return; }
        const photo = event.target.closest?.('.gi[data-id]');
        if (!photo || !dragged) return;
        event.preventDefault();
        if (photo.dataset.id === dragged) return;
        const form = find('#movePhotoForm');
        form.elements.photoId.value = dragged;
        form.elements.position.value = findAll('#gwall .gi').sort((a, b) => a.dataset.index - b.dataset.index).indexOf(photo);
        dragged = null;
        form.requestSubmit();
    });

    /* ---------- buttons ---------- */
    const actions = {
        mode(button) {
            state.preview = button.dataset.mode === 'preview';
            if (state.preview) {
                state.photo = null;
                scrollTo({ top: 0, behavior: 'smooth' });
                find('.gpvx')?.focus({ preventScroll: true });
            }
            show();
        },
        panel(button) {
            state.hint = false;
            state.panel = state.panel === button.dataset.panel ? null : button.dataset.panel;
            show();
        },
        photo(photo) {
            if (state.preview) { openLightbox(photo.dataset.id); return; }
            Object.assign(state, { photo: photo.dataset.id, panel: 'photo', hint: false });
            show();
        },
        open(button) { openLightbox(button.closest('.gi')?.dataset.id || state.photo); },
        filter(button) { state.person = button.dataset.person; filter(); enterPhotos(); },
        add() {
            if (find('#gpage').dataset.readOnly === 'true') gatherToast(readOnlyMessage); else gatherPhotos.choose(addFiles);
        },
        async share() {
            try {
                await navigator.clipboard.writeText(location.href);
                gatherToast('Gallery link copied');
            } catch { gatherToast('Copy this page’s address to share the gallery'); }
        }
    };
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-act]');
        if (button && !button.disabled) actions[button.dataset.act]?.(button);
    });
    document.addEventListener('keydown', event => {
        // Photos are figures, so Enter and Space must open them the way a click does.
        if (event.target.matches?.('.gi[role=button], .gempty[role=button]') && (event.key === 'Enter' || event.key === ' ')) {
            event.preventDefault();
            event.target.click();
        }
    });

    /* ---------- the story of the day (written by the server, a moment after the page) ---------- */
    let story = null;
    async function loadRecap() {
        const card = find('#recapCard');
        if (story === null) {
            const response = await fetch(card.dataset.address, { headers: { 'X-Requested-With': 'XMLHttpRequest' } }).catch(() => null);
            story = response?.ok ? await response.text() : '';
        }
        if (!story) return;
        find('#recapCard').innerHTML = story;
        find('#recapCard').hidden = false;
    }

    enterPhotos();
    show();
    loadRecap();
})();
