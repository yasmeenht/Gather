/* The scroll story of the homepage (_Story.cshtml).
 * The scroll position becomes one number, progress, from 0 to 1. Every pose below is calculated from it,
 * so scrolling back plays the same story backwards. Nothing here runs on a timer. */
(function initializeStory() {
    'use strict';

    const story = document.getElementById('story');
    if (!story) return;
    const byId = id => document.getElementById(id);
    const stage = story.querySelector('.stick');
    const [sun, hero, phone, bar, talk, list, state, tabs, skip] =
        ['taleSun', 'taleHero', 'talePhone', 'taleBar', 'talk', 'talkList', 'talkState', 'taleTabs', 'taleSkip'].map(byId);
    const calm = matchMedia('(prefers-reduced-motion: reduce)');
    const SCREEN = 390; // the width of the real screens, in their own pixels

    const clamp = (value, low = 0, high = 1) => Math.min(high, Math.max(low, value));
    const part = (progress, from, to) => clamp((progress - from) / (to - from));
    const smooth = value => value * value * (3 - 2 * value);
    const mix = (from, to, amount) => from + (to - from) * amount;

    // ---------- the group chat ----------
    const people = {
        omar: ['Omar', '#FFB3A1', '#B9381F'], dana: ['Dana', '#A9D3FF', '#1B5FA8'], yousef: ['Yousef', '#FFE17A', '#7A5B00'],
        rania: ['Rania', '#C9C2FF', '#5A48C8'], tareq: ['Tareq', '#8CE7C0', '#1D7452']
    };
    const tick = '<svg viewBox="0 0 26 16"><path d="M2 9l4.5 4.5L16 3M11 12.5l1.5 1L22 3"/></svg>';
    const poll = '<span class="poll"><strong>Where on Friday?</strong>' +
        [['The grill place', 2], ['Sushi', 2], ['Somewhere quiet', 2]].map(row => '<span>' + row[0] + '<b>' + row[1] + '</b></span><i style="--v:33%"></i>').join('') + '</span>';
    // who, text, time, the progress at which it arrives, and what hangs on it
    const messages = [
        { who: 'omar', text: 'Dinner this week? 👀', at: -1, time: '6:42' },
        { who: 'dana', text: 'yes!! finally', at: -1, time: '6:42', react: '❤️ 3' },
        { who: 'dana', text: 'I can only do Friday, after 6', at: -1, time: '6:43' },
        { who: 'tareq', text: 'Thursday’s better for me', at: .075, time: '6:45' },
        { who: 'me', text: 'Friday then? 🙏', at: .1, time: '6:47' },
        { who: 'omar', text: 'The grill place again? 🔥', at: .125, time: '6:48' },
        { who: 'rania', text: 'It’s so loud. Somewhere quiet, outside?', at: .155, time: '6:51', quote: ['Omar', 'The grill place again? 🔥'], react: '👍 1' },
        { who: 'yousef', text: 'nothing over 20 JD please', at: .185, time: '6:52' },
        { who: 'yousef', text: 'it’s the end of the month 😅', at: .2, time: '6:52', react: '😂 4' },
        { who: 'tareq', text: poll, at: .225, time: '7:10' },
        { who: 'dana', text: 'a three-way tie. great.', at: .26, time: '7:31', react: '😭 5' },
        { who: 'me', text: 'So… are we going or not?', at: .285, time: '9:04' },
        { who: 'omar', text: 'you pick', at: .305, time: '9:20' },
        { who: 'rania', text: 'no, you pick', at: .32, time: '9:21' },
        { who: 'tareq', text: 'maybe next week?', at: .338, time: '10:15' }
    ];
    list.innerHTML = '<div class="day">Today</div>' + messages.map((message, index) => {
        const mine = message.who === 'me';
        const first = messages[index - 1]?.who !== message.who;
        const last = messages[index + 1]?.who !== message.who;
        const [name, colour, ink] = people[message.who] || [];
        const quote = message.quote ? '<span class="quote"><b>' + message.quote[0] + '</b>' + message.quote[1] + '</span>' : '';
        return '<div class="msg' + (mine ? ' me' : '') + (first ? ' first' : '') + (last ? ' tail' : '') + (message.react ? ' reacted' : '') + '">' +
            (mine ? '' : '<span class="face' + (last ? '' : ' none') + '" style="background:' + colour + '">' + name[0] + '</span>') +
            '<div class="bub">' + (first && !mine ? '<span class="who" style="color:' + ink + '">' + name + '</span>' : '') + quote + message.text +
            '<time>' + message.time + (mine ? tick : '') + '</time>' + (message.react ? '<span class="react">' + message.react + '</span>' : '') + '</div></div>';
    }).join('');
    const rows = [...list.querySelectorAll('.msg')];
    const members = state.textContent;

    // ---------- the real screens ----------
    // in: when it arrives, from the right as the next page does in the app. fade: only the votes change on the same page.
    // moves: [progress, how far the page is scrolled].
    const shots = {
        dates: { in: [.375, .4] }, budget: { in: [.44, .462] }, answers: { in: [.49, .512] },
        top3: { in: [.555, .578], light: true, moves: [[.585, 45], [.605, 385], [.645, 385], [.665, 1138], [.678, 1138], [.698, 1812]] },
        open: { in: [.71, .732], moves: [[.735, 45], [.75, 268]] }, half: { in: [.758, .767], fade: true, moves: [[0, 268]] },
        done: { in: [.783, .793], fade: true, moves: [[0, 268]] }, final: { in: [.838, .862], light: true, moves: [[.866, 40], [.92, 318]] }
    };
    const shotList = Object.entries(shots).map(([name, shot]) => {
        const element = story.querySelector('[data-shot="' + name + '"]');
        return { ...shot, name, element, image: element.querySelector('img') };
    });

    // ---------- the sentences ----------
    const words = [...story.querySelectorAll('[data-from]')].map(element => ({
        element, from: Number(element.dataset.from), to: Number(element.dataset.to || 2),
        centred: element.classList.contains('scene'), inside: !element.classList.contains('scene')
    }));

    let size, offsets, bodyHeight, celebrated = false, current = 0, target = 0, frame = 0;

    function measure() {
        const width = stage.clientWidth, height = stage.clientHeight;
        const tall = width < 900 || width < height * .95;
        story.classList.toggle('tall', tall);
        // On a phone or tablet the sentences stand above the phone: it starts below the longest one.
        const titles = tall ? [...story.querySelectorAll('h2.scene, .askTitles h2')].map(title => title.offsetHeight) : [];
        const above = tall ? story.querySelector('h2.scene').offsetTop + Math.max(...titles) + 20 : 0;
        const phoneHeight = tall ? Math.min(height - above - 54, width * .78 * 2.08) : Math.min(height * .83, 800);
        const phoneWidth = phoneHeight / 2.08;
        phone.style.setProperty('--pw', phoneWidth.toFixed(1) + 'px');
        phone.style.setProperty('--ph', phoneHeight.toFixed(1) + 'px');
        const sunSize = tall ? Math.min(width * 1.25, phoneHeight * .97) : Math.min(width * .46, height * .98);
        story.style.setProperty('--sun', sunSize.toFixed(0) + 'px');
        size = { width, height, tall, phoneWidth, phoneHeight, sun: sunSize, screen: phoneWidth * .948 / SCREEN, above };
        if (tall) {
            const cta = hero.querySelector('.ctas');
            size.heroEnd = cta.offsetTop + cta.offsetHeight;
            const last = story.querySelector('.last');
            size.lower = Math.max(0, last.offsetTop + last.offsetHeight + 18 - above);
        }
        // Where the list has to stand after each message: the newest one is always just above the text field.
        bodyHeight = list.parentElement.clientHeight;
        offsets = rows.map(row => row.offsetTop + row.offsetHeight + 10);
    }

    function drawTalk(progress) {
        let end = 0;
        rows.forEach((row, index) => {
            const shown = messages[index].at < 0 ? 1 : smooth(part(progress, messages[index].at, messages[index].at + .012));
            row.style.opacity = shown;
            row.style.transform = shown < 1 ? 'translateY(' + ((1 - shown) * 14).toFixed(1) + 'px) scale(' + (.94 + .06 * shown).toFixed(3) + ')' : '';
            end = index ? mix(end, offsets[index], shown) : offsets[0];
        });
        list.style.transform = 'translateY(' + Math.min(0, bodyHeight - end).toFixed(1) + 'px)';
        const next = messages.find(message => message.who !== 'me' && progress < message.at && progress > message.at - .014);
        const text = next ? people[next.who][0] + ' is typing…' : members;
        if (state.textContent !== text) state.textContent = text;
    }

    function drawShots(progress) {
        let top = null;
        shotList.forEach((shot, index) => {
            const shown = smooth(part(progress, shot.in[0], shot.in[1]));
            const following = shotList[index + 1];
            const covered = following && progress >= following.in[1];
            const visible = shown > 0 && !covered;
            shot.element.style.visibility = visible ? 'visible' : 'hidden';
            if (!visible) return;
            if (shown > .5) top = shot;
            shot.element.style.opacity = shot.fade ? shown : 1;
            shot.element.style.transform = shot.fade ? '' : 'translateX(' + ((1 - shown) * 100).toFixed(2) + '%)';
            if (!shot.moves) return;
            let scrolled = shot.moves[0][1];
            for (let step = 1; step < shot.moves.length; step++) {
                scrolled = mix(scrolled, shot.moves[step][1], smooth(part(progress, shot.moves[step - 1][0], shot.moves[step][0])));
            }
            shot.image.style.transform = 'translateY(' + (-scrolled * size.screen).toFixed(1) + 'px)';
        });
        talk.style.visibility = top && progress > .4 ? 'hidden' : 'visible';
        tabs.style.visibility = progress >= shots.dates.in[1] ? 'visible' : 'hidden';
        bar.style.color = top?.light ? '#fff' : 'var(--ink)';
    }

    function drawPhone(progress) {
        const straight = smooth(part(progress, .02, .085));
        const { width, height, tall } = size;
        let x, y, scale = 1, turn;
        if (tall) {
            x = width / 2;
            const rest = size.above + size.phoneHeight / 2;
            y = mix(Math.max(size.heroEnd + 34 + size.phoneHeight / 2, rest), rest, straight);
            turn = 0;
            // The last scene has a button above the phone.
            y += size.lower * smooth(part(progress, .84, .87));
        } else {
            const across = smooth(part(progress, .352, .4)), back = smooth(part(progress, .832, .872));
            x = width * mix(mix(.73, .27, across), .73, back);
            y = height * .53;
            turn = mix(5, 0, straight) - Math.sin(Math.PI * across) * 3 + Math.sin(Math.PI * back) * 3;
            scale = mix(.97, 1, straight);
        }
        if (calm.matches) turn = 0;
        phone.style.transform = 'translate(' + (x - size.phoneWidth / 2).toFixed(1) + 'px,' + (y - size.phoneHeight / 2).toFixed(1) + 'px) rotate(' + turn.toFixed(2) + 'deg) scale(' + scale.toFixed(3) + ')';
        const glow = 1 + .06 * smooth(part(progress, .835, .88));
        sun.style.transform = 'translate(' + (x - size.sun / 2).toFixed(1) + 'px,' + (y - size.sun / 2).toFixed(1) + 'px) scale(' + glow.toFixed(3) + ')';
    }

    function drawWords(progress) {
        const leaving = smooth(part(progress, .025, .065));
        hero.style.opacity = 1 - leaving;
        hero.style.visibility = leaving < 1 ? 'visible' : 'hidden';
        hero.style.transform = 'translateY(' + (-leaving * 40).toFixed(1) + 'px)';
        for (const word of words) {
            const arrive = smooth(part(progress, word.from, word.from + .022));
            const leave = word.to > 1 ? 0 : smooth(part(progress, word.to - .018, word.to));
            const shown = arrive * (1 - leave);
            const move = (1 - arrive) * 26 - leave * 26;
            word.element.style.opacity = shown.toFixed(3);
            word.element.style.visibility = shown > 0 ? 'visible' : 'hidden';
            word.element.style.transform = 'translateY(' + (word.centred && !size.tall ? 'calc(-50% + ' + move.toFixed(1) + 'px)' : move.toFixed(1) + 'px') + ')';
        }
        skip.classList.toggle('on', progress > .07 && progress < .84);
    }

    function draw(progress) {
        drawTalk(progress);
        drawShots(progress);
        drawPhone(progress);
        drawWords(progress);
        if (progress >= .868 && !celebrated) {
            celebrated = true;
            if (!calm.matches) window.GatherPublic?.showConfetti(36);
        } else if (progress < .83) celebrated = false;
    }

    function position() {
        const box = story.getBoundingClientRect(), span = box.height - stage.clientHeight;
        return span > 0 ? clamp(-box.top / span) : 0;
    }

    function follow() {
        const rest = target - current;
        const arrived = calm.matches || Math.abs(rest) < .00012;
        current = arrived ? target : current + rest * .13;
        draw(current);
        frame = arrived ? 0 : requestAnimationFrame(follow);
    }

    function refresh() {
        measure();
        current = target = position();
        // Opening the page in the middle of the story is not a reason to celebrate.
        if (current >= .868) celebrated = true;
        draw(current);
    }

    addEventListener('scroll', () => {
        target = position();
        if (!frame) frame = requestAnimationFrame(follow);
    }, { passive: true });
    addEventListener('resize', refresh);
    refresh();
    document.fonts?.ready.then(refresh);
})();
