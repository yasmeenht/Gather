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
        iconPaths = window.GatherArt.iconPaths;

        icon = (iconName, className = '') =>
            `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;
    }

    function configurePhotoCatalog() {

            /* ---------- photography ---------- */
            /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = window.GatherArt.fallbackArtwork;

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
