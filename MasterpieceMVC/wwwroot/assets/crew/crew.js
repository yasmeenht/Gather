/* The Gather crew: Layla, Zaid and Noor. One set of drawings for the home story and the account pages.
   GatherCrew.svg(who, options) returns the drawing. GatherCrew.rig(root) makes it move. */
(() => {
    'use strict';
    let count = 0;

    const LOOK = {
        layla: { skin: ['#FBD7B9', '#EDB48E', '#CF8A66'], blush: '#E9705F', lip: ['#C4505A', '#DB6A70'], brow: '#3B221C', iris: ['#8A5A36', '#3F2415'],
            hair: ['#6B3F2E', '#3E221B', '#22110F'], shine: '#A66B4A', cloth: ['#FF8A6B', '#FF6A4D', '#C9412A'], inner: ['#FFF6EA', '#E9D9C4'] },
        zaid: { male: true, skin: ['#E9B88C', '#CB9064', '#9C6540'], blush: '#B9603F', lip: ['#9A5547', '#B06A58'], brow: '#17100F', iris: ['#6B4426', '#2B180E'],
            hair: ['#3A2B28', '#1E1514', '#0F0A0A'], shine: '#5B4743', cloth: ['#4E63FF', '#2F42E0', '#16207F'], inner: ['#FFFFFF', '#D9DFF2'] },
        noor: { skin: ['#FCDDC2', '#F0BE9A', '#D2946F'], blush: '#E57A67', lip: ['#B84C58', '#D4686E'], brow: '#3A2723', iris: ['#7B5B34', '#33210F'],
            hair: ['#E4DDFF', '#BFB2FA', '#8576DD'], shine: '#F7F4FF', cloth: ['#FFE9A0', '#F7CB52', '#C98F1C'], inner: ['#FFF8E6', '#EADDB8'] }
    };
    const FACE = {
        layla: 'M223 212C220 150 255 116 300 116S380 150 377 212C377 246 371 276 356 303C341 329 320 347 300 348C280 347 259 329 244 303C229 276 223 246 223 212Z',
        noor: 'M228 214C226 156 258 124 300 124S374 156 372 214C372 246 366 276 352 302C338 327 319 344 300 345C281 344 262 327 248 302C234 276 228 246 228 214Z',
        zaid: 'M217 208C213 146 250 110 300 110S387 146 383 208C384 240 383 268 377 292C371 317 352 341 331 352C315 360 285 360 269 352C248 341 229 317 223 292C217 268 216 240 217 208Z'
    };
    const stops = (colors, extra = '') => colors.map((c, i) => `<stop offset="${i / (colors.length - 1)}" stop-color="${c}" ${extra}/>`).join('');

    function defs(who, L, u) {
        return `<defs>
            <linearGradient id="${u}sk" x1=".15" y1="0" x2=".9" y2="1">${stops(L.skin)}</linearGradient>
            <linearGradient id="${u}nk" x1="0" y1="0" x2="0" y2="1">${stops([L.skin[2], L.skin[1], L.skin[1]])}</linearGradient>
            <linearGradient id="${u}hr" x1=".2" y1="0" x2=".8" y2="1">${stops(L.hair)}</linearGradient>
            <linearGradient id="${u}cl" x1=".1" y1="0" x2=".85" y2="1">${stops(L.cloth)}</linearGradient>
            <linearGradient id="${u}cd" x1="0" y1="0" x2="0" y2="1">${stops([L.cloth[1], L.cloth[2]])}</linearGradient>
            <linearGradient id="${u}in" x1="0" y1="0" x2="0" y2="1">${stops(L.inner)}</linearGradient>
            <radialGradient id="${u}ir" cx=".5" cy=".7" r=".6">${stops(L.iris)}</radialGradient>
            <radialGradient id="${u}bl"><stop offset="0" stop-color="${L.blush}" stop-opacity="${L.male ? .16 : .42}"/><stop offset="1" stop-color="${L.blush}" stop-opacity="0"/></radialGradient>
            <radialGradient id="${u}sc"><stop offset="0" stop-color="#DCE8FF" stop-opacity=".75"/><stop offset="1" stop-color="#DCE8FF" stop-opacity="0"/></radialGradient>
            <linearGradient id="${u}ph" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#3A4468"/><stop offset="1" stop-color="#141A33"/></linearGradient>
            <clipPath id="${u}fc"><path d="${FACE[who]}"/></clipPath>
            <clipPath id="${u}ey"><path d="${L.male ? 'M-17 1C-11 -9 8 -10 16 3C9 8 -9 9 -17 1Z' : 'M-18 0C-11 -13 8 -13 17 4C9 10 -9 10 -18 0Z'}"/></clipPath>
        </defs>`;
    }

    /* ---------- face ---------- */
    function eye(L, u, side) {
        const x = side === 'l' ? 267 : 333, flip = side === 'l' ? '' : ' scale(-1 1)';
        const shape = L.male ? 'M-17 1C-11 -9 8 -10 16 3C9 8 -9 9 -17 1Z' : 'M-18 0C-11 -13 8 -13 17 4C9 10 -9 10 -18 0Z';
        const lid = L.male ? 'M-19 1C-12 -12 8 -13 18 4C9 -6 -9 -7 -17 2Z' : 'M-25 -7C-22 -5 -20 -4 -18 -3C-11 -17 9 -17 19 5C9 -9 -8 -10 -17 2C-20 -1 -23 -4 -25 -7Z';
        return `<g transform="translate(${x} 224) scale(${L.male ? 1.12 : 1.2})"><g data-part="open-${side}">
            <g transform="${flip.trim()}"><path d="${shape}" fill="#FFFCF7"/></g>
            <g transform="${flip.trim()}" clip-path="url(#${u}ey)"><g transform="${flip.trim()}"><g data-part="iris-${side}">
                <circle r="${L.male ? 8.4 : 9.8}" fill="url(#${u}ir)"/><circle r="${L.male ? 8.4 : 9.8}" fill="none" stroke="#1A0E0A" stroke-opacity=".55" stroke-width="1.4"/><circle r="4.4" fill="#100808"/>
                <circle cx="-3" cy="-3.6" r="2.7" fill="#fff"/><circle cx="3.4" cy="3" r="1.2" fill="#fff" opacity=".7"/></g></g>
                <path d="M-20 -14H20V-5C8 -11 -9 -10 -20 0Z" fill="${L.skin[2]}" opacity=".35"/></g>
            <g transform="${flip.trim()}"><path d="${lid}" fill="${L.male ? '#1C1210' : '#24130F'}"/>
                <path d="${L.male ? 'M-15 -11C-7 -16 7 -16 15 -8' : 'M-17 -10C-9 -19 7 -19 16 -8'}" fill="none" stroke="${L.skin[2]}" stroke-width="2" stroke-linecap="round" opacity=".7"/>
                <path d="${L.male ? 'M-12 9C-4 12 6 11 12 8' : 'M-13 9C-4 13 7 12 13 9'}" fill="none" stroke="${L.skin[2]}" stroke-width="1.6" stroke-linecap="round" opacity=".55"/></g></g>
            <g data-part="shut-${side}" opacity="0" transform="${flip.trim()}"><path d="M-18 1C-9 9 8 10 17 4" fill="none" stroke="#24130F" stroke-width="3.4" stroke-linecap="round"/>${L.male ? '' : '<path d="M-17 2L-23 5M-12 6L-16 11" stroke="#24130F" stroke-width="2.2" stroke-linecap="round"/>'}</g></g>`;
    }
    function brow(L, side) {
        const d = L.male ? 'M-25 5C-17 -6 4 -10 23 -4C25 -2 25 2 23 4C6 -1 -10 1 -23 9C-25 8 -26 7 -25 5Z' : 'M-24 4C-15 -8 4 -11 22 -3C23 -1 23 1 21 2C5 -4 -9 -2 -23 6C-24 6 -25 5 -24 4Z';
        const x = side === 'l' ? 266 : 334;
        return `<g data-part="brow-${side}"><path transform="translate(${x} ${L.male ? 194 : 191})${side === 'l' ? '' : ' scale(-1 1)'}" d="${d}" fill="${L.brow}"/></g>`;
    }
    function mouth(L) {
        const [up, low] = L.lip, w = L.male ? 1.1 : 1.08, m = (name, body, on) => `<g data-mouth="${name}" opacity="${on ? 1 : 0}">${body}</g>`;
        const lips = (a, b) => L.male
            ? `<path d="${a}" fill="${up}" opacity=".85"/><path d="${b}" fill="${low}" opacity=".8"/>`
            : `<path d="${a}" fill="${up}"/><path d="${b}" fill="${low}"/><path d="M-8 6C-3 8 4 8 9 6" stroke="#fff" stroke-width="2.2" stroke-linecap="round" opacity=".45" fill="none"/>`;
        return `<g transform="translate(300 ${L.male ? 307 : 304}) scale(${w})">
            ${m('calm', lips('M-22 0C-13 -6 -5 -8 0 -5C5 -8 13 -6 22 0C10 2 -10 2 -22 0Z', 'M-22 0C-10 3 10 3 22 0C15 11 -15 11 -22 0Z'), true)}
            ${m('worry', lips('M-20 4C-12 -4 -5 -6 0 -3C5 -7 13 -6 21 -1C10 2 -8 3 -20 4Z', 'M-20 4C-8 4 10 3 21 -1C16 10 -12 13 -20 4Z'))}
            ${m('smile', lips('M-31 -12C-18 -5 -7 -5 0 -2C7 -5 18 -5 31 -12C18 6 -18 6 -31 -12Z', 'M-31 -12C-18 7 18 7 31 -12C22 15 -22 15 -31 -12Z') + `<path d="M-37 -16C-34 -14 -33 -11 -33 -8M37 -16C34 -14 33 -11 33 -8" stroke="${L.skin[2]}" stroke-width="2.4" stroke-linecap="round" fill="none" opacity=".8"/>`)}
            ${m('laugh', `<path d="M-29 -8C-12 -3 12 -3 29 -8C27 14 14 25 0 25S-27 14 -29 -8Z" fill="#5A1722"/><path d="M-26 -6C-12 -1 12 -1 26 -6L23 4C11 8 -11 8 -23 4Z" fill="#fff"/><path d="M-15 17C-8 10 8 10 15 17C8 25 -8 25 -15 17Z" fill="#E0646A"/><path d="M-30 -9C-12 -4 12 -4 30 -9" fill="none" stroke="${up}" stroke-width="3.6" stroke-linecap="round"/><path d="M-27 0C-24 16 -13 26 0 26S24 16 27 0" fill="none" stroke="${low}" stroke-width="3.6" stroke-linecap="round"/><path d="M-36 -13C-34 -10 -33 -7 -33 -4M36 -13C34 -10 33 -7 33 -4" stroke="${L.skin[2]}" stroke-width="2.4" stroke-linecap="round" fill="none" opacity=".8"/>`)}</g>`;
    }
    function face(who, L, u) {
        const shadow = who === 'zaid' ? 'M214 214C224 178 232 160 252 148C284 158 330 156 352 146C370 160 378 180 386 214V96H214Z'
            : who === 'noor' ? 'M222 224C228 178 254 150 300 150S372 178 378 224V110H222Z' : 'M216 236C232 196 262 172 326 126C342 162 370 182 384 236V100H216Z';
        const beard = !L.male ? '' : `<path d="M216 232C222 262 228 270 246 276C258 279 264 284 270 288C282 280 292 281 300 285C308 281 318 280 330 288C336 284 342 279 354 276C372 270 378 262 384 232C388 300 372 340 332 358C312 366 288 366 268 358C228 340 212 300 216 232Z" fill="url(#${u}hr)"/>
            <path d="M268 297C278 293 290 294 300 296C310 294 322 293 332 297C330 318 316 324 300 324S270 318 268 297Z" fill="${L.skin[1]}"/>
            <path d="M264 296C272 283 288 281 300 286C312 281 328 283 336 296C322 290 310 292 300 295C290 292 278 290 264 296Z" fill="${L.hair[1]}"/>
            <path d="M286 327C294 331 306 331 314 327C312 336 306 340 300 340S288 336 286 327Z" fill="${L.hair[2]}" opacity=".7"/>
            <path d="M232 288C240 318 258 338 282 348M368 288C360 318 342 338 318 348M248 300C256 322 268 334 284 340M352 300C344 322 332 334 316 340" stroke="${L.shine}" stroke-width="2" fill="none" stroke-linecap="round" opacity=".5"/>`;
        return `<path d="${FACE[who]}" fill="url(#${u}sk)"/><g clip-path="url(#${u}fc)">
            <path d="M348 110C398 150 398 300 330 360H400V110Z" fill="${L.skin[2]}" opacity=".3"/>
            <path d="${shadow}" fill="${L.skin[2]}" opacity=".45"/>
            <ellipse cx="248" cy="268" rx="30" ry="22" fill="url(#${u}bl)"/><ellipse cx="352" cy="268" rx="30" ry="22" fill="url(#${u}bl)"/>
            <ellipse cx="258" cy="172" rx="34" ry="20" fill="#fff" opacity=".12"/>${beard}</g>
            <path d="M311 206C314 232 317 248 ${L.male ? '320 262C322 274 310 279 302 279' : '316 261C317 271 309 276 302 276'}C309 268 308 240 303 210Z" fill="${L.skin[2]}" opacity=".24"/>
            <path d="${L.male ? 'M281 269C281 277 289 281 296 278M319 269C319 277 311 281 304 278' : 'M285 268C286 275 291 277 296 275M315 268C314 275 309 277 304 275'}" stroke="${L.skin[2]}" stroke-width="${L.male ? 3.4 : 2.6}" fill="none" stroke-linecap="round"/>
            <ellipse cx="298" cy="${L.male ? 262 : 260}" rx="7" ry="5" fill="#fff" opacity=".28"/>
            ${L.male ? '' : `<ellipse cx="300" cy="322" rx="15" ry="4" fill="${L.skin[2]}" opacity=".3"/><ellipse cx="299" cy="334" rx="12" ry="6" fill="#fff" opacity=".14"/>`}${mouth(L)}${eye(L, u, 'l')}${eye(L, u, 'r')}${brow(L, 'l')}${brow(L, 'r')}`;
    }

    /* ---------- hair ---------- */
    const strands = (paths, color, o = .55, w = 3) => `<g fill="none" stroke="${color}" stroke-width="${w}" stroke-linecap="round" opacity="${o}">${paths.map(d => `<path d="${d}"/>`).join('')}</g>`;
    function hairBack(who, L, u) {
        if (who === 'layla') return `<path d="M300 66C204 62 166 126 170 206C172 246 150 262 150 304C150 342 130 360 134 400C138 436 160 454 144 506C180 528 232 516 256 474H344C368 516 420 528 456 506C440 454 462 436 466 400C470 360 450 342 450 304C450 262 428 246 430 206C434 126 396 62 300 66Z" fill="url(#${u}hr)"/>
            <path d="M218 300C206 360 222 420 208 490C240 494 262 470 270 430V320ZM382 300C394 360 378 420 392 490C360 494 338 470 330 430V320Z" fill="${L.hair[2]}" opacity=".55"/>`;
        if (who === 'noor') return `<path d="M300 78C216 76 182 134 184 214C186 286 198 326 172 376C150 416 124 444 112 494L488 494C476 444 450 416 428 376C402 326 414 286 416 214C418 134 384 76 300 78Z" fill="url(#${u}hr)"/>`;
        return '';
    }
    function hairFront(who, L, u) {
        if (who === 'layla') return `<path d="M322 88C256 68 206 114 203 196C202 244 182 262 182 302C182 338 162 354 164 392C166 426 186 442 166 490C206 484 232 446 228 400C224 356 248 322 238 272C232 244 228 226 232 206C264 196 308 162 322 110Z" fill="url(#${u}hr)"/>
            <path d="M322 88C376 76 399 130 397 196C398 244 418 262 418 302C418 338 438 354 436 392C434 426 414 442 434 490C394 484 368 446 372 400C376 356 352 322 362 272C368 244 372 226 368 206C350 192 330 158 322 110Z" fill="url(#${u}hr)"/>
            <path d="M236 208C230 232 234 256 240 282C248 322 230 356 232 396C218 360 236 326 226 286C220 256 222 228 236 208ZM364 208C370 232 366 256 360 282C352 322 370 356 368 396C382 360 364 326 374 286C380 256 378 228 364 208Z" fill="${L.hair[2]}" opacity=".45"/>
            ${strands(['M316 96C268 98 226 138 220 200C218 240 200 268 200 306', 'M318 106C296 146 262 174 230 194', 'M198 320C196 352 180 368 182 398C184 424 198 440 190 466', 'M328 98C362 112 382 150 384 200C386 240 402 268 402 306', 'M402 320C404 352 420 368 418 398C416 424 404 440 410 466', 'M326 110C336 148 352 174 372 192'], L.shine, .7, 3.2)}
            ${strands(['M296 84C250 92 216 128 212 186', 'M210 318C206 350 190 366 192 396'], '#fff', .14, 7)}
            <circle cx="222" cy="292" r="7.5" fill="none" stroke="#F6C453" stroke-width="3.4"/><circle cx="378" cy="292" r="7.5" fill="none" stroke="#F6C453" stroke-width="3.4"/>`;
        if (who === 'zaid') return `<path d="M214 226C204 176 206 128 232 102C252 78 288 70 318 74C352 74 380 92 388 124C396 152 394 192 386 226C382 204 378 186 370 168C364 152 358 146 350 142C322 154 276 152 252 140C238 152 226 176 220 198Z" fill="url(#${u}hr)"/>
            <path d="M232 110C240 84 270 66 300 70C330 60 372 78 384 112C370 104 356 102 344 106C350 98 340 92 326 94C330 88 312 84 300 92C290 84 268 88 262 100C252 96 240 100 232 110Z" fill="${L.hair[0]}"/>
            ${strands(['M246 124C254 104 272 92 292 92', 'M276 132C284 110 302 100 324 100', 'M316 136C324 118 340 110 358 114', 'M352 134C360 126 370 124 378 130', 'M236 146C238 132 244 122 252 116'], L.shine, .75, 3.4)}
            <path d="M218 204C216 220 216 232 218 242C224 236 226 222 226 208ZM382 204C384 220 384 232 382 242C376 236 374 222 374 208Z" fill="${L.hair[1]}" opacity=".8"/>`;
        // Noor: the scarf frames the face, with an under-cap and soft folds.
        return `<path fill-rule="evenodd" fill="url(#${u}hr)" d="M300 76C214 74 180 132 182 214C184 270 190 306 204 338C226 382 262 398 300 398S374 382 396 338C410 306 416 270 418 214C420 132 386 74 300 76ZM300 136C342 136 366 168 366 216C366 272 338 334 300 336S234 272 234 216C234 168 258 136 300 136Z"/>
            <path d="M238 196C246 156 268 138 300 138S354 156 362 196C350 166 330 154 300 154S250 166 238 196Z" fill="${L.hair[2]}" opacity=".85"/>
            <path d="M234 216C234 272 262 334 300 336S366 272 366 216C372 280 346 350 300 352S228 280 234 216Z" fill="${L.hair[2]}" opacity=".4"/>
            ${strands(['M208 150C226 112 260 94 298 92', 'M196 208C198 170 208 140 226 120', 'M204 320C216 350 240 372 270 382', 'M398 300C388 340 364 366 334 380'], '#fff', .5, 4)}
            ${strands(['M400 170C408 220 402 280 384 326', 'M386 130C402 160 406 190 406 220', 'M214 280C222 320 244 352 276 368'], L.hair[2], .5, 3.4)}`;
    }

    /* ---------- body ---------- */
    function body(who, L, u) {
        const neck = L.male ? 'M246 318V404C238 428 224 440 206 450C250 486 350 486 394 450C376 440 362 428 354 404V318Z' : 'M266 322V404C262 424 246 436 228 446C262 476 338 476 372 446C354 436 338 424 334 404V322Z';
        const torso = L.male ? 'M14 760C18 636 40 544 98 504C142 474 204 462 246 426C268 452 332 452 354 426C396 462 458 474 502 504C560 544 582 636 586 760Z' : 'M76 760C80 640 98 556 146 516C182 488 226 474 262 438C276 456 324 456 338 438C374 474 418 488 454 516C502 556 520 640 524 760Z';
        const neckArt = `<path d="${neck}" fill="url(#${u}nk)"/><path d="${L.male ? 'M246 330C262 378 338 378 354 330V376C330 412 270 412 246 376Z' : 'M266 326C276 366 324 366 334 326V364C320 392 280 392 266 364Z'}" fill="${L.skin[2]}" opacity=".55"/>`;
        if (who === 'layla') return neckArt + `<path d="M236 452H364V760H236Z" fill="url(#${u}in)"/>
            <path d="M236 448C256 486 344 486 364 448C376 520 340 560 300 562S224 520 236 448Z" fill="url(#${u}in)"/><path d="M240 452C262 486 338 486 360 452" fill="none" stroke="#D9C5AC" stroke-width="5"/>
            <path d="M258 440C214 474 176 488 144 516C98 556 80 640 76 760H252C238 660 226 560 258 440ZM342 440C386 474 424 488 456 516C502 556 520 640 524 760H348C362 660 374 560 342 440Z" fill="url(#${u}cl)"/>
            <path d="M258 440C230 462 212 474 200 480C206 540 226 590 246 622C240 560 244 500 258 440ZM342 440C370 462 388 474 400 480C394 540 374 590 354 622C360 560 356 500 342 440Z" fill="${L.cloth[0]}"/>
            <path d="M200 480C206 540 226 590 246 622M400 480C394 540 374 590 354 622" stroke="${L.cloth[2]}" stroke-width="3" fill="none" opacity=".5"/>
            <path d="M286 470L300 492L314 470" fill="none" stroke="#F6C453" stroke-width="2.4"/><circle cx="300" cy="495" r="5" fill="#F6C453"/>`;
        if (who === 'zaid') return neckArt + `<path d="M222 440C250 470 350 470 378 440V760H222Z" fill="url(#${u}in)"/><path d="M222 446C250 494 350 494 378 446" fill="none" stroke="#C3CCE6" stroke-width="7"/>
            <path d="M246 426C204 462 142 474 98 504C40 544 18 636 14 760H250C240 664 228 560 236 452ZM354 426C396 462 458 474 502 504C560 544 582 636 586 760H350C360 664 372 560 364 452Z" fill="url(#${u}cl)"/>
            <path d="M246 426C222 436 204 450 196 470C204 504 226 528 250 538C238 504 236 462 246 426ZM354 426C378 436 396 450 404 470C396 504 374 528 350 538C362 504 364 462 354 426Z" fill="${L.cloth[0]}"/>
            <path d="M250 538C246 620 250 690 252 760M350 538C354 620 350 690 348 760" stroke="${L.cloth[2]}" stroke-width="4" fill="none" opacity=".7"/>
            <path d="M150 600H222V652Q186 668 150 652Z" fill="${L.cloth[2]}" opacity=".28"/><path d="M150 600H222" stroke="${L.cloth[2]}" stroke-width="3" opacity=".6"/>`;
        return `<path d="${torso}" fill="url(#${u}cl)"/><path d="M262 520C256 600 256 690 258 760H342C344 690 344 600 338 520Z" fill="url(#${u}in)"/><path d="M262 520C256 600 256 690 258 760M338 520C344 600 344 690 342 760" stroke="${L.cloth[2]}" stroke-width="3" fill="none" opacity=".5"/>
            ${[590, 650, 710].map(y => `<circle cx="300" cy="${y}" r="6" fill="${L.cloth[2]}" opacity=".5"/>`).join('')}
            <path d="M196 332C160 388 122 428 112 500C170 552 260 560 318 520C384 552 450 540 488 496C478 428 440 388 404 332C380 398 220 398 196 332Z" fill="url(#${u}hr)"/>
            <path d="M208 352C250 420 330 440 410 420C448 440 474 466 488 496C450 540 384 552 318 520C262 482 222 424 208 352Z" fill="${L.hair[1]}"/>
            <path d="M208 352C250 420 330 440 410 420C336 462 246 442 208 352Z" fill="${L.hair[2]}" opacity=".4"/>
            ${strands(['M232 404C270 446 330 466 400 462', 'M254 446C290 482 340 500 404 498', 'M150 452C160 486 190 512 232 522', 'M176 410C176 448 198 484 242 504'], '#fff', .32, 4)}
            ${strands(['M220 384C262 436 340 452 430 444', 'M270 474C306 504 350 520 400 520', 'M134 480C150 508 180 528 214 534'], L.hair[2], .5, 3)}`;
    }
    const cuff = (d, fill) => `<path d="${d}" fill="${fill}"/>`;
    function sleeve(who, L, u, side) {
        const mirror = side === 'l' ? '' : ' transform="translate(600 0) scale(-1 1)"';
        const d = L.male ? 'M98 504C48 548 24 640 40 712C58 760 128 752 182 710C210 688 232 672 246 660L218 604C188 624 160 636 148 630C150 590 158 552 152 520C140 506 118 500 98 504Z'
            : 'M146 516C106 556 88 640 104 712C120 756 182 742 224 704C244 686 256 672 264 660L240 612C216 630 190 640 180 634C182 596 188 560 184 530C176 518 160 512 146 516Z';
        return `<g${mirror}><path d="${d}" fill="url(#${u}cl)"/><path d="${L.male ? 'M148 630C150 590 158 552 152 520C166 560 170 600 164 640C196 640 220 622 232 632L246 660C232 672 210 688 182 710C150 734 112 748 78 742C130 730 150 690 148 630Z' : 'M180 634C182 596 188 560 184 530C196 566 198 604 194 640C216 640 236 622 248 630L264 660C256 672 244 686 224 704C196 728 166 744 138 742C176 722 184 682 180 634Z'}" fill="${L.cloth[2]}" opacity=".38"/>
            ${strands(L.male ? ['M72 600C70 640 78 676 96 700', 'M108 570C104 600 106 630 112 652'] : ['M128 600C124 640 132 676 148 700', 'M156 570C152 600 154 626 160 646'], L.cloth[2], .35, 3)}
            ${cuff(L.male ? 'M216 602L232 596L262 652L246 664Z' : 'M238 610L252 604L278 654L264 664Z', L.cloth[2])}</g>`;
    }
    function phoneHands(L, u) {
        const hand = side => {
            const m = side === 'l' ? '' : ' transform="translate(600 0) scale(-1 1)"', y0 = 590;
            return `<g${m}><path d="M${L.male ? 226 : 240} 612C238 588 252 578 262 580C270 606 270 660 258 676C246 682 232 668 ${L.male ? 226 : 238} 650Z" fill="${L.skin[2]}"/>
                ${[0, 1, 2, 3].map(i => `<g transform="translate(${246 + (i === 3 ? 3 : 0)} ${y0 + i * 22}) rotate(${-5 + i * 2})"><rect width="${i === 3 ? 30 : 36}" height="${L.male ? 22 : 19}" rx="${L.male ? 11 : 9.5}" fill="url(#${u}sk)"/><path d="M4 ${L.male ? 19 : 16}H${i === 3 ? 22 : 28}" stroke="${L.skin[2]}" stroke-width="2.4" stroke-linecap="round" opacity=".6"/><ellipse cx="${i === 3 ? 24 : 30}" cy="${L.male ? 10 : 9}" rx="4.6" ry="5" fill="#fff" opacity=".32"/></g>`).join('')}</g>`;
        };
        return `<ellipse cx="300" cy="590" rx="130" ry="150" fill="url(#${u}sc)" opacity=".35"/>
            <rect x="248" y="540" width="104" height="186" rx="20" fill="url(#${u}ph)"/><rect x="250" y="542" width="100" height="182" rx="18" fill="none" stroke="#fff" stroke-opacity=".22" stroke-width="2"/>
            <rect x="258" y="550" width="40" height="40" rx="12" fill="#0B1022"/><circle cx="270" cy="562" r="7" fill="#26325C"/><circle cx="287" cy="562" r="7" fill="#26325C"/><circle cx="278" cy="578" r="7" fill="#26325C"/><circle cx="268" cy="560" r="2.2" fill="#9DB0FF"/><circle cx="285" cy="560" r="2.2" fill="#9DB0FF"/>
            <g opacity=".5"><circle cx="293" cy="640" r="7" fill="#3347FF"/><circle cx="307" cy="640" r="7" fill="#FF6A4D"/><circle cx="300" cy="651" r="7" fill="#FFE17A"/></g>${hand('l')}${hand('r')}`;
    }
    // A raised hand with its forearm. It waits below the picture until it is needed.
    function coverHand(L, u, side) {
        const fw = L.male ? 21 : 18, xs = [0, 1, 2, 3].map(i => -fw * 2 + i * fw), lens = side === 'l' ? [58, 68, 72, 64] : [64, 72, 68, 58];
        return `<g data-part="hand-${side}" opacity="0"><path d="M${-fw * 1.75} 62C${-fw * 1.9} 150 ${-fw * 2.6} 300 ${-fw * 4.2} 640H${fw * 3.6}C${fw * 2.8} 300 ${fw * 2} 150 ${fw * 1.75} 62Z" fill="url(#${u}cl)"/><path d="M0 70C10 160 20 320 30 640H${fw * 3.6}C${fw * 2.8} 300 ${fw * 2} 150 ${fw * 1.75} 62Z" fill="${L.cloth[2]}" opacity=".3"/>
            <path d="M${-fw * 1.9} 64Q0 84 ${fw * 1.9} 64L${fw * 1.95} 88Q0 106 ${-fw * 1.95} 88Z" fill="${L.cloth[2]}"/>
            <path d="M${-fw * 2} -6C${-fw * 2.2} 30 ${-fw * 1.9} 56 ${-fw * 1.6} 74Q0 88 ${fw * 1.6} 74C${fw * 1.9} 56 ${fw * 2.2} 30 ${fw * 2} -6Z" fill="url(#${u}sk)"/>
            <g transform="translate(${side === 'l' ? fw * 1.7 : -fw * 1.7} 34) rotate(${side === 'l' ? 38 : -38})"><rect x="${-fw * .55}" y="-46" width="${fw * 1.1}" height="64" rx="${fw * .55}" fill="url(#${u}sk)"/><path d="M${side === 'l' ? -fw * .5 : fw * .5} 8V-30" stroke="${L.skin[2]}" stroke-width="2" opacity=".45"/></g>
            ${xs.map((x, i) => `<g data-finger="${i}" style="transform-origin:${x + fw / 2}px 4px"><rect x="${x + .6}" y="${-lens[i]}" width="${fw - 1.2}" height="${lens[i] + 22}" rx="${fw / 2}" fill="url(#${u}sk)"/><path d="M${x + fw - 1} ${-lens[i] + 14}V8" stroke="${L.skin[2]}" stroke-width="2" stroke-linecap="round" opacity=".55"/><rect x="${x + fw * .28}" y="${-lens[i] + 4}" width="${fw * .44}" height="${fw * .5}" rx="${fw * .2}" fill="#fff" opacity=".35"/></g>`).join('')}
            ${strands(['M-14 30C-4 36 6 36 14 30'], L.skin[2], .4, 2)}</g>`;
    }

    function svg(who, options = {}) {
        const L = LOOK[who], u = 'cw' + (++count), { phone = false, hands = false, className = '', viewBox = '0 30 600 686' } = options;
        return `<svg class="crew-figure ${className}" data-who="${who}" viewBox="${viewBox}" preserveAspectRatio="xMidYMax meet" aria-hidden="true" focusable="false">${defs(who, L, u)}
            <g data-part="all"><g data-part="body">
                ${who === 'noor' ? '' : `<g data-part="back">${hairBack(who, L, u)}</g>`}
                ${who === 'noor' ? hairBack(who, L, u) : ''}<g transform="translate(0 -44)">${body(who, L, u)}</g>
                <g data-part="head">${who === 'zaid' ? `<path d="M216 214C200 204 194 222 200 244C204 262 214 268 222 262ZM384 214C400 204 406 222 400 244C396 262 386 268 378 262Z" fill="url(#${u}sk)"/><path d="M206 226C206 240 212 250 218 252M394 226C394 240 388 250 382 252" fill="none" stroke="${L.skin[2]}" stroke-width="3" stroke-linecap="round" opacity=".7"/>` : ''}${face(who, L, u)}${hairFront(who, L, u)}</g>
                ${phone ? `<g transform="translate(0 -44)">${sleeve(who, L, u, 'l')}${sleeve(who, L, u, 'r')}${phoneHands(L, u)}</g>` : ''}
            </g>${hands ? coverHand(L, u, 'l') + coverHand(L, u, 'r') : ''}</g></svg>`;
    }

    /* ---------- movement ---------- */
    const START = { gx: 0, gy: 0, blink: 0, brow: 0, browTilt: 0, tilt: 0, x: 0, y: 0, hl: 0, hr: 0, spread: 0 };
    function rig(root) {
        const part = name => root.querySelector(`[data-part="${name}"]`), male = root.dataset.who === 'zaid';
        const p = Object.fromEntries(['head', 'body', 'iris-l', 'iris-r', 'open-l', 'open-r', 'shut-l', 'shut-r', 'brow-l', 'brow-r', 'hand-l', 'hand-r', 'back'].map(n => [n, part(n)]));
        const mouths = [...root.querySelectorAll('[data-mouth]')], fingers = [...root.querySelectorAll('[data-finger]')];
        const now = { ...START, mouth: { calm: 1 } }, goal = { ...START, mouth: 'calm' };
        const f = n => n.toFixed(2);
        function draw() {
            const iris = `translate(${f(now.gx * 6.5)} ${f(now.gy * 4.2)})`;
            p['iris-l'].setAttribute('transform', iris); p['iris-r'].setAttribute('transform', iris);
            const open = Math.max(.06, 1 - now.blink), shut = now.blink > .82 ? 1 : 0;
            for (const s of ['l', 'r']) {
                p['open-' + s].setAttribute('transform', `scale(1 ${f(open)})`); p['open-' + s].setAttribute('opacity', shut ? 0 : 1); p['shut-' + s].setAttribute('opacity', shut);
                const sign = s === 'l' ? 1 : -1;
                p['brow-' + s].setAttribute('transform', `translate(0 ${f(-now.brow * 8)}) rotate(${f(sign * now.browTilt * -9)} ${s === 'l' ? 266 : 334} 196)`);
                const h = p['hand-' + s], k = s === 'l' ? now.hl : now.hr;
                if (h) {
                    const x = s === 'l' ? 262 : 338, side = s === 'l' ? -1 : 1;
                    h.setAttribute('transform', `translate(${f(x + side * (1 - k) * 90)} ${f(246 + (1 - k) * 560 + now.spread * 8)}) rotate(${f(side * (-10 + (1 - k) * 24))})`);
                    h.setAttribute('opacity', k > .02 ? 1 : 0);
                }
            }
            fingers.forEach(g => { g.style.transform = `rotate(${f((Number(g.dataset.finger) - 1.5) * 9 * now.spread)}deg)`; });
            const turn = now.gx * (male ? 1.6 : 2.4);
            p.head.setAttribute('transform', `translate(${f(now.x + turn)} ${f(now.y)}) rotate(${f(now.tilt)} 300 360)`);
            if (p.back) p.back.setAttribute('transform', `translate(${f(now.x * .6)} ${f(now.y * .5)}) rotate(${f(now.tilt * .5)} 300 380)`);
            mouths.forEach(m => m.setAttribute('opacity', f(now.mouth[m.dataset.mouth] || 0)));
        }
        // amount 1 jumps to the goal; smaller values ease towards it.
        function step(amount = 1) {
            for (const key of Object.keys(START)) now[key] += (goal[key] - now[key]) * (key === 'blink' ? Math.min(1, amount * 2.4) : amount);
            for (const m of mouths) { const n = m.dataset.mouth, to = n === goal.mouth ? 1 : 0; now.mouth[n] = (now.mouth[n] || 0) + (to - (now.mouth[n] || 0)) * Math.min(1, amount * 1.8); }
            draw();
        }
        draw();
        return { root, now, goal, set: values => Object.assign(goal, values), step };
    }

    window.GatherCrew = { svg, rig, names: ['layla', 'zaid', 'noor'] };
})();
