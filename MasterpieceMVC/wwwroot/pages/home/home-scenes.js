/* Painted backdrops for the home story. Each scene is 1600 x 1000 and is drawn once. */
(() => {
    'use strict';
    // A small repeatable random number, so the city looks the same on every visit.
    const random = seed => () => (seed = (seed * 9301 + 49297) % 233280) / 233280;
    const range = n => Array.from({ length: n }, (_, i) => i);
    const glow = (x, y, r, id, o = 1) => `<circle cx="${x}" cy="${y}" r="${r}" fill="url(#${id})" opacity="${o}"/>`;

    // Amman's limestone houses, stacked up a hill.
    function hill(y, height, colors, seed, lights, width = 1600) {
        const next = random(seed); let out = '';
        for (let row = 0; row < 4; row++) {
            let x = -40; const base = y + row * height * .27;
            while (x < width + 40) {
                const w = 46 + next() * 66, h = height * (.28 + next() * .3), top = base - h - Math.sin(x / width * Math.PI) * height * .3;
                out += `<path d="M${x.toFixed(0)} ${top.toFixed(0)}h${w.toFixed(0)}V${(base + height).toFixed(0)}h${(-w).toFixed(0)}Z" fill="${colors[row % colors.length]}"/>`;
                if (next() > .55) out += `<path d="M${(x + w * .2).toFixed(0)} ${(top - 10).toFixed(0)}h${(w * .26).toFixed(0)}v10h${(-w * .26).toFixed(0)}Z" fill="${colors[row % colors.length]}"/>`;
                for (let wy = top + 12; wy < base - 8; wy += 24) for (let wx = x + 9; wx < x + w - 12; wx += 18)
                    if (next() < lights) out += `<rect x="${wx.toFixed(0)}" y="${wy.toFixed(0)}" width="7" height="10" rx="1.5" fill="#FFDf9A" opacity="${(.45 + next() * .5).toFixed(2)}"/>`;
                x += w + 3;
            }
        }
        return out;
    }
    const columns = (x, y, s, fill) => `<g transform="translate(${x} ${y}) scale(${s})" fill="${fill}"><path d="M0 0h16v110H0ZM34 -12h16v122H34ZM68 -12h16v122H68ZM-8 -10h32V0H-8ZM26 -24h66v12H26ZM22 -36h74v12H22Z"/><path d="M-30 110h160v10H-30Z"/></g>`;
    const stars = (n, seed, h) => { const next = random(seed); return range(n).map(() => `<circle cx="${(next() * 1600).toFixed(0)}" cy="${(next() * h).toFixed(0)}" r="${(.8 + next() * 1.6).toFixed(1)}" fill="#fff" opacity="${(.3 + next() * .6).toFixed(2)}"/>`).join(''); };
    function stringLights(d, points, color = '#FFE3A0') {
        return `<path d="${d}" fill="none" stroke="#1B1430" stroke-width="3.5" opacity=".75"/>` + points.map(([x, y], i) => `<g><circle cx="${x}" cy="${y + 12}" r="46" fill="url(#bulb)"/><path d="M${x - 4} ${y}h8v8h-8Z" fill="#2A2140"/><ellipse class="cine-bulb" style="--k:${i % 5}" cx="${x}" cy="${y + 17}" rx="9" ry="11" fill="${color}"/></g>`).join('');
    }
    const leaf = (x, y, len, w, rot, fill, vein) => `<g transform="translate(${x} ${y}) rotate(${rot})"><path d="M0 0C${w} ${-len * .3} ${w} ${-len * .75} 0 ${-len}C${-w} ${-len * .75} ${-w} ${-len * .3} 0 0Z" fill="${fill}"/><path d="M0 -6V${-len * .9}" stroke="${vein}" stroke-width="2.5" opacity=".6"/></g>`;
    const plant = (x, y, s, seed = 3) => { const next = random(seed); return `<g transform="translate(${x} ${y}) scale(${s})">${range(13).map(i => leaf(0, 0, 130 + next() * 130, 24 + next() * 16, -78 + i * 13 + next() * 6, ['#1F7A5C', '#2E9A74', '#48B88D', '#176148'][i % 4], '#BFF0DA')).join('')}<path d="M-62 -14H62L46 96H-46Z" fill="url(#pot)"/><path d="M-68 -24H68V2H-68Z" fill="#C9764F"/></g>`; };
    const frame = (x, y, w, h, rot, art, mat = '#FBF4E6') => `<g transform="translate(${x} ${y}) rotate(${rot})"><path d="M8 14h${w}v${h}H8Z" fill="#000" opacity=".22"/><path d="M0 0h${w}v${h}H0Z" fill="#4A3226"/><path d="M9 9h${w - 18}v${h - 18}H9Z" fill="${mat}"/><svg x="22" y="22" width="${w - 44}" height="${h - 44}" viewBox="0 0 100 120" preserveAspectRatio="xMidYMid slice">${art}</svg></g>`;
    const ART = {
        desert: '<path d="M0 0h100v120H0Z" fill="#F7B66B"/><circle cx="68" cy="36" r="17" fill="#FFF0C4"/><path d="M0 74C22 44 34 78 52 56S84 50 100 70V120H0Z" fill="#D9663F"/><path d="M0 94C30 74 60 100 100 84V120H0Z" fill="#98402C"/>',
        petra: '<path d="M0 0h100v120H0Z" fill="#8F4A3C"/><path d="M22 120V34L50 14 78 34V120Z" fill="#E9A07C"/><path d="M30 120V50h8v70ZM46 120V62h8v58ZM62 120V50h8v70ZM24 40h52v6H24Z" fill="#B4644C"/>',
        sea: '<path d="M0 0h100v120H0Z" fill="#CFE9FF"/><circle cx="30" cy="34" r="14" fill="#FFE17A"/><path d="M0 62h100v58H0Z" fill="#3A7BE0"/><path d="M0 76q12 -8 25 0t25 0 25 0 25 0M0 94q12 -8 25 0t25 0 25 0 25 0" stroke="#BFE0FF" stroke-width="3" fill="none"/>'
    };
    const sharedDefs = `<radialGradient id="bulb"><stop offset="0" stop-color="#FFE6A8" stop-opacity=".75"/><stop offset="1" stop-color="#FFE6A8" stop-opacity="0"/></radialGradient>
        <radialGradient id="warm"><stop offset="0" stop-color="#FFD796" stop-opacity=".85"/><stop offset=".5" stop-color="#FFB869" stop-opacity=".28"/><stop offset="1" stop-color="#FFB869" stop-opacity="0"/></radialGradient>
        <radialGradient id="vig" cx=".5" cy=".45" r=".75"><stop offset=".55" stop-color="#060818" stop-opacity="0"/><stop offset="1" stop-color="#060818" stop-opacity=".62"/></radialGradient>
        <linearGradient id="pot" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#E39468"/><stop offset="1" stop-color="#9C4F33"/></linearGradient>
        <linearGradient id="wood" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#8E5B38"/><stop offset="1" stop-color="#4E2D1B"/></linearGradient>`;

    /* ---------- Layla: a dusk bedroom over the city ---------- */
    const layla = `<defs><linearGradient id="la" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#4A3FB4"/><stop offset=".6" stop-color="#2C2578"/><stop offset="1" stop-color="#191446"/></linearGradient>
        <linearGradient id="lsky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3A2C8E"/><stop offset=".42" stop-color="#B2528F"/><stop offset=".72" stop-color="#FF8F6B"/><stop offset="1" stop-color="#FFD08A"/></linearGradient>
        <linearGradient id="lfl" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#3B2757"/><stop offset="1" stop-color="#170F2C"/></linearGradient>
        <linearGradient id="lcur" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#F0B7A6"/><stop offset=".3" stop-color="#C77F79"/><stop offset=".55" stop-color="#EDB0A0"/><stop offset=".8" stop-color="#A9646A"/><stop offset="1" stop-color="#D4958D"/></linearGradient>
        <clipPath id="lw"><path d="M120 110H640V640H120Z"/></clipPath></defs>
        <path d="M0 0H1600V1000H0Z" fill="url(#la)"/><path d="M0 800H1600V1000H0Z" fill="url(#lfl)"/><path d="M0 792H1600V804H0Z" fill="#110B2A" opacity=".5"/>
        <g opacity=".07" fill="#fff">${range(44).map(i => `<path d="M${680 + (i % 11) * 88} ${90 + Math.floor(i / 11) * 170}l14 24 -14 24 -14 -24Z"/>`).join('')}</g>
        <g clip-path="url(#lw)"><path d="M120 110H640V640H120Z" fill="url(#lsky)"/><circle cx="470" cy="470" r="64" fill="#FFF0C8"/>${glow(470, 470, 230, 'warm')}
            <g opacity=".5">${hill(500, 120, ['#8C4C8C', '#7A4185'], 11, 0)}</g>${columns(250, 372, .8, '#5A3478')}<g transform="translate(0 60)">${hill(520, 150, ['#4B2E74', '#3E2767', '#34205A', '#2A194C'], 5, .18)}</g></g>
        <path d="M110 100H650V650H110ZM130 120V630H630V120Z" fill="#F4E9DA" fill-rule="evenodd"/><path d="M374 110h12v530h-12ZM120 360H640v12H120Z" fill="#F4E9DA"/><path d="M86 648H674V674H86Z" fill="#FFF6E8"/><path d="M86 672H674V682H86Z" fill="#0E0A26" opacity=".35"/>
        <path d="M120 110L640 640H420L120 330Z" fill="#fff" opacity=".06"/>
        <path d="M20 70H190C150 260 210 420 160 620C140 720 176 800 150 890H20ZM570 70H730V890H640C610 780 660 700 640 600C600 420 650 260 570 70Z" fill="url(#lcur)"/><path d="M10 58H750V74H10Z" fill="#3B2450"/><circle cx="10" cy="66" r="13" fill="#F6C453"/><circle cx="750" cy="66" r="13" fill="#F6C453"/>
        ${frame(900, 170, 170, 210, -3, ART.desert)}${frame(1110, 130, 150, 180, 2, ART.petra)}${frame(1096, 340, 190, 150, -1, ART.sea)}
        ${glow(1400, 520, 330, 'warm', .9)}<path d="M1290 640H1520V880H1290Z" fill="#5A3B78"/><path d="M1290 640H1520V660H1290Z" fill="#7A55A0"/><path d="M1306 690H1504V770H1306Z" fill="#6A4890"/><circle cx="1405" cy="730" r="7" fill="#F6C453"/>
        <path d="M1392 520H1418V640H1392Z" fill="#E7B15A"/><path d="M1330 520L1362 400H1448L1480 520Z" fill="#FFE9BE"/><path d="M1330 520L1362 400H1392L1380 520Z" fill="#fff" opacity=".4"/>
        <path d="M1440 612h44v28h-44Z" fill="#FF8A6B"/><path d="M1436 600h52v12h-52Z" fill="#FFE17A"/>${plant(836, 800, .82, 7)}
        ${stringLights('M0 60C300 160 520 40 800 92S1300 150 1600 40', [[90, 88], [230, 108], [380, 100], [540, 76], [700, 78], [860, 106], [1020, 126], [1190, 130], [1360, 112], [1510, 76]])}
        <path d="M0 0H1600V1000H0Z" fill="url(#vig)"/>`;
    const laylaFront = `<defs><linearGradient id="lq" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#B7A8FF"/><stop offset="1" stop-color="#5E4FC4"/></linearGradient><linearGradient id="lq2" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#FFB49C"/><stop offset="1" stop-color="#D9553A"/></linearGradient></defs>
        <path d="M-40 1000V930C180 840 420 884 620 916S1180 900 1360 878 1580 900 1640 926V1000Z" fill="url(#lq)"/><path d="M-40 944C180 864 420 900 620 932S1180 918 1360 896" fill="none" stroke="#E4DDFF" stroke-width="4" opacity=".5"/>
        <g transform="rotate(-9 330 900)"><rect x="180" y="830" width="300" height="150" rx="60" fill="url(#lq2)"/><path d="M210 850C290 876 380 876 450 848" stroke="#FFE0D4" stroke-width="4" fill="none" opacity=".6"/></g>
        <g transform="rotate(7 1290 900)"><rect x="1150" y="826" width="290" height="150" rx="58" fill="#8CE7C0"/><path d="M1180 850C1260 874 1350 874 1416 846" stroke="#fff" stroke-width="4" fill="none" opacity=".6"/></g>`;

    /* ---------- Zaid: a warm reading corner ---------- */
    const shelf = (() => { const next = random(21), colors = ['#3347FF', '#E9573A', '#4FB890', '#F3C654', '#A79BF2', '#F3E6CF', '#1E2C8C', '#7B3B2A']; let out = '';
        for (const y of [300, 480, 660]) { let x = 1010; while (x < 1500) { const w = 18 + next() * 24, h = 92 + next() * 52, c = colors[Math.floor(next() * colors.length)];
            if (next() > .86) { out += plant(x + 40, y - 34, .3, Math.floor(next() * 50)); x += 88; continue; }
            out += `<path d="M${x.toFixed(0)} ${(y - h).toFixed(0)}h${w.toFixed(0)}V${y}h${(-w).toFixed(0)}Z" fill="${c}"/><path d="M${(x + 3).toFixed(0)} ${(y - h + 14).toFixed(0)}h${(w - 6).toFixed(0)}v4h${(6 - w).toFixed(0)}Z" fill="#fff" opacity=".35"/><path d="M${(x + w - 4).toFixed(0)} ${(y - h).toFixed(0)}h4V${y}h-4Z" fill="#000" opacity=".2"/>`; x += w + 2; }
            out += `<path d="M996 ${y}H1524V${y + 16}H996Z" fill="#6E4529"/><path d="M996 ${y + 14}H1524v7H996Z" fill="#000" opacity=".3"/>`; } return out; })();
    const zaid = `<defs><linearGradient id="za" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#E9A04A"/><stop offset=".5" stop-color="#B9652F"/><stop offset="1" stop-color="#5E2B1C"/></linearGradient><linearGradient id="zf" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#5A3220"/><stop offset="1" stop-color="#22110B"/></linearGradient>
        <linearGradient id="zn" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#101A52"/><stop offset="1" stop-color="#3A4AA8"/></linearGradient><linearGradient id="zv" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#2FB59A"/><stop offset="1" stop-color="#0E5A50"/></linearGradient><clipPath id="zw"><path d="M120 150H520V600H120Z"/></clipPath></defs>
        <path d="M0 0H1600V1000H0Z" fill="url(#za)"/><path d="M0 800H1600V1000H0Z" fill="url(#zf)"/><path d="M0 786H1600V804H0Z" fill="#2B150D" opacity=".6"/>
        <g stroke="#3A1A10" stroke-width="2" opacity=".14">${range(17).map(i => `<path d="M${i * 100} 0V790"/>`).join('')}</g>
        <g clip-path="url(#zw)"><path d="M120 150H520V600H120Z" fill="url(#zn)"/>${stars(0, 1, 1)}${range(26).map(i => `<circle cx="${130 + (i * 137) % 380}" cy="${160 + (i * 71) % 220}" r="${1 + i % 3 * .7}" fill="#fff" opacity=".8"/>`).join('')}<path d="M428 204A38 38 0 1 1 384 254A31 31 0 1 0 428 204Z" fill="#FFF4D0"/><g transform="translate(0 40)">${hill(480, 130, ['#24316F', '#1D2860', '#172150', '#111940'], 15, .22)}</g></g>
        <path d="M106 136H534V614H106ZM128 158V592H512V158Z" fill="#5B341F" fill-rule="evenodd"/><path d="M314 150h12v450h-12Z" fill="#5B341F"/><path d="M84 610H556V638H84Z" fill="#7A4A2D"/>
        <path d="M980 110H1540V800H980Z" fill="#3A2013"/><path d="M996 126H1524V800H996Z" fill="#2A160D"/>${shelf}<path d="M980 100H1540V128H980Z" fill="#7A4A2D"/>
        ${frame(640, 150, 170, 210, 2, ART.petra)}<g><circle cx="880" cy="230" r="58" fill="#FBF4E6"/><circle cx="880" cy="230" r="58" fill="none" stroke="#4A2A18" stroke-width="9"/><path d="M880 230V192M880 230L908 246" stroke="#2A160D" stroke-width="5" stroke-linecap="round"/></g>
        ${glow(650, 560, 420, 'warm', .85)}<path d="M572 470H580V806H572Z" fill="#1E1210"/><path d="M526 800H626V812H526Z" fill="#1E1210"/><path d="M500 480L536 350H616L652 480Z" fill="#FFE9B8"/><path d="M500 480L536 350H566L552 480Z" fill="#fff" opacity=".45"/>${plant(940, 800, .8, 12)}
        <ellipse cx="800" cy="930" rx="760" ry="96" fill="#7B2F24"/><ellipse cx="800" cy="930" rx="690" ry="78" fill="none" stroke="#F3C654" stroke-width="8" opacity=".7"/><path d="M0 0H1600V1000H0Z" fill="url(#vig)"/>`;
    const zaidBack = `<path d="M330 1000C300 800 330 640 470 600C640 560 960 560 1130 600C1270 640 1300 800 1270 1000Z" fill="url(#zv)"/><path d="M470 600C640 560 960 560 1130 600C1000 600 600 600 470 600Z" fill="#7FE3CB" opacity=".4"/><g fill="#0A4038" opacity=".5">${range(9).map(i => `<circle cx="${480 + i * 80}" cy="${700 + (i % 2) * 70}" r="6"/>`).join('')}</g>`;
    const zaidFront = `<path d="M250 1000C230 860 270 790 350 786C430 786 452 860 448 1000ZM1350 1000C1370 860 1330 790 1250 786C1170 786 1148 860 1152 1000Z" fill="url(#zv)"/><path d="M286 840C300 806 350 796 392 812M1314 840C1300 806 1250 796 1208 812" stroke="#8FEBD4" stroke-width="5" fill="none" opacity=".5" stroke-linecap="round"/>`;

    /* ---------- Noor: a small evening kitchen ---------- */
    const noor = `<defs><linearGradient id="na" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#2E9C93"/><stop offset=".55" stop-color="#176A70"/><stop offset="1" stop-color="#0B3744"/></linearGradient><linearGradient id="nsky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#1B2A78"/><stop offset=".7" stop-color="#6A58C0"/><stop offset="1" stop-color="#F08F8F"/></linearGradient>
        <linearGradient id="nc" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#F4E7D2"/><stop offset="1" stop-color="#C9AE8C"/></linearGradient><pattern id="nt" width="76" height="50" patternUnits="userSpaceOnUse"><rect width="76" height="50" fill="#D8F2E6"/><rect x="2" y="2" width="72" height="46" rx="4" fill="#F0FBF5"/><path d="M4 4H72" stroke="#fff" stroke-width="3"/></pattern><clipPath id="nw"><path d="M980 130H1420V470H980Z"/></clipPath></defs>
        <path d="M0 0H1600V1000H0Z" fill="url(#na)"/><path d="M0 500H1600V800H0Z" fill="url(#nt)" opacity=".55"/><path d="M0 492H1600V506H0Z" fill="#F4E7D2" opacity=".7"/><path d="M0 790H1600V1000H0Z" fill="#0C2E36"/>
        <g clip-path="url(#nw)"><path d="M980 130H1420V470H980Z" fill="url(#nsky)"/>${range(22).map(i => `<circle cx="${990 + (i * 151) % 420}" cy="${140 + (i * 53) % 150}" r="${1 + i % 3 * .6}" fill="#fff" opacity=".8"/>`).join('')}<g transform="translate(700 20)">${hill(380, 110, ['#4A3C92', '#3C3080', '#30266C', '#251D58'], 29, .2, 800)}</g></g>
        <path d="M964 114H1436V486H964ZM986 136V464H1414V136Z" fill="#FBF4E6" fill-rule="evenodd"/><path d="M1194 130h12v340h-12Z" fill="#FBF4E6"/><path d="M944 482H1456V506H944Z" fill="#fff"/>${plant(1380, 462, .42, 9)}<path d="M1010 440h60v44h-60Z" fill="#FF8A6B"/><path d="M1016 428h48v14h-48Z" fill="#C9412A"/>
        <path d="M120 250H620V266H120ZM120 430H620V446H120Z" fill="url(#wood)"/><path d="M120 264H620V274H120ZM120 444H620V454H120Z" fill="#000" opacity=".25"/>
        ${[['#E9573A', 150, 90], ['#F3C654', 232, 76], ['#A79BF2', 314, 96], ['#4FB890', 398, 80], ['#F3E6CF', 480, 94]].map(([c, x, h]) => `<rect x="${x}" y="${250 - h}" width="62" height="${h}" rx="10" fill="${c}"/><rect x="${x + 6}" y="${244 - h}" width="50" height="14" rx="5" fill="#5B341F"/><rect x="${x + 12}" y="${250 - h * .62}" width="38" height="${h * .34}" rx="4" fill="#fff" opacity=".75"/><path d="M${x + 8} ${260 - h}V240" stroke="#fff" stroke-width="5" opacity=".35" stroke-linecap="round"/>`).join('')}
        <path d="M150 430C150 384 168 368 206 368S262 384 262 430Z" fill="#E9573A"/><path d="M198 352h16v18h-16Z" fill="#5B341F"/><path d="M290 396H392C392 420 374 430 341 430S290 420 290 396Z" fill="#3347FF"/><ellipse cx="341" cy="396" rx="51" ry="8" fill="#7D8BFF"/>${range(4).map(i => `<ellipse cx="${470 + i * 34}" cy="${422 - (i % 2) * 2}" rx="30" ry="9" fill="#FBF4E6" stroke="#C9AE8C" stroke-width="2"/>`).join('')}
        <path d="M0 640H470V800H0ZM1120 640H1600V800H1120Z" fill="#12525A"/><path d="M0 620H480V646H0ZM1110 620H1600V646H1110Z" fill="url(#nc)"/><path d="M30 670H220V790H30ZM240 670H440V790H240ZM1150 670H1350V790H1150ZM1370 670H1570V790H1370Z" fill="#1B6A72"/>${[206, 254, 1336, 1384].map(x => `<circle cx="${x}" cy="726" r="6" fill="#F6C453"/>`).join('')}
        <path d="M1210 620V556C1210 530 1230 524 1260 524H1330C1360 524 1380 530 1380 556V620Z" fill="#E9573A"/><path d="M1224 540C1250 532 1330 532 1360 540" stroke="#FFC2AE" stroke-width="5" fill="none"/><path d="M1276 506h38v18h-38Z" fill="#7B2F24"/><path class="cine-steam" d="M1270 496c-12 -30 12 -40 0 -70M1300 496c-12 -34 14 -46 0 -80M1326 496c-12 -28 12 -38 0 -64" stroke="#fff" stroke-width="5" fill="none" stroke-linecap="round" opacity=".35"/>
        <path d="M797 0h6v130h-6Z" fill="#0A2730"/><path d="M700 240C710 160 760 128 800 128S890 160 900 240Z" fill="#F7CB52"/><path d="M720 232C732 176 764 150 790 146" stroke="#FFF3C8" stroke-width="7" fill="none" stroke-linecap="round" opacity=".8"/><ellipse cx="800" cy="240" rx="100" ry="13" fill="#FFF6D8"/>${glow(800, 360, 460, 'warm', .8)}<path d="M0 0H1600V1000H0Z" fill="url(#vig)"/>`;
    const noorFront = `<defs><linearGradient id="ntb" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#C58655"/><stop offset="1" stop-color="#6A3E24"/></linearGradient></defs><path d="M-20 900H1620V1000H-20Z" fill="url(#ntb)"/><path d="M-20 894H1620V910H-20Z" fill="#E5B07E"/>
        <g transform="rotate(-5 380 880)"><rect x="300" y="858" width="150" height="62" rx="6" fill="#BFF0DA"/><circle cx="375" cy="889" r="19" fill="#4FB890"/><text x="350" y="897" font-family="Arial" font-weight="800" font-size="20" fill="#0B3744">5 JD</text></g>
        ${[[500, 890], [536, 898], [470, 902]].map(([x, y]) => `<ellipse cx="${x}" cy="${y + 6}" rx="22" ry="8" fill="#9C6A12"/><ellipse cx="${x}" cy="${y}" rx="22" ry="8" fill="#F7CB52"/><ellipse cx="${x}" cy="${y}" rx="14" ry="5" fill="none" stroke="#C98F1C" stroke-width="2"/>`).join('')}
        <path d="M1100 900V836H1162V900C1162 912 1100 912 1100 900Z" fill="#fff" opacity=".35"/><path d="M1105 860H1157V898C1157 906 1105 906 1105 898Z" fill="#B5531C" opacity=".9"/><path class="cine-steam" d="M1120 826c-8 -20 8 -26 0 -44M1142 826c-8 -20 8 -26 0 -44" stroke="#fff" stroke-width="4" fill="none" opacity=".5" stroke-linecap="round"/><ellipse cx="1131" cy="910" rx="52" ry="9" fill="#FBF4E6"/>
        <g transform="rotate(4 1280 880)"><path d="M1230 846h110v76h-110Z" fill="#FFE17A"/><path d="M1246 868h74M1246 886h58M1246 904h66" stroke="#5B4310" stroke-width="4" stroke-linecap="round" opacity=".65"/></g>`;

    /* ---------- Together: a terrace above Amman ---------- */
    const together = `<defs><linearGradient id="tsky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0B1040"/><stop offset=".4" stop-color="#2B2A86"/><stop offset=".66" stop-color="#8A4C9A"/><stop offset=".82" stop-color="#F08A6E"/><stop offset="1" stop-color="#FFC98A"/></linearGradient><linearGradient id="tfl" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#4A2F4E"/><stop offset="1" stop-color="#1A1030"/></linearGradient></defs>
        <path d="M0 0H1600V1000H0Z" fill="url(#tsky)"/>${stars(120, 8, 460)}${glow(1320, 170, 200, 'bulb', .6)}<path d="M1330 116A56 56 0 1 1 1264 190A46 46 0 1 0 1330 116Z" fill="#FFF4D6"/>
        <g opacity=".55">${hill(600, 150, ['#5E4390', '#533A86'], 33, .05)}</g>${columns(330, 412, 1.5, '#3B2A72')}<g transform="translate(0 70)">${hill(610, 190, ['#352565', '#2C1F59', '#241A4D', '#1B1340'], 17, .24)}</g>
        <path d="M0 800H1600V1000H0Z" fill="url(#tfl)"/><g fill="#1A1230">${range(21).map(i => `<path d="M${i * 80 + 4} 690h10v130h-10Z"/>`).join('')}<path d="M0 680H1600V696H0ZM0 800H1600V814H0Z"/></g>
        ${plant(120, 800, 1.15, 4)}${plant(1490, 800, 1.2, 14)}${glow(800, 760, 620, 'warm', .7)}
        ${stringLights('M-20 150C260 300 520 250 800 190S1360 300 1620 120', [[60, 190], [200, 238], [350, 262], [500, 254], [650, 228], [800, 190], [950, 190], [1110, 214], [1270, 226], [1420, 196], [1550, 146]])}
        ${stringLights('M-20 60C320 190 640 110 900 60S1420 150 1620 30', [[120, 112], [300, 136], [480, 130], [660, 102], [840, 72], [1020, 60], [1210, 84], [1400, 96], [1540, 66]], '#FFD3C4')}
        <path d="M0 0H1600V1000H0Z" fill="url(#vig)" opacity=".7"/>`;
    const plate = (x, y, rx, inner) => `<ellipse cx="${x}" cy="${y + 8}" rx="${rx + 6}" ry="${rx * .28 + 4}" fill="#000" opacity=".25"/><ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${rx * .28}" fill="#FFF8EC"/><ellipse cx="${x}" cy="${y - 2}" rx="${rx * .8}" ry="${rx * .2}" fill="#EBDCC4"/>${inner}`;
    const tea = (x, y) => `<path d="M${x - 24} ${y}L${x - 18} ${y - 62}H${x + 18}L${x + 24} ${y}C${x + 20} ${y + 8} ${x - 20} ${y + 8} ${x - 24} ${y}Z" fill="#fff" opacity=".3"/><path d="M${x - 21} ${y - 2}L${x - 17} ${y - 44}H${x + 17}L${x + 21} ${y - 2}C${x + 16} ${y + 4} ${x - 16} ${y + 4} ${x - 21} ${y - 2}Z" fill="#C4601E" opacity=".92"/><path d="M${x - 10} ${y - 46}c4 -10 12 -10 18 -2" stroke="#4FB890" stroke-width="6" fill="none" stroke-linecap="round"/><path class="cine-steam" d="M${x - 6} ${y - 72}c-8 -18 8 -24 0 -42M${x + 10} ${y - 72}c-8 -18 8 -24 0 -42" stroke="#fff" stroke-width="4" fill="none" opacity=".45" stroke-linecap="round"/>`;
    const togetherFront = `<defs><linearGradient id="ttb" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#A8673F"/><stop offset="1" stop-color="#3E2116"/></linearGradient></defs>
        <path d="M110 838C420 806 1180 806 1490 838L1620 1010H-20Z" fill="url(#ttb)"/><path d="M110 838C420 806 1180 806 1490 838" stroke="#F0B27C" stroke-width="7" fill="none"/><g stroke="#2E170E" stroke-width="3" opacity=".3" fill="none"><path d="M70 890C460 856 1140 856 1530 890M30 946C460 908 1140 908 1570 946"/></g>
        ${plate(470, 890, 108, range(7).map(i => `<circle cx="${410 + i * 20}" cy="${880 - (i % 3) * 9}" r="15" fill="${['#B8742E', '#9C5E22', '#C9853B'][i % 3]}"/>`).join('') + '<path d="M420 866c10 -14 24 -10 28 0M486 862c10 -14 24 -10 28 0" stroke="#4FB890" stroke-width="6" fill="none" stroke-linecap="round"/>')}
        ${plate(800, 904, 128, '<ellipse cx="800" cy="898" rx="92" ry="20" fill="#E9D3A4"/><path d="M724 898C760 884 800 912 876 894" stroke="#C9A45E" stroke-width="5" fill="none"/><ellipse cx="800" cy="898" rx="30" ry="8" fill="#D9923A"/><circle cx="780" cy="894" r="5" fill="#C9412A"/><circle cx="820" cy="900" r="5" fill="#C9412A"/><circle cx="800" cy="890" r="5" fill="#4FB890"/>')}
        ${plate(1140, 890, 108, '<path d="M1060 886C1080 850 1130 850 1150 886ZM1120 888C1140 852 1200 852 1220 888Z" fill="#E7BE7A"/><path d="M1074 884C1092 862 1122 862 1138 884M1134 886C1152 864 1190 864 1206 886" fill="none" stroke="#B9843E" stroke-width="4"/>')}
        ${tea(620, 880)}${tea(972, 876)}${tea(300, 892)}${tea(1316, 890)}
        <g><path d="M1010 944h70v-46h-70Z" fill="#fff" opacity=".2"/><path d="M1020 942h50v-34h-50Z" fill="#F7CB52" opacity=".85"/><path d="M1045 914c-8 -14 4 -20 2 -32c12 10 14 24 4 34Z" fill="#FFF3C8"/>${glow(1045, 898, 120, 'bulb', .8)}</g>`;

    window.GatherScenes = { defs: sharedDefs, layla: { back: layla, front: laylaFront }, zaid: { back: zaid, seat: zaidBack, front: zaidFront }, noor: { back: noor, front: noorFront }, together: { back: together, front: togetherFront } };
})();
