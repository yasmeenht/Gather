/* After-plan pages use the original Gather views and the memories API. */
(() => {
    'use strict';
    const pageMode = 'archive';
    const params = new URLSearchParams(location.search);
    const requestedAlbum = params.get('archive') || params.get('id');
    const requestedRoom = params.get('room') || (requestedAlbum?.startsWith('a-') ? requestedAlbum.slice(2) : null);
    const content = document.querySelector('#app');
    let projectData, people, albums, renderPage;
    const pageViews = {},
        actionHandlers = {};
    const pageState = { me: {}, savedPlaces: [] };
    let returnFocus;
    const repository = {
        async json(url) {
            const response = await fetch(url, {
                headers: { Accept: 'application/json', 'X-Requested-With':'XMLHttpRequest' }
            });
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                throw Error('Please sign in again.');
            }
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            return response.json();
        }
    };
    function destination(route) {
        const parts = route.replace(/^#\//, '').split('/');
        const paths = {
            archive: '../archive/archive.html',
            gallery: '../gallery/gallery.html',
            profile: '../profile/profile.html',
            subscription: '../subscription/subscription.html',
            dashboard: '../dashboard/dashboard.html',
            room: '../room/room.html',
            create: '../create/create.html',
            login: '../login/login.html',
            forgot: '../forgot/forgot.html',
            pricing: '../subscription/subscription.html',
            town: '../town/town.html',
            admin: '../admin/dashboard/dashboard.html',
            '': '../dashboard/dashboard.html'
        };
        return (
            (paths[parts[0]] || '../dashboard/dashboard.html') +
            (parts[1]
                ? '?' +
                  (parts[0] === 'gallery' ? 'archive' : 'room') +
                  '=' +
                  encodeURIComponent(parts[1])
                : '')
        );
    }
    function closeModal() {
        document.querySelector('.scrim')?.remove();
        document.body.style.overflow = '';
        returnFocus?.focus();
    }
    async function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
        navbar.querySelectorAll('.nav-links a').forEach((link) => {
            const text = link.textContent.trim();
            const active =
                text ===
                'Archive';
            link.classList.toggle('on', active);
            if (active) link.setAttribute('aria-current', 'page');
            else link.removeAttribute('aria-current');
        });
        const profile = navbar.querySelector('.av');
        if (profile) {
            profile.textContent = (window.gatherCurrentUser?.name || pageState.me.name || 'Lina Haddad')
                .split(' ')
                .map((word) => word[0])
                .join('')
                .slice(0, 2);
            if (pageState.me.avatar) profile.innerHTML = '<img src="' + escapeHtml(pageState.me.avatar) + '" alt="">';
        }
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    function adaptAlbum(album) {
        return {...album, id:String(album.id), photos:album.photos.map(photo => ({
            ...photo, id:String(photo.id), src:photo.url, liked:photo.likedByMe,
            by:photo.mine?'me':null, sz:photo.size, rot:photo.rotation
        }))};
    }

    async function initializePage() {
        try {
            const [rooms, records] = await Promise.all([repository.json('/api/rooms'), repository.json('/api/albums')]);
            projectData = rooms;
            people = projectData.people;
            for (const room of projectData.rooms)
                for (const member of room.members) people[member.id] ||= member;
            pageState.me = {name:people.me.name, avatar:window.gatherCurrentUser?.avatar};
            albums = records.map(adaptAlbum);

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configureAlbumMetadata();
            configureArchiveFeatures();

            await configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather</h2><p class="mt16" role="alert">We couldn’t load this page. Try again in a moment.</p><button class="btn mt24" onclick="location.reload()">Try again</button></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let queryElement,
        queryElements,
        escapeHtml;
    let initials, clamp, getPageContent, iconPaths;
    let icon, photoCatalog, fallbackArtwork, unsplashUrl;
    let person, renderAvatar, renderAvatarStack, createMemberRecord;
    let findAlbum, brand, polaroid, albumTypeLabels;
    let albumMembers;

    function artSvg(kind) {
        return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind] || fallbackArtwork.hills}</svg>`;
    }

    function photo(key, options = {}) {
        const photoDetails = photoCatalog[key] || photoCatalog.hike1;
        const [id, kind, gradientStart, gradientEnd, backgroundPosition, zoom] = photoDetails;
        const className = options.cls || '';
        const width = options.w || 800;
        const local = id === 'LOCAL';
        return `<div class="ph ${className} ${local ? 'local' : ''}" style="--g1:${gradientStart};--g2:${gradientEnd};${local ? `--local:var(--hero);--bp:${backgroundPosition};--zoom:${zoom};` : ''}${options.style || ''}"${options.attr ? ' ' + options.attr : ''}>
   ${local ? '' : `<div class="art">${artSvg(kind)}</div>`}
   ${local ? '' : `<img src="${unsplashUrl(id, width)}" alt="${escapeHtml(options.alt || '')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${options.inner || ''}</div>`;
    }

    function showToast(message) {
        document.querySelector('.toast')?.remove();
        const node = document.createElement('div');
        node.className = 'toast';
        node.role = 'status';
        node.textContent = message;
        document.body.append(node);
        setTimeout(() => node.remove(), 3000);
    }

    function refreshPage() {
        renderPage();
    }

    function renderArchiveCover(album, options) {
        const cover = album.photos[0];
        return cover ? renderPhotoImage(cover, options) : photo(album.ph, options);
    }

    function renderArchivePage() {
        const filterName = pageState.afilter || 'all';
        const list = albums.filter((album) => filterName === 'all' || album.type === filterName);
        const photoCount = albums.reduce((count, album) => count + album.photos.length, 0);
        let lastMon = '';
        const items = list
            .map((album, index) => {
            let monthLabel;
            if (album.mon !== lastMon) {
                monthLabel = `<div class="tmon rv z"><span>${escapeHtml(album.mon)}</span></div>`;
            } else {
                monthLabel = '';
            }
            lastMon = album.mon;
            const [day, member] = album.date.split(' ');
            return `${monthLabel}<div class="tit ${index % 2 ? 'alt' : ''}"><span class="node"></span>
     <div class="side rv ${index % 2 ? 'r' : 'l'}"><div class="bigdate">${day}<span style="color:var(--cob)"> ${member}</span></div><div class="cap mut mt8">${album.date.split(' ')[2]} · ${albumTypeLabels[album.type]}</div><div class="row g8 mt16">${renderAvatarStack(albumMembers(album), 'sm')}<span class="sm mut">${album.members.length} people</span></div></div>
     <a class="cardx rv ${index % 2 ? 'l' : 'r'}" style="--r:${[-1.5, 1.2, -0.8, 1.6, -1.2][index % 5]}deg" href="#/gallery/${album.id}">${renderArchiveCover(album, { cls: 'zoom', w: 900, inner: `<span class="chip sm ov" style="left:14px;top:14px;background:var(--but)">${icon('pin')}${escapeHtml(album.location)}</span>` })}
      <div class="bd"><h3 style="font-size:1.8rem">${escapeHtml(album.name)}</h3><p class="sm mut mt8">${escapeHtml(album.place)}</p>${album.note ? `<p class="hand mt8" style="font-size:1.5rem;color:var(--cob-d)">“${escapeHtml(album.note)}”</p>` : ''}
       <div class="row sp mt16"><div class="memstrip">${album.photos
                .slice(0, 4)
                .map(
   (photoRecord, key) =>
       `<div class="m" style="--r:${[-6, 4, -3, 6][key]}deg">${renderPhotoImage(photoRecord, { w: 160 })}</div>`
)
           .join(
   ''
)}</div><span class="btn s">${icon('camera')}${album.photos.length} ${album.photos.length === 1 ? 'memory' : 'memories'} ${icon('arrow')}</span></div></div></a></div>`;
        })
       .join('');
        return `<div class="page archive-page"><section class="archive-hero"><div class="wide archive-hero-inner">
   <div class="deco px fl hide-s archive-photo archive-photo-front" data-d="16">${polaroid('lanterns', 'golden hour', { w: 300 })}</div>
   <div class="deco px fl hide-s archive-photo archive-photo-back" data-d="-12">${polaroid('castle', 'top tower', { w: 260 })}</div>
   <div class="cap rv" style="color:var(--ink);opacity:.7">Archive</div><h1 class="rv archive-title" style="--i:1">Every plan, kept.</h1><p class="rv mt16" style="--i:2;font-size:1.2rem;max-width:40ch">All the Gathers that actually happened — with the photos to prove it.</p>
   <div class="row g16 w mt24 rv" style="--i:3"><span class="chip ink">${albums.length} ${albums.length === 1 ? 'Gather' : 'Gathers'}</span><span class="chip">${photoCount} ${photoCount === 1 ? 'memory' : 'memories'}</span><span class="chip">${((count) => count + (count === 1 ? ' friend' : ' friends'))(new Set(albums.flatMap((album) => album.members).filter(id => id !== 'me')).size)}</span></div>
   </div></section><div class="wide archive-content"><div class="filters mt48">${[
['all', 'All'],
['restaurant', 'Food'],
['activity', 'Activities'],
['tourism', 'Trips']
]
    .map(
   ([key, l]) =>
       `<button class="chip ${filterName === key ? 'on' : ''}" data-act="afilter" data-k="${key}">${l}</button>`
)
           .join('')}</div>
   ${items ? `<div class="tline mt24">${items}</div>` : `<div class="mt24">${!window.gatherEmptyState ? '<p class="center mut">Nothing here yet.</p>' : albums.length ? window.gatherEmptyState({
        compact: true, icon: 'camera', tone: 'but',
        title: 'Nothing in this filter yet',
        text: 'Pick another type above to see your other Gathers.'
    }) : window.gatherEmptyState({
        note: 'nothing here yet',
        title: 'Your first Gather will land here',
        text: 'When a plan is done, its photos and notes are kept here for everyone who went.',
        action: { label: 'Start a Gather →', href: '/pages/create/create.html' }
    })}</div>`}</div></div>`;
    }

    function filterArchive(button) {
        pageState.afilter = button.dataset.k;
        refreshPage();
    }

    function renderPhotoImage(photoRecord, options = {}) {
        if (photoRecord.src) {
            return `<div class="ph ${options.cls || ''}" style="${options.style || ''}"><img class="ok" src="${escapeHtml(photoRecord.src)}" alt="${escapeHtml(photoRecord.cap || '')}" loading="lazy">${options.inner || ''}</div>`;
        } else {
            return photo(photoRecord.k, options);
        }
    }
    document.addEventListener('change', event => {
        const input = event.target.closest('[data-tag-photo]');
        if (!input) return;
        pageState.cmp.items[Number(input.dataset.tagPhoto)].people = [...document.querySelectorAll('[data-tag-photo="' + input.dataset.tagPhoto + '"]:checked')].map(box => box.value);
    });

    function decorate() {
        document
            .querySelectorAll('a[href^="#/"]')
            .forEach((link) => (link.href = destination(link.getAttribute('href'))));
        content.querySelectorAll('.rv').forEach((node) => node.classList.add('vis'));
        content
            .querySelectorAll('[data-count]')
            .forEach((node) => (node.textContent = node.dataset.count));
        content
            .querySelectorAll('[data-w]')
            .forEach((node) => (node.style.width = node.dataset.w + '%'));
        content.querySelectorAll('.setrow .sw').forEach((button) => {
            const key = button.getAttribute('aria-label');
            if (key in pageState.settings) button.classList.toggle('on', pageState.settings[key]);
            button.setAttribute('role', 'switch');
            button.setAttribute('aria-checked', button.classList.contains('on'));
        });
    }
    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector, rootElement = document) => rootElement.querySelector(selector);
        queryElements = (selector, rootElement = document) => [...rootElement.querySelectorAll(selector)];

        escapeHtml = (text) =>
            String(text ?? '').replace(
                /[&<>"]/g,
                (color) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[color]
            );

        initials = (fullName) =>
            fullName
                .split(' ')
                .map((width) => width[0])
                .join('')
                .slice(0, 2)
                .toUpperCase();

        clamp = (value, minimum, maximum) => Math.max(minimum, Math.min(maximum, value));

        getPageContent = () => queryElement('#app');
    }

    function configureIconPaths() {

            /* ---------- icons ---------- */
        iconPaths = {
            cal: '<rect x="3" y="4.5" width="18" height="16" rx="3"/><path d="M8 2.5v4M16 2.5v4M3 10h18"/>',
            wallet: '<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5H19a2 2 0 0 1 2 2v2"/><path d="M3 7.5V17a2.5 2.5 0 0 0 2.5 2.5H19a2 2 0 0 0 2-2V10a1 1 0 0 0-1-1H5.5A2.5 2.5 0 0 1 3 6.5"/><circle cx="16.5" cy="14" r="1.2"/>',
            spark: '<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
            check: '<path d="M5 12.5l4.5 4.5L19 7.5"/>',
            x: '<path d="M6 6l12 12M18 6L6 18"/>',
            pin: '<path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
            clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
            users: '<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.8c2 .6 3.2 2.3 3.5 5.2"/>',
            vote: '<path d="M4 12l3-8h10l3 8v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1z"/><path d="M4 12h5l1 2h4l1-2h5"/><path d="M9 8.5l2 2 4-4"/>',
            camera: '<path d="M4 8h3l1.5-2.5h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="3.8"/>',
            video: '<rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3.5v10l-6-3.5"/>',
            link: '<path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1"/><path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1"/>',
            bell: '<path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/>',
            heart: '<path d="M12 20s-8-4.8-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.2 12 20 12 20z"/>',
            search: '<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
            plus: '<path d="M12 5v14M5 12h14"/>',
            arrow: '<path d="M5 12h14M13 6l6 6-6 6"/>',
            back: '<path d="M19 12H5M11 6l-6 6 6 6"/>',
            star: '<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 17l-5.2 2.7 1-5.9L3.5 9.7l5.9-.8z"/>',
            lock: '<rect x="4.5" y="10.5" width="15" height="10" rx="3"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
            gift: '<rect x="3.5" y="9" width="17" height="11" rx="2"/><path d="M12 9v11M3.5 13h17M12 9c-3 0-5-1-5-3a2 2 0 0 1 3.5-1.3C11.5 6 12 9 12 9zM12 9c3 0 5-1 5-3a2 2 0 0 0-3.5-1.3C12.5 6 12 9 12 9z"/>',
            map: '<path d="M9 4L3 6.5v13.5l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/>',
            compass: '<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z"/>',
            home: '<path d="M3.5 11L12 4l8.5 7"/><path d="M5.5 9.5V20h13V9.5"/>',
            food: '<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
            run: '<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
            bank: '<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
            user: '<circle cx="12" cy="8" r="4"/><path d="M4 21c.7-4 3.8-6 8-6s7.3 2 8 6"/>',
            gear: '<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M18.7 5.3l-2.1 2.1M7.4 16.6l-2.1 2.1"/>',
            flag: '<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
            chart: '<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
            grid: '<rect x="3.5" y="3.5" width="7" height="7" rx="2"/><rect x="13.5" y="3.5" width="7" height="7" rx="2"/><rect x="3.5" y="13.5" width="7" height="7" rx="2"/><rect x="13.5" y="13.5" width="7" height="7" rx="2"/>',
            upload: '<path d="M12 16V4M7 9l5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/>',
            trash: '<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/>',
            eye: '<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
            copy: '<rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/>',
            tag: '<path d="M3 12.5V4h8.5L21 13.5 13.5 21z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
            mic: '<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>',
            mail: '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3.5 7l8.5 6 8.5-6"/>',
            ext: '<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
            mountain: '<path d="M2.5 20L9 8l4 7 2.5-4 6 9z"/>',
            sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8"/>',
            moon: '<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
            ticket: '<path d="M3 8a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2a2 2 0 0 0 0-4z"/><path d="M14 6v12" stroke-dasharray="2 3"/>',
            shield: '<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
            dots: '<circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/>',
            shuffle:
                '<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
        };

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = {
            sunset: '<circle cx="270" cy="150" r="46" fill="#fff" opacity=".85"/><path d="M0 190c60-30 110-14 170-4s150-34 230-8v122H0z" fill="#000" opacity=".16"/><path d="M0 230c80-26 140-8 210-2s130-20 190-6v78H0z" fill="#000" opacity=".26"/><g fill="#000" opacity=".3"><rect x="60" y="214" width="14" height="22"/><rect x="80" y="206" width="12" height="30"/><rect x="250" y="220" width="16" height="20"/></g>',
            hills: '<circle cx="310" cy="70" r="30" fill="#fff" opacity=".6"/><path d="M-10 240L100 90l70 100 60-70 190 140z" fill="#fff" opacity=".28"/><path d="M-10 270L70 160l60 70 70-90 120 140z" fill="#000" opacity=".2"/><path d="M60 280c60-30 40-60 100-80" stroke="#fff" stroke-width="5" fill="none" stroke-dasharray="8 10" opacity=".7"/><circle cx="162" cy="198" r="7" fill="#fff"/>',
            forest: '<g fill="#000" opacity=".22"><path d="M40 300l30-130 30 130zM110 300l34-160 34 160zM190 300l28-120 28 120zM260 300l36-170 36 170z"/></g><g fill="#fff" opacity=".22"><path d="M10 300l26-100 26 100zM330 300l24-90 24 90z"/></g><circle cx="330" cy="60" r="26" fill="#fff" opacity=".55"/>',
            desert: '<circle cx="90" cy="90" r="34" fill="#fff" opacity=".7"/><path d="M-10 250c80-70 150-30 220-10s140-40 200-10v80H-10z" fill="#000" opacity=".18"/><path d="M-10 290c90-40 160-10 240 0s120-20 180 0v30H-10z" fill="#000" opacity=".3"/><path d="M230 250v-70c0-30 50-30 50 0v70z" fill="#000" opacity=".25"/>',
            night: '<g fill="#fff"><circle cx="60" cy="50" r="2"/><circle cx="140" cy="90" r="3"/><circle cx="250" cy="40" r="2"/><circle cx="330" cy="100" r="2.5"/><circle cx="200" cy="60" r="1.5"/><circle cx="90" cy="130" r="1.5"/></g><circle cx="300" cy="60" r="22" fill="#fff" opacity=".85"/><path d="M-10 260c90-50 190-20 260-10s110-20 160 0v60H-10z" fill="#000" opacity=".4"/><path d="M120 250l16-34 16 34z" fill="#ffb347"/>',
            ruins: '<g fill="#fff" opacity=".42"><rect x="50" y="110" width="26" height="150"/><rect x="110" y="110" width="26" height="150"/><rect x="170" y="110" width="26" height="150"/><rect x="230" y="110" width="26" height="150"/><rect x="290" y="110" width="26" height="150"/></g><g fill="#fff" opacity=".6"><rect x="40" y="96" width="46" height="14" rx="3"/><rect x="100" y="96" width="46" height="14" rx="3"/><rect x="160" y="96" width="46" height="14" rx="3"/><rect x="220" y="96" width="46" height="14" rx="3"/><rect x="280" y="96" width="46" height="14" rx="3"/></g><rect x="0" y="260" width="400" height="40" fill="#000" opacity=".22"/>',
            city: '<g fill="#000" opacity=".22"><rect x="20" y="150" width="46" height="150"/><rect x="74" y="110" width="40" height="190"/><rect x="122" y="170" width="52" height="130"/><rect x="182" y="90" width="38" height="210"/><rect x="228" y="140" width="56" height="160"/><rect x="292" y="120" width="44" height="180"/><rect x="344" y="180" width="50" height="120"/></g><g fill="#fff" opacity=".5"><rect x="30" y="170" width="8" height="8"/><rect x="48" y="196" width="8" height="8"/><rect x="84" y="140" width="8" height="8"/><rect x="190" y="120" width="8" height="8"/><rect x="238" y="170" width="8" height="8"/><rect x="302" y="150" width="8" height="8"/></g><circle cx="320" cy="60" r="24" fill="#fff" opacity=".6"/>',
            table: '<circle cx="140" cy="150" r="82" fill="#fff" opacity=".55"/><circle cx="140" cy="150" r="58" fill="#000" opacity=".12"/><circle cx="118" cy="140" r="14" fill="#fff" opacity=".6"/><circle cx="160" cy="162" r="18" fill="#fff" opacity=".45"/><circle cx="290" cy="100" r="46" fill="#fff" opacity=".5"/><circle cx="290" cy="100" r="28" fill="#000" opacity=".13"/><circle cx="300" cy="230" r="38" fill="#fff" opacity=".4"/><rect x="236" y="196" width="10" height="80" rx="5" fill="#fff" opacity=".6" transform="rotate(20 241 236)"/>',
            cafe: '<ellipse cx="140" cy="200" rx="70" ry="14" fill="#000" opacity=".15"/><path d="M80 130h120v50a60 60 0 0 1-120 0z" fill="#fff" opacity=".75"/><path d="M200 146h22a18 18 0 0 1 0 36h-26" stroke="#fff" stroke-width="10" fill="none" opacity=".7"/><path d="M110 108c-10-18 10-24 0-42M150 108c-10-18 10-24 0-42M180 108c-10-18 10-24 0-42" stroke="#fff" stroke-width="5" fill="none" opacity=".6" stroke-linecap="round"/><circle cx="310" cy="210" r="46" fill="#fff" opacity=".35"/>',
            bowl: '<g fill="#fff" opacity=".8"><rect x="230" y="70" width="26" height="70" rx="13"/><rect x="270" y="90" width="26" height="70" rx="13"/><rect x="310" y="70" width="26" height="70" rx="13"/><rect x="250" y="120" width="26" height="70" rx="13"/><rect x="290" y="120" width="26" height="70" rx="13"/></g><circle cx="120" cy="190" r="56" fill="#000" opacity=".4"/><g fill="#fff" opacity=".6"><circle cx="106" cy="170" r="6"/><circle cx="126" cy="166" r="6"/><circle cx="116" cy="184" r="6"/></g><path d="M0 260h400" stroke="#fff" stroke-width="6" opacity=".4"/>',
            games: '<rect x="60" y="90" width="96" height="96" rx="20" fill="#fff" opacity=".85" transform="rotate(-12 108 138)"/><g fill="#000" opacity=".5" transform="rotate(-12 108 138)"><circle cx="86" cy="116" r="8"/><circle cx="130" cy="116" r="8"/><circle cx="108" cy="138" r="8"/><circle cx="86" cy="160" r="8"/><circle cx="130" cy="160" r="8"/></g><rect x="210" y="130" width="96" height="96" rx="20" fill="#fff" opacity=".7" transform="rotate(14 258 178)"/><g fill="#000" opacity=".45" transform="rotate(14 258 178)"><circle cx="236" cy="156" r="8"/><circle cx="280" cy="200" r="8"/></g><circle cx="320" cy="60" r="22" fill="#fff" opacity=".5"/>',
            water: '<circle cx="300" cy="70" r="32" fill="#fff" opacity=".7"/><path d="M-10 170c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v160H-10z" fill="#fff" opacity=".3"/><path d="M-10 220c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v100H-10z" fill="#000" opacity=".16"/><ellipse cx="150" cy="190" rx="44" ry="10" fill="#fff" opacity=".5"/>',
            museum: '<rect x="40" y="50" width="120" height="150" fill="#fff" opacity=".7" rx="4"/><rect x="52" y="62" width="96" height="126" fill="#000" opacity=".2"/><circle cx="100" cy="110" r="26" fill="#fff" opacity=".5"/><rect x="200" y="70" width="150" height="100" fill="#fff" opacity=".6" rx="4"/><rect x="212" y="82" width="126" height="76" fill="#000" opacity=".18"/><rect x="0" y="250" width="400" height="50" fill="#000" opacity=".2"/>',
            friends:
                '<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
            market: '<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
            picnic: '<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
            castle: '<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
        };

        unsplashUrl = (id, width) =>
            `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = (id) => people[id] || { id, name: id, c: 0 };

        renderAvatar = (member, className = '', extra = '') =>
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id === 'me' && typeof pageState !== 'undefined' && pageState.me && pageState.me.avatar ? `<img src="${escapeHtml(pageState.me.avatar)}" alt="">` : initials(member.name)}</span>`;

        renderAvatarStack = (list, className = '', maximumVisible = 6) =>
            `<span class="stack ${className}">${list
                .slice(0, maximumVisible)
                .map((member, index) => renderAvatar(member, '', `style="--i:${index}"`))
                .join(
                    ''
                )}${list.length > maximumVisible ? `<span class="av sm c2" style="margin-left:-9px">+${list.length - maximumVisible}</span>` : ''}</span>`;

        createMemberRecord = (person2, options = {}) => ({
            id: person2.id,
            name: person2.name,
            c: person2.c,
            prefs: false,
            voted: false,
            joined: true,
                ...options
        });

        findAlbum = (id) => albums.find((album) => album.id === id);

        brand = (route = '') =>
            `<a class="brand" href="/"><span class="mark"><i></i><i></i><i></i></span>Gather</a>`;

        polaroid = (key, caption, options = {}) =>
            `<div class="polaroid ${options.cls || ''}" style="${options.style || ''}">${photo(key, { w: options.w || 500 })}<span class="cp">${caption}</span></div>`;

    }

    function configureAlbumMetadata() {

            /* ================= AFTER THE PLAN: archive, gallery, profile, subscription ================= */
        albumTypeLabels = {
            restaurant: 'Food',
            activity: 'Activity',
            tourism: 'Trip',
            other: 'Other'
        };

        albumMembers = (album) => album.members.map((id) => person(id));
    }

    function configureArchiveFeatures() {

            /* ---------- ARCHIVE (light timeline) ---------- */
        pageViews.archive = renderArchivePage;

        actionHandlers.afilter = filterArchive;
    }

    async function configurePageRendering() {

        renderPage = () => {
            const selected = requestedRoom ? albums.find(album => String(album.roomId) === requestedRoom) :
                requestedAlbum ? albums.find(album => album.id === requestedAlbum) : albums[0];
            
            content.innerHTML = pageViews[pageMode](selected?.id);
            content.classList.add('memoryContent');
            
            decorate();
        };

        document.addEventListener('click', handleMemoryActionClick);

        document.addEventListener('keydown', (event) => {
            if (event.key === 'Escape') closeModal();
            const dialog = document.querySelector('.modal');
            if (event.key === 'Tab' && dialog) {
                const nodes = [
                    ...dialog.querySelectorAll(
                            'button:not(:disabled),input,textarea,select,a[href]'
                        )
                    ],
                    first = nodes[0],
                    last = nodes.at(-1);
                if (event.shiftKey && document.activeElement === first) {
                    event.preventDefault();
                    last?.focus();
                } else if (!event.shiftKey && document.activeElement === last) {
                    event.preventDefault();
                    first?.focus();
                }
            }
        });

        renderPage();

        await loadNavbar();
    }

    async function handleMemoryActionClick(event) {
        const button = event.target.closest('[data-act]');
        if (!button || button.disabled) return;
        const handleAction = actionHandlers[button.dataset.act];
        if (!handleAction) return;
        try {
            await handleAction(button, event);
            decorate();
        } catch (error) {
            console.error(error);
            showToast('That change could not be saved');
        }
    }

    initializePage();
})();
