/* The board of a price offer (Views/Workspace/_EventOffer.cshtml): adds or removes feature lines and counts the total. */
(() => {
    'use strict';
    const host = document.querySelector('#modalHost');
    const boardOf = element => element.closest('[data-event-offer-board]');

    function updateTotal(board) {
        let total = 0;
        for (const line of board.querySelectorAll('[data-line]')) {
            const quantity = line.querySelector('[data-line-quantity]').valueAsNumber || 0;
            total += Number(line.dataset.price) * quantity * (line.dataset.perGuest ? Number(board.dataset.guests) : 1);
        }
        board.querySelector('[data-offer-total]').textContent = 'Estimated total · ' + total.toFixed(2) + ' JD';
    }

    // A feature that is already in the offer gets one more; otherwise its line is copied from the template.
    function add(board, id) {
        const quantity = board.querySelector(`[data-line="feature-${id}"] [data-line-quantity]`);
        if (quantity) quantity.value = Math.min(32767, (quantity.valueAsNumber || 0) + 1);
        else board.querySelector('[data-offer-lines]').append(board.querySelector(`[data-extra-line="${id}"]`).content.cloneNode(true));
        updateTotal(board);
    }

    host.addEventListener('click', event => {
        const board = boardOf(event.target);
        const extra = event.target.closest('[data-extra-id]');
        if (extra) add(board, extra.dataset.extraId);
        if (event.target.closest('[data-remove-extra]')) {
            event.target.closest('[data-line]').remove();
            updateTotal(board);
        }
    });
    host.addEventListener('input', event => {
        if (event.target.matches('[data-line-quantity]')) updateTotal(boardOf(event.target));
    });
    host.addEventListener('change', event => {
        if (!event.target.matches('[data-offer-package]')) return;
        const board = boardOf(event.target), line = board.querySelector('[data-line="package"]');
        const { title, price } = event.target.selectedOptions[0].dataset;
        line.dataset.price = price;
        line.querySelector('strong').textContent = title;
        updateTotal(board);
    });

    // A feature can also be dragged into the offer.
    host.addEventListener('dragstart', event => {
        const extra = event.target.closest?.('[data-extra-id]');
        if (extra) event.dataTransfer.setData('text/plain', extra.dataset.extraId);
    });
    host.addEventListener('dragover', event => { if (event.target.closest('[data-offer-lines]')) event.preventDefault(); });
    host.addEventListener('drop', event => {
        const list = event.target.closest('[data-offer-lines]');
        if (!list) return;
        event.preventDefault();
        const id = event.dataTransfer.getData('text/plain'), board = boardOf(list);
        if (/^\d+$/.test(id) && board.querySelector(`[data-extra-line="${id}"]`)) add(board, id);
    });
})();
