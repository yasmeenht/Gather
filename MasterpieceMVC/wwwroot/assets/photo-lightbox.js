/* The large photo view of the Gallery and Profile pages.
   Razor draws it in templates: #lightbox is the frame, and template[data-large-photo] is one photo with its form and buttons.
   This file opens it, moves between the photos and takes over the new state after a saved change. */
(() => {
    'use strict';
    const find = (selector, root = document) => root.querySelector(selector);
    const findAll = (selector, root = document) => [...root.querySelectorAll(selector)];
    let large = null; // { ids, index }
    let release;

    function open(ids, id) {
        const opener = large ? null : document.activeElement;
        close();
        const box = find('#lightbox').content.cloneNode(true);
        large = { ids, index: Math.max(0, ids.indexOf(id)) };
        for (const button of findAll('[data-act="lbgo"]', box)) {
            const index = ids.indexOf(button.dataset.photo);
            if (index < 0) button.remove(); else button.setAttribute('aria-label', 'Photo ' + (index + 1));
        }
        document.body.append(box);
        document.body.style.overflow = 'hidden';
        const view = find('#lb');
        let startX = 0;
        view.addEventListener('touchstart', event => { startX = event.touches[0].clientX; }, { passive: true });
        view.addEventListener('touchend', event => {
            const moved = event.changedTouches[0].clientX - startX;
            if (Math.abs(moved) > 60) step(moved < 0 ? 1 : -1);
        });
        draw(0);
        find('.lbx', view).focus();
        release = gatherDialog.hold(view, opener ?? find('#app'));
    }

    function photo() {
        return find(`template[data-large-photo="${large.ids[large.index]}"]`)?.content.cloneNode(true);
    }

    function draw(direction) {
        const view = find('#lb'), content = photo();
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

    function step(by) {
        large.index = (large.index + by + large.ids.length) % large.ids.length;
        draw(by);
    }

    function close() {
        if (!large) return;
        find('#lb')?.remove();
        document.body.style.overflow = '';
        large = null;
        release?.();
        release = null;
    }

    // A change was saved and the page is fresh: take the heart, the count and the caption from it.
    function refresh() {
        if (!large) return;
        const fresh = photo();
        if (!fresh) { showNext(); return; }
        const old = find('#lb .lbheart'), heart = find('.lbheart', fresh);
        const liked = heart.classList.contains('on') && !old.classList.contains('on');
        old.closest('form').replaceWith(heart.closest('form'));
        const count = find('#lb [data-like-count]'), caption = find('#lb .lbcap');
        if (count) count.textContent = find('[data-like-count]', fresh).textContent;
        if (caption !== document.activeElement) caption.value = find('.lbcap', fresh).value;
        if (liked) hearts(find('#lb .lbheart').getBoundingClientRect());
    }

    // The open photo was deleted.
    function showNext() {
        const ids = large.ids.filter((id, index) => index !== large.index);
        const next = ids[Math.min(large.index, ids.length - 1)];
        if (next) open(ids, next); else close();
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

    document.addEventListener('click', event => {
        if (!large) return;
        const button = event.target.closest('[data-act]');
        if (event.target.id === 'lb' || event.target.classList.contains('lbst') || button?.dataset.act === 'lbclose') close();
        else if (button?.dataset.act === 'lbnav') step(Number(button.dataset.step));
        else if (button?.dataset.act === 'lbgo') {
            const index = large.ids.indexOf(button.dataset.photo), direction = index > large.index ? 1 : -1;
            if (index === large.index) return;
            large.index = index;
            draw(direction);
        }
    });
    document.addEventListener('keydown', event => {
        if (!large) return;
        if (event.key === 'Escape') close();
        else if (!/INPUT|TEXTAREA/.test(document.activeElement.tagName)) {
            if (event.key === 'ArrowRight') step(1);
            if (event.key === 'ArrowLeft') step(-1);
        }
    });

    window.gatherLightbox = { open, close, refresh };
})();
