/* Choosing photos and the "add photos" dialog of the Gallery and Profile pages.
   The server draws the dialog (form #addPhotosForm). This file copies its row template once for every chosen picture,
   replaces KEY by a number so that MVC binds the rows to a list, and shows the previews. */
(() => {
    'use strict';
    const find = (selector, root = document) => root.querySelector(selector);
    const findAll = (selector, root = document) => [...root.querySelectorAll(selector)];
    let nextKey = 0;
    let release;

    function choose(use) {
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

    async function open(address, files) {
        const response = await fetch(address, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) { gatherToast('That didn’t open. Reload the page and try again.'); return; }
        close();
        const scrim = document.createElement('div');
        scrim.className = 'scrim';
        scrim.innerHTML = '<div class="modal" role="dialog" aria-modal="true">' + await response.text() + '</div>';
        document.body.append(scrim);
        document.body.style.overflow = 'hidden';
        scrim.addEventListener('click', event => {
            if (event.target === scrim || event.target.closest('[data-close]')) close();
            else if (event.target.closest('[data-more]')) choose(addRows);
            else if (event.target.closest('[data-remove]')) removeRow(event.target.closest('.cmpi'));
        });
        const title = find('[data-title-many]', scrim);
        if (title && files.length > 1) title.textContent = title.dataset.titleMany;
        addRows(files);
        const opener = document.activeElement;
        find('.cmp input.in', scrim)?.focus();
        release = gatherDialog.hold(find('.modal', scrim), opener);
    }

    function addRows(files) {
        const form = find('#addPhotosForm');
        for (const file of [...files].slice(0, 24)) {
            const key = nextKey++;
            const copy = template => {
                const holder = document.createElement('div');
                holder.innerHTML = template.innerHTML.replaceAll('KEY', key);
                return holder.firstElementChild;
            };
            const row = copy(find('[data-photo-row]', form));
            const one = new DataTransfer();
            one.items.add(file);
            find('input[type=file]', row).files = one.files;
            row.dataset.picture = URL.createObjectURL(file);
            find('img', row).src = row.dataset.picture;
            find('input.in', row).value = file.name.replace(/\.[^.]+$/, '').replace(/[-_]+/g, ' ').slice(0, 40);
            find('.cmp', form).append(row);
            const tags = find('[data-tag-row]', form);
            if (tags) find('[data-tag-lists]', form).append(copy(tags));
        }
        numberRows();
    }

    function removeRow(row) {
        URL.revokeObjectURL(row.dataset.picture);
        find(`#addPhotosForm fieldset[data-key="${row.dataset.key}"]`)?.remove();
        row.remove();
        if (find('#addPhotosForm .cmpi')) numberRows(); else close();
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
    function finish(added) {
        findAll('#addPhotosForm .cmpi').slice(0, added).forEach(removeRow);
    }

    // Closes this dialog, and also one that page-dialog.js opened.
    function close() {
        findAll('#addPhotosForm .cmpi').forEach(row => URL.revokeObjectURL(row.dataset.picture));
        find('.scrim')?.remove();
        document.body.style.overflow = find('#lb') ? 'hidden' : '';
        release?.();
        release = null;
    }

    window.gatherPhotos = { choose, open, finish, close };
})();
