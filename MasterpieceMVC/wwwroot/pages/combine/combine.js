/* The combine animation. The page and its numbers come from Views/Preferences/Combine.cshtml;
   this file only moves the cards, lights up the lines one after the other and shows the button at the end. */
(() => {
    'use strict';
    const all = selector => [...document.querySelectorAll(selector)];
    const one = selector => document.querySelector(selector);
    let timers = [];

    function showButton() {
        const button = one('#cgo');
        button.style.opacity = 1;
        button.style.pointerEvents = 'auto';
        button.style.translate = '0 0';
    }

    function play() {
        timers.forEach(clearTimeout);
        timers = [];
        const page = one('.comb');
        if (!page) return;
        const { people, time, options, ready } = page.dataset;

        if (matchMedia('(prefers-reduced-motion: reduce)').matches) {
            showButton();
            one('#chead').textContent = ready;
            return;
        }

        const steps = [
            { value: people, label: 'Combining ' + people + ' people', heading: 'Gather is combining your group…' },
            { value: time, label: 'A time everyone shares', heading: 'Finding a time everyone shares…', drop: [8, 9, 10, 11] },
            { value: '✓', label: 'Everyone’s price limit', heading: 'Keeping to everyone’s price limit…' },
            { value: '✓', label: 'Everyone’s choices', heading: 'Adding what people wished for…', drop: [5, 6, 7] },
            { value: '✓', label: 'Real places checked', heading: 'Checking real places against it…', drop: [3, 4] },
            { value: options, label: 'Best matches', heading: ready }
        ];
        const places = all('[data-pp]');
        const later = (delay, action) => timers.push(setTimeout(action, delay));

        later(1000, () => all('[data-pc]').forEach(card => card.classList.add('go')));
        steps.forEach((step, index) => later(1700 + index * 1300, () => {
            all('.fr').forEach((line, position) => {
                line.classList.toggle('on', position <= index);
                line.classList.toggle('cur', position === index);
            });
            const number = one('#cnum');
            number.textContent = step.value;
            number.style.fontSize = step.value.length > 3 ? 'clamp(3rem,8vw,6rem)' : '';
            one('#clab').textContent = step.label.toUpperCase();
            one('#chead').textContent = step.heading;
            (step.drop || []).forEach(place => places[place].classList.add('out'));
            if (index < steps.length - 1) return;

            // The last step: three places stay, and the button appears.
            places.forEach((place, position) => {
                place.classList.toggle('out', position > 2);
                place.classList.toggle('win', position <= 2);
            });
            one('#orb').classList.add('done');
            window.GatherMotion.confetti(60);
            showButton();
        }));
    }

    play();
    document.addEventListener('gather:updated', play);
})();
