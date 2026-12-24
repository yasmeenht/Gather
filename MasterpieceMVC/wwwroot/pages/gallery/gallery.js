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
        if (added) finishUpload(Number(added)); else closeDialog();
        show();
        filter();
        const panel = find('[data-panel-of]:not([hidden]) .gpanel');
        if (panel) panel.scrollTop = scrolled;
        if (before) glide();
        before = null;
        refreshLightbox();
        loadRecap();
    });

    /* ---------- typing shows at once; leaving the field saves ---------- */
    const live = {
        title: input => { find('#gtitle').textContent = input.value || 'Untitled'; },
        note: input => findAll('.gx .sn').forEach(note => { note.textContent = '“' + input.value + '”'; }),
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

    /* ---------- the large view ---------- */
    let large = null; // { ids, index }

    function openLightbox(id) {
        const box = find('#lightbox').content.cloneNode(true);
        large = { ids: photosShown().map(photo => photo.dataset.id), index: 0 };
        large.index = Math.max(0, large.ids.indexOf(id));
        for (const button of findAll('[data-act="lbgo"]', box)) {
            const index = large.ids.indexOf(button.dataset.photo);
            if (index < 0) button.remove(); else button.setAttribute('aria-label', 'Photo ' + (index + 1));
        }
        document.body.append(box);
        document.body.style.overflow = 'hidden';
        const view = find('#lb');
        let startX = 0;
        view.addEventListener('touchstart', event => { startX = event.touches[0].clientX; }, { passive: true });
        view.addEventListener('touchend', event => {
            const moved = event.changedTouches[0].clientX - startX;
            if (Math.abs(moved) > 60) stepLightbox(moved < 0 ? 1 : -1);
        });
        drawLightbox(0);
    }

    function largePhoto() {
        return find(`template[data-large-photo="${large.ids[large.index]}"]`)?.content.cloneNode(true);
    }

    function drawLightbox(direction) {
        const view = find('#lb'), content = largePhoto();
        find('.lbbg', view).style.backgroundImage = `url(${JSON.stringify(find('img', content).getAttribute('src'))})`;
        const figure = find('.lbf', content);
        figure.style.setProperty('--r', [-1.5, 1.2, -.8][large.index % 3] + 'deg');
        if (direction) figure.classList.add(direction < 0 ? 'l' : 'r');
        find('[data-position]', content).textContent = large.index + 1 + ' / ' + large.ids.length;
        find('.lbst', view).replaceChildren(content);
        for (const button of findAll('[data-act="lbgo"]', view)) {
            const on = button.dataset.photo === large.ids[large.index];
            button.classList.toggle('on', on);
            if (on) button.scrollIntoView({ inline: 'center', block: 'nearest' });
        }
    }

    function stepLightbox(step) {
        large.index = (large.index + step + large.ids.length) % large.ids.length;
        drawLightbox(step);
    }

    function closeLightbox() {
        find('#lb')?.remove();
        document.body.style.overflow = '';
        large = null;
    }

    // A like or a new caption was saved: take the heart, the count and the caption form from the fresh page.
    function refreshLightbox() {
        if (!large) return;
        const fresh = largePhoto();
        if (!fresh) { closeLightbox(); return; }
        const old = find('#lb .lbheart'), heart = find('.lbheart', fresh);
        const liked = heart.classList.contains('on') && !old.classList.contains('on');
        old.closest('form').replaceWith(heart.closest('form'));
        find('#lb [data-like-count]').textContent = find('[data-like-count]', fresh).textContent;
        if (liked) hearts(find('#lb .lbheart').getBoundingClientRect());
    }

    function hearts(from) {
        for (let index = 0; index < 7; index++) {
            const heart = document.createElement('span');
            heart.className = 'fh';
            heart.textContent = ['❤️', '💛', '💙', '✨'][index % 4];
            heart.style.left = from.left + from.width / 2 - 10 + 'px';
            heart.style.top = from.top + 'px';
            heart.style.setProperty('--dx', Math.random() * 120 - 60 + 'px');
            heart.style.animationDelay = index * 70 + 'ms';
            document.body.append(heart);
            setTimeout(() => heart.remove(), 1700);
        }
    }

    /* ---------- adding photos: the server's dialog, with one row for every chosen picture ---------- */
    let nextKey = 0;

    function chooseFiles(use) {
        if (find('#gpage').dataset.readOnly === 'true') { gatherToast(readOnlyMessage); return; }
        const input = document.createElement('input');
        input.type = 'file';
        input.accept = 'image/*';
        input.multiple = true;
        input.hidden = true;
        document.body.append(input);
        input.onchange = () => { if (input.files.length) use(input.files); input.remove(); };
        input.addEventListener('cancel', () => input.remove(), { once: true });
        input.click();
    }

    async function addFiles(files) {
        if (find('#gpage').dataset.readOnly === 'true') { gatherToast(readOnlyMessage); return; }
        const response = await fetch(find('#addPhotosAddress').dataset.dialogAddress, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) { gatherToast('That didn’t open. Reload the page and try again.'); return; }
        closeDialog();
        const scrim = document.createElement('div');
        scrim.className = 'scrim';
        scrim.innerHTML = '<div class="modal" role="dialog" aria-modal="true">' + await response.text() + '</div>';
        document.body.append(scrim);
        document.body.style.overflow = 'hidden';
        scrim.addEventListener('click', event => {
            if (event.target === scrim || event.target.closest('[data-close]')) closeDialog();
            else if (event.target.closest('[data-more]')) chooseFiles(addRows);
            else if (event.target.closest('[data-remove]')) removeRow(event.target.closest('.cmpi'));
        });
        addRows(files);
        find('.cmp input.in', scrim)?.focus();
    }

    function addRows(files) {
        const form = find('#addPhotosForm');
        for (const file of [...files].slice(0, 24)) {
            const key = nextKey++;
            const copy = template => {
                const holder = document.createElement('div');
                holder.innerHTML = find(template, form).innerHTML.replaceAll('KEY', key);
                return holder.firstElementChild;
            };
            const row = copy('[data-photo-row]');
            const one = new DataTransfer();
            one.items.add(file);
            find('input[type=file]', row).files = one.files;
            row.dataset.picture = URL.createObjectURL(file);
            find('img', row).src = row.dataset.picture;
            find('input.in', row).value = file.name.replace(/\.[^.]+$/, '').replace(/[-_]+/g, ' ').slice(0, 40);
            find('.cmp', form).append(row);
            find('[data-tag-lists]', form).append(copy('[data-tag-row]'));
        }
        numberRows();
    }

    function removeRow(row) {
        URL.revokeObjectURL(row.dataset.picture);
        find(`#addPhotosForm fieldset[data-key="${row.dataset.key}"]`).remove();
        row.remove();
        if (find('#addPhotosForm .cmpi')) numberRows(); else closeDialog();
    }

    function numberRows() {
        const rows = findAll('#addPhotosForm .cmpi');
        rows.forEach((row, index) => {
            row.style.setProperty('--i', index);
            find('.tb', row).style.setProperty('--r', [-3, 2, -1, 3][index % 4] + 'deg');
        });
        findAll('#addPhotosForm legend span').forEach((number, index) => { number.textContent = index + 1; });
        find('[data-photo-count]').textContent = rows.length + (rows.length > 1 ? ' photos' : ' photo');
    }

    // Saved pictures leave the dialog. Pictures after a problem stay, so they can be sent again.
    function finishUpload(added) {
        findAll('#addPhotosForm .cmpi').slice(0, added).forEach(removeRow);
        state.person = '';
        if (added) enterPhotos();
    }

    function closeDialog() {
        findAll('#addPhotosForm .cmpi').forEach(row => URL.revokeObjectURL(row.dataset.picture));
        find('.scrim')?.remove();
        document.body.style.overflow = large ? 'hidden' : '';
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
                gatherToast('Previewing — this is how friends see it');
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
        add() { chooseFiles(addFiles); },
        async share() {
            try {
                await navigator.clipboard.writeText(location.href);
                gatherToast('Gallery link copied');
            } catch { gatherToast('Copy this page’s address to share the gallery'); }
        },
        lbclose: closeLightbox,
        lbnav(button) { stepLightbox(Number(button.dataset.step)); },
        lbgo(button) {
            const index = large.ids.indexOf(button.dataset.photo), direction = index > large.index ? 1 : -1;
            if (index === large.index) return;
            large.index = index;
            drawLightbox(direction);
        }
    };
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-act]');
        if (button && !button.disabled) actions[button.dataset.act]?.(button);
        else if (event.target.id === 'lb' || event.target.classList.contains('lbst')) closeLightbox();
    });
    document.addEventListener('keydown', event => {
        // Photos are figures, so Enter and Space must open them the way a click does.
        if (event.target.matches?.('.gi[role=button]') && (event.key === 'Enter' || event.key === ' ')) {
            event.preventDefault();
            event.target.click();
        }
        if (!large) return;
        if (event.key === 'Escape') closeLightbox();
        else if (!/INPUT|TEXTAREA/.test(document.activeElement.tagName)) {
            if (event.key === 'ArrowRight') stepLightbox(1);
            if (event.key === 'ArrowLeft') stepLightbox(-1);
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
