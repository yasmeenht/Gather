/* After-plan pages use original GatherFinal views and temporary photo previews. */
(() => {
    'use strict';
    const pageMode = 'gallery';
    const scriptURL = document.currentScript.src;
    const params = new URLSearchParams(location.search);
    const requestedAlbum = params.get('archive') || params.get('id') || params.get('room');
    const content = document.querySelector('#app');
    let projectData, people, albums, renderPage;
    let saveChanges;
    const pageViews = {},
        actionHandlers = {},
        pageInitializers = {};
    const pageState = { me: {}, savedPlaces: [] };
    const revealObserver = { observe: (node) => node.classList.add('vis') };
    let saveTimer,
        returnFocus;
  // All edits exist only in this page preview.
    const repository = {
        async json(relative) {
            const response = await fetch(new URL(relative, scriptURL), {
                headers: { Accept: 'application/json' }
            });
            if (!response.ok) throw Error('Request failed (' + response.status + ')');
            return response.json();
        }
    };
    window.GatherMemoriesRepository = repository;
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
    function readImage(file) {
        return new Promise((resolve, reject) => {
            const reader = new FileReader();
            reader.onload = () => resolve(reader.result);
            reader.onerror = () => reject(reader.error);
            reader.readAsDataURL(file);
        });
    }
    async function loadNavbar() {
        const navbar = document.createElement('div');
        navbar.className = 'nav';
        navbar.innerHTML =
            '<div class="bar"><a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
        navbar.querySelectorAll('.nav-links a').forEach((link) => {
            const text = link.textContent.trim();
            const active =
                text ===
                (pageMode === 'archive' || pageMode === 'gallery'
                    ? 'Archive'
                    : pageMode === 'profile' || pageMode === 'subscription'
                      ? 'Profile'
                      : '');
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
            if (pageState.me.avatar) profile.innerHTML = '<img src="' + pageState.me.avatar + '" alt="">';
        }
        document.querySelector('#dashboardNavbar').replaceChildren(navbar);
    }

    async function initializePage() {
        try {
            ([roomsData, archiveData, profileData] = await Promise.all([
                repository.json('../../rooms.json'),
                repository.json('../../archive.json'),
                repository.json('../../profile.json')
            ]));
            projectData = window.GatherRoomStore.merge(roomsData);
            people = projectData.people;
            for (const room of projectData.rooms) {
                for (const member of room.members || []) people[member.id] ||= member;
            }
            saved = null;
            pageState.me = structuredClone(profileData.profile);
            pageState.savedPlaces = profileData.savedPlaces;
            map = new Map(
                (saved?.albums || archiveData.albums).map((album) => [album.id, album])
            );
            for (const room of projectData.rooms.filter((room) => room.stage === 'done')) {
                const id = room.archive?.id || 'a-' + room.id;
                if (map.has(id)) continue;
                const date = new Date(room.completedAt || Date.now());
                const text = new Intl.DateTimeFormat('en-GB', {
                    day: 'numeric',
                    month: 'short',
                    year: 'numeric'
                }).format(date);
                map.set(id, {
                    id,
                    name: room.name,
                    type: room.type,
                    place: room.finalPlan?.name || room.archive?.place || room.name,
                    location: room.finalPlan?.area || room.area,
                    date: text,
                    mon: new Intl.DateTimeFormat('en-GB', {
                        month: 'short',
                        year: 'numeric'
                    }).format(date),
                    ph:
                        room.recommendations?.[room.winner ?? 0]?.ph ||
                        projectData.types[room.type]?.ph ||
                        'friends1',
                    members: room.members.filter(member => member.joined !== false).map((member) => member.id),
                    note: 'A completed Gather, ready for your memories.',
                    photos: [
                        {id:'example-place',k:projectData.types[room.type]?.ph || 'friends1',cap:'We made it',people:[],by:'me',loc:room.area,lay:'ls'},
                        {id:'example-friends',k:'friends1',cap:'The whole crew',people:['Lina Haddad','Omar Khalil'],by:'omar',loc:room.area,lay:'t'}
                    ]
                });
            }
            albums = [...map.values()].sort((album, secondItem) => new Date(secondItem.date) - new Date(album.date));

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
            configureAlbumMetadata();
            configureArchiveFeatures();
            configurePhotoInputs();
            configurePhotoComposer();
            configureLightbox();
            configureGalleryStudio();
            registerGalleryDragEvents();
            configureProfileFeatures();
            configureSubscriptionFeatures();
            configureBrowserPersistence();
            await configurePageRendering();
        } catch (error) {
            console.error(error);
            content.innerHTML =
                '<div class="page wrap"><h2>Gather</h2><p class="mt16" role="alert">We couldn’t load this page. Please open this prototype through a local web server.</p><button class="btn mt24" onclick="location.reload()">Try again</button></div>';
        }
    }
    // Page-local values are assigned by startup sections in their original order.
    let roomsData, archiveData, profileData, saved;
    let map, queryElement, queryElements, escapeHtml;
    let initials, clamp, getPageContent, iconPaths;
    let icon, photoCatalog, fallbackArtwork, unsplashUrl;
    let person, renderAvatar, renderAvatarStack, createMemberRecord;
    let findAlbum, brand, polaroid, albumTypeLabels;
    let albumMembers, inputHandlers, currentUserName, loadImageFiles;
    let photoAspectRatio, isDarkColor, renderPhotoComposer, refreshPhotoComposer;
    let lightboxState, galleryThemes, galleryBackgrounds, galleryAccentColors;
    let galleryTextures, galleryFrames, galleryLayouts, defaultPhotoRotations;
    let defaultPhotoSizes, layoutIcons, galleryDecorations, createGalleryTheme;
    let getGallerySettings, getCurrentAlbum, getSelectedPhoto, renderGalleryDock;
    let openGalleryLightbox, addGalleryImageFiles, taggedPhotos, renderProfileTab;
    let addProfileImageFiles, renderSharingDialog, refreshSharingDialog, originalRefresh;
    let saveProfile;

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

    function navigateToPage(route) {
        window.GatherMotion.navigate(destination('#/' + route));
    }

    function showToast(message) {
        document.querySelector('.toast')?.remove();
        const node = document.createElement('div');
        node.className = 'toast';
        node.role = 'status';
        node.textContent = message;
        document.body.append(node);
        setTimeout(() => node.remove(), 3000);
        saveChanges?.();
    }

    function openModal(markup) {
        closeModal();
        returnFocus = document.activeElement;
        const node = document.createElement('div');
        node.className = 'scrim';
        node.innerHTML =
            '<div class="modal" role="dialog" aria-modal="true">' + markup + '</div>';
        document.body.append(node);
        document.body.style.overflow = 'hidden';
        node.addEventListener('click', (event) => {
            if (event.target === node) closeModal();
        });
        node.querySelector('input,textarea,button,a')?.focus();
        return node;
    }

    function refreshPage() {
        renderPage();
        saveChanges?.();
    }

    function footer() {
        return `<footer class="big"><div class="wrap"><div class="row sp w g24"><div><div class="brand" style="font-size:30px">${'<span class="mark"><i></i><i></i><i></i></span>'}Gather</div><p style="max-width:32ch;opacity:.7;margin-top:12px">Good places are better together. Made for people who’d rather show up than scroll.</p></div>
   <div class="row g24 w"><a href="#/">Home</a><a href="#/town">New to town</a><a href="#/pricing">Pricing</a><a href="#/login">Log in</a><a href="#/admin">Admin</a></div></div>
   <div class="wm">gather</div><p class="xs" style="opacity:.5;margin-top:20px">© 2026 Gather · a graduation project · Amman, Jordan</p></div></footer>`;
    }

    function renderPricingPage() {
        return `<div class="page flush">
 <section class="sec" style="padding:150px 0 70px;background:linear-gradient(180deg,var(--lil) 0,var(--fog) 100%)"><div class="wide"><div class="cap" style="color:var(--cob)">Subscription</div><h1 class="rv mt16" style="max-width:9ch">Two Gathers on us.</h1><p class="rv mt24" style="--i:1;font-size:1.25rem;max-width:40ch">Create two Gathers free — full flow, no limits on friends. After that, a Gather subscription keeps your plans going.</p>
  <div class="tryrow mt32" style="max-width:520px"><div class="try used rv z"><div class="cap">Try 1</div><b class="d" style="font-size:2.2rem;display:block;margin:8px 0">Friday Dinner Club</b><span class="sm">Used</span></div><div class="try left rv z" style="--i:1"><div class="cap">Try 2</div><b class="d" style="font-size:2.2rem;display:block;margin:8px 0">Yours to plan</b><span class="sm b">1 free try left</span></div></div></div></section>
 <section class="sec" style="padding:30px 0 100px"><div class="wide"><div class="grid g2" style="gap:30px;align-items:stretch">
  <div class="plan rv l"><span class="chip mint" style="width:max-content">Starter</span><h3 style="font-size:2.4rem">Free</h3><p class="mut">Try the whole product.</p><b class="d" style="font-size:3.6rem">2 Gathers</b><ul><li>Unlimited friends per Gather</li><li>Availability, budget, taste — all preferences</li><li>Top 3 matches + group voting</li><li>Final plan & Meet Online</li><li>Shared gallery & archive</li></ul><a class="btn k blk" href="#/register" style="margin-top:auto">Start free</a></div>
  <div class="plan hot rv r"><span class="chip but" style="width:max-content">Gather Plus</span><h3 style="font-size:2.4rem">Subscription</h3><p style="opacity:.85">For people who plan all the time.</p><b class="d" style="font-size:3.6rem">Price <span style="opacity:.6">— to be announced</span></b><ul><li>Unlimited Gathers</li><li>Everything in Free</li><li>Priority recommendations</li><li>Bigger shared galleries</li><li>Early access to new features</li></ul><button class="btn y blk" data-act="notify" style="margin-top:auto">Notify me when it launches</button></div></div>
  <p class="center mut mt32 sm">Final subscription pricing hasn’t been set. This page is a placeholder for the prototype.</p></div></section>
 ${footer()}</div>`;
    }

    function saveSubscriptionInterest() {
        showToast('You’re on the list (prototype)', 'mail');
    }

            /* ---------- ARCHIVE (light timeline) ---------- */
    function renderArchivePage() {
        const filterName = pageState.afilter || 'all';
        const list = albums.filter((album) => filterName === 'all' || album.type === filterName);
        const photoCount = albums.reduce((count, album) => count + album.photos.length, 0);
        let lastMon = '';
        const items = list
            .map((album, index) => {
            let monthLabel;
            if (album.mon !== lastMon) {
                monthLabel = `<div class="tmon rv z"><span>${album.mon}</span></div>`;
            } else {
                monthLabel = '';
            }
            lastMon = album.mon;
            const [day, member] = album.date.split(' ');
            return `${monthLabel}<div class="tit ${index % 2 ? 'alt' : ''}"><span class="node"></span>
     <div class="side rv ${index % 2 ? 'r' : 'l'}"><div class="bigdate">${day}<span style="color:var(--cob)"> ${member}</span></div><div class="cap mut mt8">${album.date.split(' ')[2]} · ${albumTypeLabels[album.type]}</div><div class="row g8 mt16">${renderAvatarStack(albumMembers(album), 'sm')}<span class="sm mut">${album.members.length} people</span></div></div>
     <a class="cardx rv ${index % 2 ? 'l' : 'r'}" style="--r:${[-1.5, 1.2, -0.8, 1.6, -1.2][index % 5]}deg" href="#/gallery/${album.id}">${photo(album.ph, { cls: 'zoom', w: 900, inner: `<span class="chip sm ov" style="left:14px;top:14px;background:var(--but)">${icon('pin')}${escapeHtml(album.location)}</span>` })}
      <div class="bd"><h3 style="font-size:1.8rem">${escapeHtml(album.name)}</h3><p class="sm mut mt8">${escapeHtml(album.place)}</p><p class="hand mt8" style="font-size:1.5rem;color:var(--cob-d)">“${escapeHtml(album.note)}”</p>
       <div class="row sp mt16"><div class="memstrip">${album.photos
                .slice(0, 4)
                .map(
   (photoRecord, key) =>
       `<div class="m" style="--r:${[-6, 4, -3, 6][key]}deg">${renderPhotoImage(photoRecord, { w: 160 })}</div>`
)
           .join(
   ''
)}</div><span class="btn s">${icon('camera')}${album.photos.length} memories ${icon('arrow')}</span></div></div></a></div>`;
        })
       .join('');
        return `<div class="page" style="padding-top:120px;background:linear-gradient(180deg,var(--but) 0,var(--but) 330px,var(--fog) 330px)"><div class="wide" style="position:relative">
   <div class="deco px fl hide-s" data-d="16" style="position:absolute;right:4%;top:-10px;width:170px;rotate:7deg;z-index:3">${polaroid('lanterns', 'golden hour', { w: 300 })}</div>
   <div class="deco px fl hide-s" data-d="-12" style="position:absolute;right:17%;top:60px;width:140px;rotate:-6deg;--i:2;z-index:2">${polaroid('castle', 'top tower', { w: 260 })}</div>
   <div class="cap rv" style="color:var(--ink);opacity:.7">Archive</div><h1 class="rv" style="--i:1;margin-top:10px;font-size:clamp(3rem,8vw,7rem)">Every plan, kept.</h1><p class="rv mt16" style="--i:2;font-size:1.2rem;max-width:40ch">All the Gathers that actually happened — with the photos to prove it.</p>
   <div class="row g16 w mt24 rv" style="--i:3"><span class="chip ink">${albums.length} Gathers</span><span class="chip">${photoCount} memories</span><span class="chip">${new Set(albums.flatMap((album) => album.members)).size} friends</span></div>
   <div class="filters mt48">${[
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
   <div class="tline mt24">${items || '<p class="center mut">Nothing here yet.</p>'}</div></div></div>`;
    }

    function filterArchive(button) {
        pageState.afilter = button.dataset.k;
        refreshPage();
    }

    function chooseImageFiles(onFilesChosen, multi = true) {
        const index = document.createElement('input');
        index.type = 'file';
        index.accept = 'image/*';
        index.multiple = multi;
        // Attach the picker until selection completes so browser previews can access it reliably.
        index.hidden = true;
        document.body.append(index);
        index.onchange = async () => {
            try { if (index.files.length) await onFilesChosen(index.files); }
            catch (error) { console.error(error); showToast('Those photos could not be loaded'); }
            finally { index.remove(); }
        };
        index.addEventListener('cancel', () => index.remove(), {once:true});
        index.click();
    }

    function renderPhotoImage(photoRecord, options = {}) {
        if (photoRecord.src) {
            return `<div class="ph ${options.cls || ''}" style="${options.style || ''}"><img class="ok" src="${photoRecord.src}" alt="${escapeHtml(photoRecord.cap || '')}" loading="lazy"></div>`;
        } else {
            return photo(photoRecord.k, options);
        }
    }

            /* composer modal (used by gallery + profile) */
    function openPhotoComposer(options) {
        pageState.cmp = options;
        openModal(renderPhotoComposer());
    }

    function renderComposerPeople() {
        return pageState.cmp.items.map((item, index) => '<fieldset class="field mt16"><legend>Tag people · photo ' + (index + 1) + '</legend><div class="row g8 w">' + Object.values(people).filter(person => person.id !== 'me' && (findAlbum(pageState.cmp.albumId || pageState.cmp.share)?.members || []).includes(person.id)).map(person => '<label class="chip line"><input type="checkbox" data-tag-photo="' + index + '" value="' + escapeHtml(person.name) + '" ' + ((item.people || []).includes(person.name) ? 'checked' : '') + '> ' + escapeHtml(person.name) + '</label>').join('') + '</div></fieldset>').join('');
    }
    document.addEventListener('change', event => {
        const input = event.target.closest('[data-tag-photo]');
        if (!input) return;
        pageState.cmp.items[Number(input.dataset.tagPhoto)].people = [...document.querySelectorAll('[data-tag-photo="' + input.dataset.tagPhoto + '"]:checked')].map(box => box.value);
    });
    function handleCmpcap(target) {
        pageState.cmp.items[Number(target.dataset.i)].cap = target.value;
    }

    function handleCmpshare(target) {
        pageState.cmp.share = target.value;
        pageState.cmp.items.forEach(item => { item.people = []; });
        refreshPhotoComposer();
    }

    function removeComposerPhoto(button) {
        pageState.cmp.items.splice(Number(button.dataset.i), 1);
        pageState.cmp.items.length ? refreshPhotoComposer() : closeModal();
    }

    function chooseMoreComposerPhotos() {
        return chooseImageFiles(async (files) => {
            (await loadImageFiles(files)).forEach((imageItem) => pageState.cmp.items.push({ ...imageItem, cap: imageItem.name }));
            refreshPhotoComposer();
        });
    }

    function finishPhotoComposer() {
        const options = pageState.cmp;
        closeModal();
        options.done(options.items, options.share);
    }

    function openLightbox(items, index, context = {}) {
        closeLightbox(true);
        lightboxState = { items, i: index, ctx: context };
        const element = document.createElement('div');
        element.className = 'lb';
        element.id = 'lb';
        element.innerHTML = `<div class="lbbg"></div><button class="chip lbx" data-act="lbclose" aria-label="Close">${icon('x')}</button><button class="lbnav prev" data-act="lbnav" data-d="-1" aria-label="Previous">${icon('back')}</button><button class="lbnav next" data-act="lbnav" data-d="1" aria-label="Next">${icon('arrow')}</button><div class="lbst"></div><div class="lbth">${items.map((photoRecord, key) => `<button data-act="lbgo" data-i="${key}" aria-label="Photo ${key + 1}">${renderPhotoImage(photoRecord, { w: 120 })}</button>`).join('')}</div>`;
        document.body.appendChild(element);
        document.body.style.overflow = 'hidden';
        let x0 = 0;
        element.addEventListener(
            'touchstart',
            (event) => {
            x0 = event.touches[0].clientX;
        },
            { passive: true }
        );
        element.addEventListener('touchend', (event) => {
            const horizontalDistance = event.changedTouches[0].clientX - x0;
            if (Math.abs(horizontalDistance) > 60) actionHandlers.lbnav({ dataset: { d: horizontalDistance < 0 ? 1 : -1 } });
        });
        renderLightboxPhoto(0);
    }

    function renderLightboxPhoto(direction) {
        const { items, i: index, ctx: context } = lightboxState,
            photoRecord = items[index],
            element = queryElement('#lb');
        const photoDetails = photoCatalog[photoRecord.k] || photoCatalog.hike1;
        queryElement('.lbbg', element).style.backgroundImage = photoRecord.src
            ? `url(${photoRecord.src})`
            : `linear-gradient(135deg,${photoDetails[2]},${photoDetails[3]})`;
        queryElement('.lbst', element).innerHTML =
            `<figure class="lbf ${direction < 0 ? 'l' : direction > 0 ? 'r' : ''}" style="--ar:${photoAspectRatio(photoRecord)};--r:${[-1.5, 1.2, -0.8][index % 3]}deg"><div class="lbimg">${renderPhotoImage(photoRecord, { w: 1400 })}</div><input class="lbcap" data-in="lbcap" value="${escapeHtml(photoRecord.cap || '')}" placeholder="Add a caption…" maxlength="60" aria-label="Caption"></figure>
  <div class="lbmeta">${photoRecord.loc ? `<span class="chip sm lil">${icon('pin')}${escapeHtml(photoRecord.loc)}</span>` : ''}${photoRecord.date ? `<span class="chip sm">${icon('cal')}${escapeHtml(photoRecord.date)}</span>` : ''}${(photoRecord.people || []).map((count) => `<span class="chip sm but">${escapeHtml(count)}</span>`).join('')}<button class="lbheart ${photoRecord.liked ? 'on' : ''}" data-act="lbheart" aria-label="Like">${icon('heart')}</button>${context.actions ? context.actions(photoRecord) : ''}<span class="chip sm ink">${index + 1} / ${items.length}</span></div>`;
        queryElements('.lbth button', element).forEach((secondItem, key) => {
            secondItem.classList.toggle('on', key === index);
            if (key === index) secondItem.scrollIntoView({ inline: 'center', block: 'nearest' });
        });
    }

    function closeLightbox(silent) {
        const element = queryElement('#lb');
        if (!element) return;
        element.remove();
        document.body.style.overflow = '';
        const color = lightboxState && lightboxState.ctx;
        lightboxState = null;
        if (!silent && color && color.onClose) color.onClose();
    }

    function handleLbcap(target) {
        lightboxState.items[lightboxState.i].cap = target.value;
    }

    function closeLightboxFromButton() {
        return closeLightbox();
    }

    function navigateLightboxFromButton(button) {
        if (!lightboxState) return;
        const day = Number(button.dataset.d),
            count = lightboxState.items.length;
        lightboxState.i = (lightboxState.i + day + count) % count;
        renderLightboxPhoto(day);
    }

    function selectLightboxThumbnail(button) {
        const key = Number(button.dataset.i);
        if (key === lightboxState.i) return;
        let day;
        if (key > lightboxState.i) {
            day = 1;
        } else {
            day = -1;
        }
        lightboxState.i = key;
        renderLightboxPhoto(day);
    }

    function togglePhotoLike(button) {
        const photoRecord = lightboxState.items[lightboxState.i];
        photoRecord.liked = !photoRecord.liked;
        button.classList.toggle('on', photoRecord.liked);
        if (photoRecord.liked) {
            const bounds = button.getBoundingClientRect();
            for (let key = 0; key < 7; key++) {
                const heartElement = document.createElement('span');
                heartElement.className = 'fh';
                heartElement.textContent = ['❤️', '💛', '💙', '✨'][key % 4];
                heartElement.style.left = bounds.left + bounds.width / 2 - 10 + 'px';
                heartElement.style.top = bounds.top + 'px';
                heartElement.style.setProperty('--dx', Math.random() * 120 - 60 + 'px');
                heartElement.style.animationDelay = key * 70 + 'ms';
                document.body.appendChild(heartElement);
                setTimeout(() => heartElement.remove(), 1700);
            }
        }
    }

    function applyGalleryAppearance(album) {
        const gallerySettings = getGallerySettings(album),
            galleryPage = queryElement('#gpage'),
            galleryWall = queryElement('#gwall');
        if (!galleryPage) return;
        galleryPage.style.setProperty('--gb', gallerySettings.bg);
        galleryPage.style.setProperty('--gi', isDarkColor(gallerySettings.bg) ? '#fff' : '#0E1630');
        galleryPage.style.setProperty('--ga', gallerySettings.acc);
        galleryPage.className =
            galleryPage.className
                .replace(/\b(tx|d)-\S+/g, '')
                .replace(/\s+/g, ' ')
                .trim() +
            ' tx-' +
            gallerySettings.tex +
            Object.keys(gallerySettings.deco)
                .filter((key) => gallerySettings.deco[key])
                .map((key) => ' d-' + key)
                .join('');
        galleryWall.className =
            'gwall L-' +
            gallerySettings.layout +
            ' fr-' +
            (gallerySettings.layout === 'polaroid' ? 'pola' : gallerySettings.layout === 'collage' ? 'bare' : gallerySettings.frame) +
            (galleryWall.classList.contains('anim') ? ' anim' : '');
    }

    function renderGalleryItems(album) {
        const filterName = pageState.gfilter || 'all',
            result = [];
        const ps = album.photos.filter((photoRecord) => filterName === 'all' || (photoRecord.people || []).includes(filterName));
        ps.forEach((photoRecord, index) => {
            const photoIndex = album.photos.indexOf(photoRecord);
            photoRecord.id = photoRecord.id || 'g' + photoIndex + Date.now();
            result.push(
                `<figure class="gi sz-${photoRecord.sz || defaultPhotoSizes[photoIndex % 8]} look-${photoRecord.look || 'none'} ${pageState.gsel === photoRecord.id ? 'sel' : ''}" data-id="${photoRecord.id}" data-act="gtile" draggable="true" style="--r:${photoRecord.rot ?? defaultPhotoRotations[photoIndex % 8]}deg;--ar:${photoAspectRatio(photoRecord)};--n:${index}"><div class="gimg">${renderPhotoImage(photoRecord, { w: 800 })}</div><figcaption class="gcap">${escapeHtml(photoRecord.cap)}</figcaption><span class="tape" style="--r:${photoIndex % 2 ? 5 : -6}deg"></span><span class="pin"></span><button class="gxp" data-act="gexp" aria-label="Open photo">${icon('eye')}</button>${
                    (photoRecord.people || []).length
                        ? `<div class="ptag">${photoRecord.people
                            .slice(0, 3)
                            .map((count) => `<span>${escapeHtml(count.split(' ')[0])}</span>`)
                            .join('')}</div>`
                        : ''
                }</figure>`
            );
            if (index === 1)
                result.push(
                    `<div class="gx sticky ${['', 'mint', 'lil', 'coral'][album.id.length % 4]}" style="--r:-4deg;--n:${index}"><span class="tape" style="left:calc(50% - 39px);top:-12px"></span><span class="sn">“${escapeHtml(album.note)}”</span></div>`
                );
            if (index === 3)
                result.push(
                    `<div class="gx tkt" style="--r:3deg;--n:${index}"><div class="row sp"><span class="cap" style="opacity:.8;font-size:10px">Admit all friends</span>${icon('ticket')}</div><b class="d" style="font-size:1.5rem;display:block;margin-top:6px;line-height:1">${escapeHtml(album.place)}</b><div class="xs" style="opacity:.85;margin-top:6px">${escapeHtml(album.date)} · ${escapeHtml(album.location)}</div></div>`
                );
        });
        return (
            result.join('') ||
            `<div class="gempty" data-act="gadd">${icon('upload')}<h3 style="margin-top:10px">${filterName === 'all' ? 'Add your first photos' : 'No photos with them yet'}</h3><p class="mt8">${filterName === 'all' ? 'Tap here or drop pictures anywhere on the page.' : 'Tag people when you add memories.'}</p></div>`
        );
    }

            // Measure positions before and after reordering, then animate their difference.
    // The existing timing and transforms keep the gallery motion unchanged.
    function animateGalleryReorder(updateGalleryMarkup) {
        const galleryWall = document.querySelector('#gwall');
        const previousBounds = new Map();
        for (const photoElement of galleryWall.querySelectorAll('.gi')) {
            previousBounds.set(photoElement.dataset.id, photoElement.getBoundingClientRect());
        }
        updateGalleryMarkup();
        for (const photoElement of galleryWall.querySelectorAll('.gi')) {
            const oldBounds = previousBounds.get(photoElement.dataset.id);
            if (!oldBounds) continue;
            const newBounds = photoElement.getBoundingClientRect();
            const horizontalDistance = oldBounds.left - newBounds.left;
            const verticalDistance = oldBounds.top - newBounds.top;
            if (Math.abs(horizontalDistance) + Math.abs(verticalDistance) <= 2) continue;
            // Start at the old visual position and finish at the new layout position.
            photoElement.animate([
                { translate: horizontalDistance + 'px ' + verticalDistance + 'px' },
                { translate: '0 0' }
            ], { duration: 650, easing: 'cubic-bezier(.2,.8,.2,1)' });
        }
    }

    function refreshGallery(album, mode) {
        const galleryWall = document.querySelector('#gwall');
        if (!galleryWall) return;
        if (mode === 'anim') {
            galleryWall.classList.add('anim');
            renderGalleryWall(album, galleryWall);
            setTimeout(function () { galleryWall.classList.remove('anim'); }, 1800);
        } else if (mode === 'flip') {
            animateGalleryReorder(function () { renderGalleryWall(album, galleryWall); });
        } else {
            renderGalleryWall(album, galleryWall);
        }
    }

    function renderGalleryPanel(album) {
        const gallerySettings = getGallerySettings(album),
            target = pageState.gtab;
        if (!target) return '';
        const renderToggle = (l, key) =>
            `<div class="gsrow"><span>${l}</span><button class="sw ${gallerySettings.deco[key] ? 'on' : ''}" data-act="gdeco" data-k="${key}" aria-label="${l}"></button></div>`;
        const chips = (list, currentValue, act, disabledAttribute) =>
            `<div class="row g8 w" style="${disabledAttribute ? 'opacity:.4;pointer-events:none' : ''}">${list.map(([key, l]) => `<button class="chip pk ${currentValue === key ? 'on' : ''}" data-act="${act}" data-k="${key}">${l}</button>`).join('')}</div>`;
        if (target === 'theme')
            return `<h5>Pick a vibe</h5><div class="gths">${Object.entries(galleryThemes)
                .map(
                    ([key, item]) =>
                        `<button class="gth ${gallerySettings.theme === key ? 'on' : ''}" data-act="gtheme" data-k="${key}" style="background:${item.bg};color:${isDarkColor(item.bg) ? '#fff' : '#0E1630'}"><i style="background:${item.acc}"></i>${item.n}</button>`
                )
                            .join(
                    ''
                )}</div><p class="xs mut mt16">Themes set colors, texture, frames and decorations in one go. Fine-tune under Style and Extras.</p>`;
        if (target === 'layout')
            return `<h5>How should it hang?</h5><div class="glays">${galleryLayouts.map(([key, l]) => `<button class="glay ${gallerySettings.layout === key ? 'on' : ''}" data-act="glay" data-k="${key}">${layoutIcons[key]}${l}</button>`).join('')}</div><p class="xs mut mt16">Drag photos to reorder them, or select one and use the arrows under Photo.</p>`;
        if (target === 'style')
            return `<h5>Background</h5><div class="swts">${galleryBackgrounds.map((host) => `<button class="swt ${gallerySettings.bg.toLowerCase() === host.toLowerCase() ? 'on' : ''}" data-act="gbg" data-c="${host}" style="background:${host}" aria-label="Background ${host}"></button>`).join('')}<label class="swt" style="background:conic-gradient(#FF6A4D,#FFE17A,#8CE7C0,#3347FF,#C9C2FF,#FF6A4D);position:relative;overflow:hidden"><input type="color" data-in="gbgc" value="${gallerySettings.bg}" style="opacity:0;position:absolute;inset:0;width:100%;height:100%;cursor:pointer" aria-label="Custom background"></label></div>
  <h5>Accent</h5><div class="swts">${galleryAccentColors.map((host) => `<button class="swt ${gallerySettings.acc.toLowerCase() === host.toLowerCase() ? 'on' : ''}" data-act="gacc" data-c="${host}" style="background:${host}" aria-label="Accent ${host}"></button>`).join('')}<label class="swt" style="background:conic-gradient(#FF6A4D,#FFE17A,#8CE7C0,#3347FF,#C9C2FF,#FF6A4D);position:relative;overflow:hidden"><input type="color" data-in="gaccc" value="${gallerySettings.acc}" style="opacity:0;position:absolute;inset:0;width:100%;height:100%;cursor:pointer" aria-label="Custom accent"></label></div>
  <h5>Texture</h5>${chips(galleryTextures, gallerySettings.tex, 'gtex')}<h5>Frames ${['polaroid', 'collage'].includes(gallerySettings.layout) ? '<span style="text-transform:none;letter-spacing:0">· set by layout</span>' : ''}</h5>${chips(galleryFrames, gallerySettings.frame, 'gframe', ['polaroid', 'collage'].includes(gallerySettings.layout))}`;
        if (target === 'extras')
            return `<h5>Decorations</h5>${renderToggle('Washi tape', 'tape')}${renderToggle('Push pins', 'pins')}${renderToggle('Floating doodles', 'doodles')}${renderToggle('Sticky note & ticket stub', 'extras')}<label class="field mt16"><span>Gallery title</span><input class="in" data-in="gtitle" value="${escapeHtml(album.name)}" maxlength="40"></label><label class="field" style="margin:0"><span>Sticky note</span><input class="in" data-in="gnote" value="${escapeHtml(album.note)}" maxlength="70"></label>`;
        const photoRecord = getSelectedPhoto(album);
        if (!photoRecord) return `<p class="mut">Tap a photo in the gallery to edit it.</p>`;
        const photoIndex = album.photos.indexOf(photoRecord),
            rotation = photoRecord.rot ?? defaultPhotoRotations[photoIndex % 8];
        return `<div class="gins"><div>${renderPhotoImage(photoRecord, { w: 300 })}<div class="row g8 mt8"><button class="chip sm" data-act="gmove" data-d="-1" aria-label="Move earlier">${icon('back')}</button><button class="chip sm" data-act="gmove" data-d="1" aria-label="Move later">${icon('arrow')}</button></div></div><div><label class="field" style="margin-bottom:10px"><span>Caption</span><input class="in" data-in="gcap" value="${escapeHtml(photoRecord.cap)}" maxlength="60"></label><label class="field" style="margin-bottom:0"><span>Where</span><input class="in" data-in="gloc" value="${escapeHtml(photoRecord.loc || '')}"></label></div></div>
  <h5>Tilt · ${rotation}°</h5><input type="range" class="rg" min="-14" max="14" value="${rotation}" data-in="grot" aria-label="Tilt">
  <h5>Size</h5>${chips(
[
  ['s', 'Small'],
  ['m', 'Medium'],
  ['l', 'Large']
],
photoRecord.sz || defaultPhotoSizes[photoIndex % 8],
'gsz'
)}<h5>Look</h5>${chips(
[
  ['none', 'Natural'],
  ['warm', 'Warm'],
  ['fade', 'Faded'],
  ['bw', 'Black & white'],
  ['pop', 'Pop']
],
photoRecord.look || 'none',
'glook'
)}
  <div class="row g8 mt24"><button class="btn s w" data-act="gexp">${icon('eye')}Open</button><button class="btn s ghost" data-act="gdel">${icon('trash')}Remove</button></div>`;
    }

    function refreshGalleryControls(album) {
        const element = queryElement('#gdock'),
            width = queryElement('#gpanelw');
        if (!element) return;
        element.innerHTML = renderGalleryDock();
        const old = queryElement('.gpanel', width),
            previousScrollTop = old ? old.scrollTop : 0;
        const host = renderGalleryPanel(album);
        width.innerHTML = host ? `<div class="gpanel">${host}</div>` : '';
        const count = queryElement('.gpanel', width);
        if (count && old) count.scrollTop = previousScrollTop;
    }

    function renderGalleryPage(id = 'a2') {
        const album = findAlbum(id);
        pageState.ga = album.id;
        pageState.gsel = null;
        pageState.gtab = null;
        pageState.ghint = 0;
        pageState.gfilter = 'all';
        const durationMs = albumMembers(album);
        return `<div class="page flush gpage" id="gpage"><div class="gdec">${galleryDecorations}</div><div class="wide" style="position:relative;z-index:2">
  <div class="gtop"><a class="chip" href="#/archive" style="background:#fff;color:var(--ink)">${icon('back')}Archive</a><div class="gtog"><button class="on" data-act="gmode" data-m="edit">${icon('gear')}Customize</button><button data-act="gmode" data-m="pv">${icon('eye')}Preview</button></div></div>
  <div class="row sp w g24 mt24" style="align-items:flex-end"><div><div class="hand rv" style="font-size:2.6rem;color:var(--ga);rotate:-3deg;margin-bottom:22px;filter:brightness(.92)">memories from our day</div><h1 class="rv" id="gtitle" style="--i:1;font-size:clamp(3rem,8vw,7rem);max-width:12ch">${escapeHtml(album.name)}</h1>
   <div class="row g16 w mt16 rv" style="--i:2"><span class="chip">${icon('cal')}${escapeHtml(album.date)}</span><span class="chip">${icon('pin')}${escapeHtml(album.place)}</span></div></div>
   <div class="col rv" style="--i:3;align-items:flex-end;gap:14px">${renderAvatarStack(durationMs, '', 6)}<div class="row g8 w" style="justify-content:flex-end"><button class="btn w" data-act="gshare">${icon('link')}Share</button><button class="btn" data-act="gadd">${icon('upload')}Add photos</button></div></div></div>
  <div class="filters mt32 rv" style="--i:4"><span class="cap" style="opacity:.6;margin-right:6px">Filter</span><button class="chip on" data-act="gfilter" data-k="all">Everyone</button>${durationMs.map((member) => `<button class="chip" data-act="gfilter" data-k="${escapeHtml(member.name)}">${renderAvatar(member, 'sm')}${member.name.split(' ')[0]}</button>`).join('')}</div>
  <div class="gwall anim" id="gwall">${renderGalleryItems(album)}</div></div>
  <div class="gdock" id="gdock"></div><div id="gpanelw"></div><button class="btn y s gpvx" data-act="gmode" data-m="edit">${icon('gear')}Back to customizing</button></div>`;
    }

    function renderGalleryPage2(id = 'a2') {
        const album = findAlbum(id);
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
        setTimeout(() => {
            const galleryWall = queryElement('#gwall');
            galleryWall && galleryWall.classList.remove('anim');
        }, 1800);
    }

    function changeGalleryMode(button) {
        const previewMode = button.dataset.m === 'pv',
            galleryPage = queryElement('#gpage');
        galleryPage.classList.toggle('pv', previewMode);
        queryElements('.gtog button').forEach((secondItem) =>
            secondItem.classList.toggle('on', (secondItem.dataset.m === 'pv') === previewMode)
        );
        if (previewMode) {
            pageState.gsel = null;
            queryElements('.gi.sel').forEach((item) => item.classList.remove('sel'));
            window.scrollTo({ top: 0, behavior: 'smooth' });
            showToast('Previewing — this is how friends see it', 'eye');
        }
    }

    function toggleGalleryPanel(button) {
        pageState.ghint = 1;
        pageState.gtab = pageState.gtab === button.dataset.k ? null : button.dataset.k;
        refreshGalleryControls(getCurrentAlbum());
    }

    function chooseGalleryTheme(button) {
        const album = getCurrentAlbum(),
            gallerySettings = getGallerySettings(album);
        gallerySettings.theme = button.dataset.k;
        Object.assign(gallerySettings, createGalleryTheme(gallerySettings.theme));
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
    }

    function chooseGalleryLayout(button) {
        const album = getCurrentAlbum();
        getGallerySettings(album).layout = button.dataset.k;
        refreshGallery(album, 'flip');
        refreshGalleryControls(album);
    }

    function chooseGalleryBackground(button) {
        const album = getCurrentAlbum();
        getGallerySettings(album).bg = button.dataset.c;
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
    }

    function chooseGalleryAccent(button) {
        const album = getCurrentAlbum();
        getGallerySettings(album).acc = button.dataset.c;
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
    }

    function chooseGalleryTexture(button) {
        const album = getCurrentAlbum();
        getGallerySettings(album).tex = button.dataset.k;
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
    }

    function choosePhotoFrame(button) {
        const album = getCurrentAlbum();
        getGallerySettings(album).frame = button.dataset.k;
        applyGalleryAppearance(album);
        refreshGalleryControls(album);
    }

    function toggleGalleryDecoration(button) {
        const album = getCurrentAlbum(),
            gallerySettings = getGallerySettings(album),
            key = button.dataset.k;
        gallerySettings.deco[key] = gallerySettings.deco[key] ? 0 : 1;
        button.classList.toggle('on', !!gallerySettings.deco[key]);
        applyGalleryAppearance(album);
    }

    function handleGbgc(target) {
        const album = getCurrentAlbum();
        getGallerySettings(album).bg = target.value;
        applyGalleryAppearance(album);
    }

    function handleGaccc(target) {
        const album = getCurrentAlbum();
        getGallerySettings(album).acc = target.value;
        applyGalleryAppearance(album);
    }

    function handleGtitle(target) {
        getCurrentAlbum().name = target.value;
        queryElement('#gtitle').textContent = target.value || 'Untitled';
    }

    function handleGnote(target) {
        const album = getCurrentAlbum();
        album.note = target.value;
        queryElements('.gx .sn').forEach((item) => (item.textContent = '“' + target.value + '”'));
    }

    function handleGcap(target) {
        const photoRecord = getSelectedPhoto(getCurrentAlbum());
        photoRecord.cap = target.value;
        const event = queryElement(`.gi[data-id="${photoRecord.id}"] .gcap`);
        if (event) event.textContent = target.value;
    }

    function handleGloc(target) {
        getSelectedPhoto(getCurrentAlbum()).loc = target.value;
    }

    function handleGrot(target) {
        const photoRecord = getSelectedPhoto(getCurrentAlbum());
        photoRecord.rot = +target.value;
        const event = queryElement(`.gi[data-id="${photoRecord.id}"]`);
        event && event.style.setProperty('--r', target.value + 'deg');
        if (target.previousElementSibling)
            target.previousElementSibling.textContent = 'Tilt · ' + target.value + '°';
    }

    function selectGalleryPhoto(button) {
        const album = getCurrentAlbum(),
            galleryPage = queryElement('#gpage');
        if (galleryPage.classList.contains('pv')) return openGalleryLightbox(album, button.dataset.id);
        pageState.gsel = button.dataset.id;
        pageState.gtab = 'photo';
        pageState.ghint = 1;
        queryElements('.gi').forEach((item) => item.classList.toggle('sel', item === button));
        refreshGalleryControls(album);
    }

    function expandGalleryPhoto(button) {
        const album = getCurrentAlbum(),
            gallery = button.closest && button.closest('.gi');
        openGalleryLightbox(album, gallery ? gallery.dataset.id : pageState.gsel);
    }

    function moveGalleryPhoto(button) {
        const album = getCurrentAlbum(),
            index = album.photos.findIndex((item) => item.id === pageState.gsel),
            innerIndex = clamp(index + Number(button.dataset.d), 0, album.photos.length - 1);
        if (index < 0 || index === innerIndex) return;
        const [member] = album.photos.splice(index, 1);
        album.photos.splice(innerIndex, 0, member);
        refreshGallery(album, 'flip');
    }

    function resizeGalleryPhoto(button) {
        const album = getCurrentAlbum();
        getSelectedPhoto(album).sz = button.dataset.k;
        refreshGallery(album, 'flip');
        refreshGalleryControls(album);
    }

    function choosePhotoEffect(button) {
        const album = getCurrentAlbum();
        getSelectedPhoto(album).look = button.dataset.k;
        refreshGallery(album);
        refreshGalleryControls(album);
    }

    function deleteGalleryPhoto() {
        const album = getCurrentAlbum(),
            index = album.photos.findIndex((item) => item.id === pageState.gsel);
        if (index < 0) return;
        album.photos.splice(index, 1);
        pageState.gsel = null;
        pageState.gtab = null;
        refreshGallery(album, 'flip');
        refreshGalleryControls(album);
        showToast('Photo removed', 'trash');
    }

    function filterGalleryPhotos(button) {
        pageState.gfilter = button.dataset.k;
        queryElements('[data-act="gfilter"]').forEach((secondItem) => secondItem.classList.toggle('on', secondItem === button));
        refreshGallery(getCurrentAlbum(), 'anim');
    }

    function shareGalleryLink() {
        try {
            navigator.clipboard && navigator.clipboard.writeText(location.href);
        } catch (error) {}
        showToast('Link copied — friends see this exact design', 'link');
    }

    function chooseGalleryPhotos() {
        return chooseImageFiles(addGalleryImageFiles);
    }

    function addAlbumMemories(button) {
        pageState.ga = button.dataset.a || pageState.ga;
        chooseImageFiles(addGalleryImageFiles);
    }

    function sharePostToGallery(photoRecord, album) {
        if (album.photos.some((item) => item.from === photoRecord.id)) return false;
        album.photos.push({
            id: 's' + photoRecord.id + Date.now(),
            from: photoRecord.id,
            src: photoRecord.src,
            k: photoRecord.k,
            ar: photoRecord.ar,
            cap: photoRecord.cap,
            loc: photoRecord.loc || album.location,
            people: [currentUserName, ...(photoRecord.people || [])],
            by: 'me',
            lay: 't'
        });
        photoRecord.gather = album.id;
        return true;
    }

    function renderProfilePosts() {
        const ps = pageState.posts;
        return `<div class="pgrid"><button class="pt up" data-act="pnew">${icon('upload')}<div>Add photos<div class="xs" style="font-weight:500">tap, or drop files here</div></div></button>${ps.map((photoRecord, index) => `<figure class="pt ${ps.length > 3 && index % 9 === 0 ? 'big' : ''} ${photoRecord.fresh ? 'fresh' : ''}" data-act="popen" data-i="${index}">${renderPhotoImage(photoRecord, { cls: 'zoom', w: 700 })}${photoRecord.gather ? `<span class="chip sm but gtag">${icon('ticket')}${escapeHtml(findAlbum(photoRecord.gather).name)}</span>` : ''}<figcaption class="ov2"><div class="hand">${escapeHtml(photoRecord.cap)}</div><span>${icon('heart')}${photoRecord.likes + (photoRecord.liked ? 1 : 0)}<i style="font-style:normal;opacity:.7;margin-left:6px">${escapeHtml(photoRecord.loc || '')}</i></span></figcaption></figure>`).join('')}</div>`;
    }

    function renderProfileGathers() {
        return `<div class="gcards">${albums.map((album, index) => {
            const mine = pageState.posts.filter((photoRecord) => photoRecord.gather === album.id).length,
                taggedPhotos2 = album.photos.filter(
                    (photoRecord) => (photoRecord.people || []).includes(currentUserName) && photoRecord.by !== 'me'
                ).length;
            return `<div class="card gc1 rv z" style="--i:${index % 2}"><a class="hd" href="#/gallery/${album.id}" style="display:block">${photo(album.ph, { cls: 'zoom', w: 800 })}<span class="chip sm but" style="position:absolute;left:14px;top:14px;z-index:4">${icon('pin')}${escapeHtml(album.location)}</span></a><div class="bd"><div class="row sp"><h3 style="font-size:1.6rem">${escapeHtml(album.name)}</h3><span class="sm mut">${album.date}</span></div><p class="hand mt8" style="font-size:1.5rem;color:var(--cob-d)">“${escapeHtml(album.note)}”</p>
  <div class="row sp mt16">${renderAvatarStack(albumMembers(album), 'sm')}<div class="memstrip" style="margin:0">${album.photos
                .slice(0, 4)
                .map(
  (photoRecord, key) => `<div class="m" style="--r:${[-6, 4, -3, 6][key]}deg">${renderPhotoImage(photoRecord, { w: 160 })}</div>`
)
      .join('')}</div></div>
  <div class="thread"><i></i><span>${mine} of your posts · ${taggedPhotos2} tagged</span><b class="chip sm ink">${album.photos.length} in gallery</b></div>
  <div class="row g8 mt16 w"><a class="btn s" href="#/gallery/${album.id}">${icon('camera')}Open gallery</a><button class="btn s w" data-act="pshare" data-a="${album.id}">${icon('upload')}Add my photos</button></div></div></div>`;
        }).join('')}</div>`;
    }

    function renderTaggedPhotos() {
        const target = taggedPhotos();
        return `<p class="hand" style="font-size:2rem;color:var(--cob-d);margin-bottom:16px">photos your friends tagged you in</p><div class="pgrid">${target.map((photoRecord, index) => `<figure class="pt" data-act="ptag" data-i="${index}">${renderPhotoImage(photoRecord, { cls: 'zoom', w: 600 })}<span class="chip sm but gtag">${icon('ticket')}${escapeHtml(photoRecord.g.name)}</span><figcaption class="ov2"><div class="hand">${escapeHtml(photoRecord.cap)}</div></figcaption></figure>`).join('') || '<p class="mut">Nothing yet.</p>'}</div>`;
    }

    function renderProfileSettings() {
        return `<div class="grid g2" style="gap:24px;align-items:start"><div class="col" style="gap:24px"><div class="card"><div class="row sp"><h3>Saved places</h3><span class="sm mut">${pageState.savedPlaces.length} saved</span></div><div class="grid g4 mt16" style="gap:12px">${pageState.savedPlaces.map((key) => `<div style="border-radius:20px;overflow:hidden;aspect-ratio:1;position:relative">${photo(key, { cls: 'zoom', w: 300, style: 'position:absolute;inset:0' })}</div>`).join('')}</div></div></div>
  <div class="card"><h3>Settings</h3><div class="mt16">${[
['Push notifications', 1],
['Email me when it’s my turn', 1],
['Show me in friends’ suggestions', 0]
]
    .map(
  ([l, on]) =>
      `<div class="setrow"><span>${l}</span><button class="sw ${on ? 'on' : ''}" data-act="tog" aria-label="${l}"></button></div>`
)
          .join(
  ''
)}<div class="setrow"><span>Email</span><span class="mut">${escapeHtml(pageState.me.email)}</span></div><div class="setrow"><span>Password</span><a class="link sm" href="#/forgot">Change</a></div><div class="setrow"><span>Log out</span><a class="btn s ghost" href="#/login">Log out</a></div></div></div></div>`;
    }

    function renderProfilePage() {
        const me = pageState.me,
            tab = pageState.ptab || 'posts',
            taggedPhotos2 = taggedPhotos(),
            friendCount = new Set(albums.flatMap((album) => album.members)).size;
        const nums = [
            [pageState.posts.length, 'posts'],
            [albums.length, 'Gathers'],
            [friendCount, 'friends'],
            [albums.length * 2 + 3, 'places']
        ];
        const TABS = [
            ['posts', 'grid', 'Posts', pageState.posts.length],
            ['gathers', 'ticket', 'Gathers', albums.length],
            ['tagged', 'tag', 'Tagged', taggedPhotos2.length],
            ['settings', 'gear', 'Settings']
        ];
        return `<div class="page" id="pprof"><div class="wrap">
  <div class="pcov rv z" style="background:linear-gradient(120deg,var(--cob),#6a7bff 60%,var(--lil))"><div class="doodle" style="right:30px;top:20px;opacity:.25;color:#fff"><svg width="180" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1"><path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/></svg></div>${pageState.posts
            .slice(0, 2)
            .map(
  (photoRecord, index) =>
      `<div class="polaroid hide-s fl" style="position:absolute;right:${7 + index * 13}%;top:${index ? 44 : 24}px;width:112px;rotate:${index ? 7 : -6}deg;--i:${index};z-index:2">${renderPhotoImage(photoRecord, { w: 240 })}<span class="cp" style="font-size:17px">${escapeHtml(photoRecord.cap)}</span></div>`
)
          .join('')}</div>
  <div class="ptop"><div class="pavw">${renderAvatar(people.me, 'xl')}<button class="pcam" data-act="pavatar" aria-label="Change profile picture">${icon('camera')}</button></div>
   <div><div class="row sp w g16"><div><h1 style="font-size:clamp(2.2rem,5vw,3.6rem)">${escapeHtml(me.name)}</h1><p class="mut" style="margin-top:6px">@${escapeHtml(me.user)} · ${escapeHtml(me.city)}</p></div><div class="row g8"><button class="btn w s" data-act="editprof">${icon('gear')}Edit profile</button><button class="btn s" data-act="pnew">${icon('plus')}New post</button></div></div>
   <div class="pnums">${nums.map((count) => `<div><b data-count="${count[0]}">0</b><span>${count[1]}</span></div>`).join('')}</div><p style="max-width:52ch;font-size:1.05rem">${escapeHtml(me.bio)}</p><div class="chips2 mt16">${me.tags.map((target, index) => `<span class="chip ${['but', 'mint', 'lil', 'coral', 'but', 'mint', 'lil'][index % 7]}">${escapeHtml(target)}</span>`).join('')}</div></div></div>
  <div class="hls"><button class="hl1 new" data-act="pnew"><div class="rg2">${icon('plus')}</div>New</button>${albums.map((album) => `<a class="hl1" href="#/gallery/${album.id}"><div class="rg2">${photo(album.ph, { w: 200 })}</div>${escapeHtml(album.name)}</a>`).join('')}</div>
  <div class="ptabs"><div>${TABS.map(([key, iconName, l, count]) => `<button class="ptab ${tab === key ? 'on' : ''}" data-act="ptab" data-k="${key}">${icon(iconName)}${l}${count != null ? `<small>${count}</small>` : ''}</button>`).join('')}</div></div>
  <div id="ptab">${renderProfileTab(tab)}</div></div></div>`;
    }

    function selectProfileTab(button) {
        pageState.ptab = button.dataset.k;
        queryElements('.ptab').forEach((secondItem) => secondItem.classList.toggle('on', secondItem === button));
        queryElement('#ptab').innerHTML = renderProfileTab(pageState.ptab);
        queryElements('#ptab .rv').forEach((item) => revealObserver && revealObserver.observe(item));
    }

    function toggleSetting(button) {
        return button.classList.toggle('on');
    }

    function chooseProfilePhotos() {
        return chooseImageFiles(addProfileImageFiles);
    }

    function chooseProfileAvatar() {
        return chooseImageFiles((files) => {
            pageState.me.avatar = URL.createObjectURL(files[0]);
            showToast('Profile picture updated', 'camera');
            refreshPage();
        }, false);
    }

    function openProfilePhoto(button) {
        return openLightbox(pageState.posts, Number(button.dataset.i), {
                        actions: (photoRecord) =>
                            `<button class="chip sm" data-act="lbshare">${icon('ticket')}Share to a Gather</button><button class="chip sm coral" data-act="lbdel" aria-label="Delete post">${icon('trash')}</button>`,
                        onClose: () => refreshPage()
                    });
    }

    function openTaggedPhoto(button) {
        return openLightbox(taggedPhotos(), Number(button.dataset.i), {});
    }

    function deleteCurrentPhoto() {
        const { items, i: index, ctx: context } = lightboxState;
        items.splice(index, 1);
        if (!items.length) {
            closeLightbox();
            return;
        }
        openLightbox(items, Math.min(index, items.length - 1), context);
        showToast('Post deleted', 'trash');
    }

    function choosePostsForAlbum(button) {
        pageState.psh = { a: button.dataset.a, sel: [] };
        openModal(renderSharingDialog());
    }

    function toggleSharingSelection(button) {
        const value = pageState.psh.sel,
            index = value.indexOf(button.dataset.id);
        index >= 0 ? value.splice(index, 1) : value.push(button.dataset.id);
        refreshSharingDialog();
    }

    function shareSelectedPosts() {
        const album = findAlbum(pageState.psh.a);
        let count = 0;
        pageState.psh.sel.forEach((id) => {
            const photoRecord = pageState.posts.find((item) => item.id === id);
            if (photoRecord && sharePostToGallery(photoRecord, album)) count++;
        });
        closeModal();
        showToast(count ? `${count} added to “${album.name}”` : 'Already in that gallery', 'camera');
        refreshPage();
    }

    function shareCurrentPhoto() {
        const photoRecord = lightboxState.items[lightboxState.i];
        closeLightbox(true);
        pageState.psh = { post: photoRecord };
        openModal(renderSharingDialog());
    }

    function sharePostToSelectedAlbum(button) {
        const album = findAlbum(button.dataset.a),
            wasSuccessful = sharePostToGallery(pageState.psh.post, album);
        closeModal();
        showToast(wasSuccessful ? `Shared to “${album.name}”` : 'Already in that gallery', 'ticket');
        refreshPage();
    }

    function editProfile() {
        return openModal(`<div class="row sp"><h3 style="font-size:2rem">Edit profile</h3><button class="chip" data-act="close">${icon('x')}</button></div>
 <div class="row g16 mt16">${renderAvatar(people.me, 'lg')}<button class="btn s w" data-act="pavatar">${icon('camera')}Change photo</button></div>
 <label class="field mt16"><span>Name</span><input class="in" id="epn" value="${escapeHtml(pageState.me.name)}"></label><div class="grid g2" style="gap:12px"><label class="field"><span>Username</span><input class="in" id="epu" value="${escapeHtml(pageState.me.user)}"></label><label class="field"><span>City</span><input class="in" id="epc" value="${escapeHtml(pageState.me.city)}"></label></div>
 <label class="field"><span>Bio</span><textarea class="in" id="epb" maxlength="160">${escapeHtml(pageState.me.bio)}</textarea></label><label class="field"><span>Interests <small class="mut">(comma separated)</small></span><input class="in" id="epi" value="${escapeHtml(pageState.me.tags.join(', '))}"></label><button class="btn blk l" data-act="saveprof">${icon('check')}Save changes</button>`);
    }

    function saveProfileChanges() {
        const gallery = (id) => queryElement('#' + id).value.trim();
        pageState.me.name = gallery('epn') || pageState.me.name;
        people.me.name = pageState.me.name;
        pageState.me.user = gallery('epu') || pageState.me.user;
        pageState.me.city = gallery('epc') || pageState.me.city;
        pageState.me.bio = gallery('epb');
        pageState.me.tags = gallery('epi')
            .split(',')
            .map((item) => item.trim())
            .filter(Boolean)
            .slice(0, 10);
        closeModal();
        showToast('Profile updated');
        refreshPage();
    }

            /* ---------- SUBSCRIPTION ---------- */
    function renderSubscriptionPage() {
        return pageViews.pricing();
    }

    function closeDialogFromButton() {
        return closeModal();
    }

    function chooseDurableProfileAvatar() {
        return chooseImageFiles(async (files) => {
            pageState.me.avatar = await readImage(files[0]);
            showToast('Profile picture updated');
            refreshPage();
        }, false);
    }

    function saveProfileAndNavigation() {
        saveProfile();
        currentUserName = pageState.me.name;
        saveChanges();
        loadNavbar();
    }

    function saveSettingChange(button) {
        button.classList.toggle('on');
        button.setAttribute('aria-checked', button.classList.contains('on'));
        pageState.settings[button.getAttribute('aria-label')] = button.classList.contains('on');
        saveChanges();
    }

    function persistSubscriptionInterest() {
        pageState.subscription.notify = true;
        saveChanges();
        showToast('Launch interest saved (prototype)');
        const button = document.querySelector('[data-act=notify]');
        if (button) {
            button.textContent = 'You’re on the list';
            button.disabled = true;
        }
    }

    async function copyGalleryPageLink() {
        try {
            await navigator.clipboard.writeText(location.href);
            showToast('Gallery link copied');
        } catch {
            showToast('Copy this page’s address to share the gallery');
        }
    }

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
            `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id === 'me' && typeof pageState !== 'undefined' && pageState.me && pageState.me.avatar ? `<img src="${pageState.me.avatar}" alt="">` : initials(member.name)}</span>`;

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

        findAlbum = (id) => albums.find((album) => album.id === id) || albums[0];

        brand = (route = '') =>
            `<a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a>`;

        polaroid = (key, caption, options = {}) =>
            `<div class="polaroid ${options.cls || ''}" style="${options.style || ''}">${photo(key, { w: options.w || 500 })}<span class="cp">${caption}</span></div>`;

        pageViews.pricing = renderPricingPage;

        actionHandlers.notify = saveSubscriptionInterest;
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

    function configurePhotoInputs() {

            /* ================= shared helpers: files, photos, inputs ================= */
        inputHandlers = {};

        currentUserName = pageState.me.name;

        document.addEventListener('input', (event) => {
            const target = event.target.closest && event.target.closest('[data-in]');
            if (target && inputHandlers[target.dataset.in]) inputHandlers[target.dataset.in](target, event);
        });

        loadImageFiles = readSelectedImageFiles;

        photoAspectRatio = (photoRecord) => photoRecord.ar || { t: 1, ls: 1.5, p: 0.8 }[photoRecord.lay] || 1;

        isDarkColor = (hexColor) => {
            const count = parseInt(hexColor.slice(1), 16);
            return (count >> 16) * 0.299 + ((count >> 8) & 255) * 0.587 + (count & 255) * 0.114 < 140;
        };
    }

    function configurePhotoComposer() {

        renderPhotoComposer = () => {
            const options = pageState.cmp,
                count = options.items.length;
            return `<div class="row sp"><h3 style="font-size:2rem">${options.title}</h3><button class="chip" data-act="close">${icon('x')}</button></div><p class="sm mut mt8">${count} photo${count > 1 ? 's' : ''} ready. Give each a caption — you can change everything later.</p>
 <div class="cmp mt16">${options.items.map((imageItem, index) => `<div class="cmpi" style="--i:${index}"><div class="tb" style="--r:${[-3, 2, -1, 3][index % 4]}deg"><div class="ph"><img class="ok" src="${imageItem.src}" alt=""></div><button data-act="cmprm" data-i="${index}" aria-label="Remove">${icon('x')}</button></div><input class="in" data-in="cmpcap" data-i="${index}" value="${escapeHtml(imageItem.cap)}" placeholder="Caption (optional)"></div>`).join('')}</div>
 ${renderComposerPeople()}${options.extra ? options.extra() : ''}<div class="row mt16"><button class="chip" data-act="cmpmore">${icon('plus')}Add more</button></div><button class="btn blk l mt16" data-act="cmpdone" ${count ? '' : 'disabled'}>${icon('check')}${options.cta}</button>`;
        };

        refreshPhotoComposer = () => {
            const dialog = queryElement('.modal');
            if (dialog) dialog.innerHTML = renderPhotoComposer();
        };

        inputHandlers.cmpcap = handleCmpcap;

        inputHandlers.cmpshare = handleCmpshare;

        actionHandlers.cmprm = removeComposerPhoto;

        actionHandlers.cmpmore = chooseMoreComposerPhotos;

        actionHandlers.cmpdone = finishPhotoComposer;
    }

    function configureLightbox() {

            /* lightbox */
        lightboxState = null;

        inputHandlers.lbcap = handleLbcap;

        actionHandlers.lbclose = closeLightboxFromButton;

        actionHandlers.lbnav = navigateLightboxFromButton;

        actionHandlers.lbgo = selectLightboxThumbnail;

        actionHandlers.lbheart = togglePhotoLike;

        document.addEventListener('click', (event) => {
            if (
                event.target.id === 'lb' ||
                (event.target.classList && event.target.classList.contains('lbst'))
            )
                closeLightbox();
        });

        document.addEventListener('keydown', (event) => {
            if (!lightboxState) return;
            if (event.key === 'Escape') closeLightbox();
            else if (!/INPUT|TEXTAREA/.test(document.activeElement.tagName)) {
                if (event.key === 'ArrowRight') actionHandlers.lbnav({ dataset: { d: 1 } });
                if (event.key === 'ArrowLeft') actionHandlers.lbnav({ dataset: { d: -1 } });
            }
        });
    }

    function configureGalleryStudio() {

            /* ================= SHARED GALLERY STUDIO ================= */
        galleryThemes = {
            scrapbook: {
                n: 'Scrapbook',
                bg: '#F5EEDF',
                acc: '#FF6A4D',
                tex: 'paper',
                frame: 'pola',
                deco: { tape: 1, pins: 0, doodles: 1, extras: 1 }
            },
            sunny: {
                n: 'Sunny day',
                bg: '#FFE17A',
                acc: '#3347FF',
                tex: 'dots',
                frame: 'print',
                deco: { tape: 0, pins: 1, doodles: 1, extras: 1 }
            },
            lilac: {
                n: 'Lilac hour',
                bg: '#C9C2FF',
                acc: '#FF6A4D',
                tex: 'grid',
                frame: 'pola',
                deco: { tape: 1, pins: 0, doodles: 1, extras: 0 }
            },
            midnight: {
                n: 'Midnight',
                bg: '#0E1630',
                acc: '#FFE17A',
                tex: 'stars',
                frame: 'print',
                deco: { tape: 0, pins: 0, doodles: 1, extras: 1 }
            },
            garden: {
                n: 'Mint garden',
                bg: '#8CE7C0',
                acc: '#0E1630',
                tex: 'lines',
                frame: 'pola',
                deco: { tape: 1, pins: 1, doodles: 1, extras: 1 }
            },
            cobalt: {
                n: 'Cobalt',
                bg: '#3347FF',
                acc: '#FFE17A',
                tex: 'dots',
                frame: 'bare',
                deco: { tape: 0, pins: 0, doodles: 1, extras: 0 }
            }
        };

        galleryBackgrounds = [
                '#F5EEDF',
                '#FFE17A',
                '#C9C2FF',
                '#8CE7C0',
                '#FFE3DC',
                '#EEF1F7',
                '#FFFFFF',
                '#3347FF',
                '#0E1630'
            ];
        galleryAccentColors = ['#FF6A4D', '#3347FF', '#FFE17A', '#8CE7C0', '#C9C2FF', '#0E1630', '#FFFFFF'];

        galleryTextures = [
                ['paper', 'Paper'],
                ['dots', 'Dots'],
                ['grid', 'Grid'],
                ['lines', 'Notebook'],
                ['stars', 'Stars'],
                ['none', 'Plain']
            ];
        galleryFrames = [
                            ['pola', 'Polaroid'],
                            ['print', 'Print'],
                            ['bare', 'Borderless']
                        ];

        galleryLayouts = [
                ['scrap', 'Scrapbook'],
                ['collage', 'Collage'],
                ['polaroid', 'Polaroids'],
                ['wall', 'Photo wall']
            ];
        defaultPhotoRotations = [-4, 3, -2, 5, -3, 4, -5, 2];
        defaultPhotoSizes = ['m', 's', 'l', 's', 'm', 's', 'm', 'l'];

        layoutIcons = {
            scrap: '<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="3" y="6" width="16" height="20" rx="2" transform="rotate(-6 11 16)"/><rect x="21" y="12" width="16" height="20" rx="2" transform="rotate(4 29 22)" opacity=".6"/><rect x="39" y="4" width="14" height="18" rx="2" transform="rotate(-3 46 13)" opacity=".8"/></g></svg>',
            collage:
                '<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="2" y="2" width="24" height="22" rx="3"/><rect x="28" y="2" width="12" height="10" rx="3" opacity=".6"/><rect x="42" y="2" width="12" height="22" rx="3" opacity=".8"/><rect x="28" y="14" width="12" height="22" rx="3" opacity=".7"/><rect x="2" y="26" width="24" height="10" rx="3" opacity=".5"/><rect x="42" y="26" width="12" height="10" rx="3"/></g></svg>',
            polaroid:
                '<svg viewBox="0 0 56 38"><path d="M0 6h56" stroke="currentColor" stroke-width="2"/><g fill="currentColor"><rect x="4" y="9" width="14" height="22" rx="1"/><rect x="21" y="9" width="14" height="22" rx="1" opacity=".6"/><rect x="38" y="9" width="14" height="22" rx="1" opacity=".8"/></g></svg>',
            wall: '<svg viewBox="0 0 56 38"><g fill="currentColor"><rect x="2" y="2" width="16" height="16" rx="2"/><rect x="20" y="2" width="16" height="16" rx="2" opacity=".6"/><rect x="38" y="2" width="16" height="16" rx="2" opacity=".8"/><rect x="2" y="20" width="16" height="16" rx="2" opacity=".7"/><rect x="20" y="20" width="34" height="16" rx="2" opacity=".5"/></g></svg>'
        };

        galleryDecorations = '<svg style="left:3%;top:22%;width:64px" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2l2.4 7.2H22l-6 4.6 2.3 7.2L12 16.4 5.7 21l2.3-7.2-6-4.6h7.6z"/></svg><svg style="right:4%;top:34%;width:78px;--i:1" viewBox="0 0 60 30" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round"><path d="M3 20c8-18 14 14 22-4s14 14 22-4 6 6 10-2"/></svg><svg style="left:46%;top:13%;width:90px;--i:2" viewBox="0 0 90 60" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round"><path d="M4 50C26 10 56 6 82 24M82 24l-16-2M82 24l-6 15"/></svg><svg style="left:7%;bottom:12%;width:54px;--i:3" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/></svg><svg style="right:8%;bottom:10%;width:60px;--i:4" viewBox="0 0 24 24" fill="currentColor"><circle cx="12" cy="12" r="5"/></svg>';

        createGalleryTheme = (key) => {
            const target = galleryThemes[key];
            return { bg: target.bg, acc: target.acc, tex: target.tex, frame: target.frame, deco: { ...target.deco } };
        };

        getGallerySettings = (album) =>
            album.cfg || (album.cfg = { theme: 'scrapbook', layout: 'scrap', ...createGalleryTheme('scrapbook') });

        getCurrentAlbum = () => findAlbum(pageState.ga);
        getSelectedPhoto = (album) => album.photos.find((item) => item.id === pageState.gsel);

        renderGalleryDock = () => {
            const target = pageState.gtab,
                panelButtons = (key, iconName, l, item = '') =>
                    `<button class="${target === key ? 'on' : ''}" data-act="gtab" data-k="${key}" ${item}>${icon(iconName)}<span>${l}</span></button>`;
            return `${pageState.ghint ? '' : '<div class="hint">make it yours ↓</div>'}${panelButtons('theme', 'spark', 'Theme')}${panelButtons('layout', 'grid', 'Layout')}${panelButtons('style', 'sun', 'Style')}${panelButtons('extras', 'star', 'Extras')}${panelButtons('photo', 'camera', 'Photo', pageState.gsel ? '' : 'disabled')}<button class="add" data-act="gadd">${icon('upload')}<span>Add</span></button><button data-act="gmode" data-m="pv">${icon('eye')}<span>Preview</span></button>`;
        };

        pageViews.gallery = renderGalleryPage;

        pageInitializers.gallery = renderGalleryPage2;

        actionHandlers.gmode = changeGalleryMode;

        actionHandlers.gtab = toggleGalleryPanel;

        actionHandlers.gtheme = chooseGalleryTheme;

        actionHandlers.glay = chooseGalleryLayout;

        actionHandlers.gbg = chooseGalleryBackground;

        actionHandlers.gacc = chooseGalleryAccent;

        actionHandlers.gtex = chooseGalleryTexture;

        actionHandlers.gframe = choosePhotoFrame;

        actionHandlers.gdeco = toggleGalleryDecoration;

        inputHandlers.gbgc = handleGbgc;

        inputHandlers.gaccc = handleGaccc;

        inputHandlers.gtitle = handleGtitle;

        inputHandlers.gnote = handleGnote;

        inputHandlers.gcap = handleGcap;

        inputHandlers.gloc = handleGloc;

        inputHandlers.grot = handleGrot;

        openGalleryLightbox = (album, id) => {
            const filterName = pageState.gfilter || 'all',
                list = album.photos.filter((photoRecord) => filterName === 'all' || (photoRecord.people || []).includes(filterName));
            openLightbox(
                list,
                Math.max(
                    0,
                    list.findIndex((photoRecord) => photoRecord.id === id)
                ),
                { onClose: () => refreshGallery(album) }
            );
        };

        actionHandlers.gtile = selectGalleryPhoto;

        actionHandlers.gexp = expandGalleryPhoto;

        actionHandlers.gmove = moveGalleryPhoto;

        actionHandlers.gsz = resizeGalleryPhoto;

        actionHandlers.glook = choosePhotoEffect;

        actionHandlers.gdel = deleteGalleryPhoto;

        actionHandlers.gfilter = filterGalleryPhotos;

        actionHandlers.gshare = shareGalleryLink;

        addGalleryImageFiles = async (files) => {
            const album = getCurrentAlbum(),
                items = await loadImageFiles(files);
            if (!items.length) return showToast('Choose image files (JPG, PNG, WebP)', 'camera');
            openPhotoComposer({
                title: 'Add to the scrapbook',
                albumId: album.id,
                cta: 'Preview in gallery',
                items: items.map((imageItem) => ({ ...imageItem, cap: imageItem.name })),
                done: (imageItems) => {
                    imageItems.forEach((imageItem, index) =>
                        album.photos.push({
                            id: 'u' + Date.now() + index,
                            src: imageItem.src,
                            ar: imageItem.ar,
                            cap: imageItem.cap || 'New memory',
                            people: [currentUserName, ...(imageItem.people || [])],
                            by: 'me',
                            loc: album.location
                        })
                    );
                    pageState.gfilter = 'all';
                    queryElements('[data-act="gfilter"]').forEach((secondItem) =>
                        secondItem.classList.toggle('on', secondItem.dataset.k === 'all')
                    );
                    refreshGallery(album, 'anim');
                    showToast(
                        imageItems.length + ' photo' + (imageItems.length > 1 ? 's' : '') + ' added',
                        'camera'
                    );
                    setTimeout(
                        () =>
                            queryElement('#gwall .gi:last-of-type') &&
                            queryElement('#gwall .gi:last-of-type').scrollIntoView({
                                behavior: 'smooth',
                                block: 'center'
                            }),
                        400
                    );
                }
            });
        };

        actionHandlers.gadd = chooseGalleryPhotos;

        actionHandlers.addmem = addAlbumMemories;
    }

    function registerGalleryDragEvents() {

            /* drag: reorder photos + drop files */
        document.addEventListener('dragstart', (event) => {
            const gallery = event.target.closest && event.target.closest('.gi[data-id]');
            if (!gallery) return;
            if (queryElement('#gpage.pv')) {
                event.preventDefault();
                return;
            }
            pageState.gdrag = gallery.dataset.id;
            gallery.classList.add('drag');
            event.dataTransfer.effectAllowed = 'move';
            try {
                event.dataTransfer.setData('text/plain', gallery.dataset.id);
            } catch (unusedValue) {}
        });

        document.addEventListener('dragover', (event) => {
            const galleryPage = queryElement('#gpage'),
                profileElement = queryElement('#pprof');
            if (!galleryPage && !profileElement) return;
            if ([...(event.dataTransfer?.types || [])].includes('Files')) {
                event.preventDefault();
                galleryPage && galleryPage.classList.add('dropping');
                return;
            }
            const gallery = event.target.closest && event.target.closest('.gi[data-id]');
            if (gallery && pageState.gdrag) {
                event.preventDefault();
                queryElements('.gi.over').forEach((item) => item.classList.remove('over'));
                if (gallery.dataset.id !== pageState.gdrag) gallery.classList.add('over');
            }
        });

        document.addEventListener('dragleave', (event) => {
            if (!event.relatedTarget) {
                const galleryPage = queryElement('#gpage');
                galleryPage && galleryPage.classList.remove('dropping');
            }
        });

        document.addEventListener('dragend', () => {
            pageState.gdrag = null;
            queryElements('.gi.drag,.gi.over').forEach((item) => item.classList.remove('drag', 'over'));
        });

        document.addEventListener('drop', (event) => {
            const galleryPage = queryElement('#gpage'),
                profileElement = queryElement('#pprof');
            galleryPage && galleryPage.classList.remove('dropping');
            const droppedFiles = event.dataTransfer && event.dataTransfer.files;
            if (droppedFiles && droppedFiles.length && (galleryPage || profileElement)) {
                event.preventDefault();
                (galleryPage ? addGalleryImageFiles : addProfileImageFiles)(droppedFiles);
                return;
            }
            const gallery = event.target.closest && event.target.closest('.gi[data-id]');
            if (!gallery || !pageState.gdrag) return;
            event.preventDefault();
            const album = getCurrentAlbum(),
                from = album.photos.findIndex((item) => item.id === pageState.gdrag),
                to = album.photos.findIndex((item) => item.id === gallery.dataset.id);
            pageState.gdrag = null;
            if (from < 0 || to < 0 || from === to) return;
            const [member] = album.photos.splice(from, 1);
            album.photos.splice(to, 0, member);
            refreshGallery(album, 'flip');
        });
    }

    function configureProfileFeatures() {

            /* ================= PROFILE ================= */
        pageState.me.tags = [
            'Levantine food',
            'Sunsets',
            'History',
            'Quiet terraces',
            'Day trips',
            'Board games',
            'Up to 20 JD'
        ];

        pageState.me.avatar = null;

        pageState.ptab = 'posts';

        pageState.posts = [
            ['lanterns', 'Golden hour hoarder', 'Rainbow Street', '3 Oct', 24],
            ['sunset', 'Chasing the last light', 'Umm Qais', '28 Sep', 41],
            ['mezze', 'Dips. So many dips.', 'Downtown', '11 Jul', 18],
            ['hike2', 'Climb to the sunset rock', 'Wadi Rum', '18 Apr', 63],
            ['friends1', 'The usual suspects', 'Amman', '2 May', 35],
            ['picnic', 'Lunch in the shade', 'Ajloun', '23 Aug', 29],
            ['castle', 'Every. Single. Tower.', 'Ajloun Castle', '23 Aug', 52]
        ].map((item, index) => ({
            id: 'sp' + index,
            k: item[0],
            cap: item[1],
            loc: item[2],
            date: item[3],
            likes: item[4],
            people: []
        }));

        taggedPhotos = () =>
            albums.flatMap((album) =>
                album.photos
                    .filter((photoRecord) => (photoRecord.people || []).includes(currentUserName) && photoRecord.by !== 'me')
                    .map((photoRecord) => ({ ...photoRecord, date: album.date, g: album }))
            );

        renderProfileTab = (target) =>
            (
                ({
                    posts: renderProfilePosts,
                    gathers: renderProfileGathers,
                    tagged: renderTaggedPhotos,
                    settings: renderProfileSettings
                })[target] || renderProfilePosts
            )();

        pageViews.profile = renderProfilePage;

        actionHandlers.ptab = selectProfileTab;

        actionHandlers.tog = toggleSetting;

        addProfileImageFiles = async (files) => {
            const items = await loadImageFiles(files);
            if (!items.length) return showToast('Choose image files (JPG, PNG, WebP)', 'camera');
            openPhotoComposer({
                title: items.length > 1 ? 'New posts' : 'New post',
                cta: 'Post to my profile',
                items: items.map((imageItem) => ({ ...imageItem, cap: imageItem.name })),
                extra: () =>
                    `<label class="field mt16" style="margin-bottom:0"><span>Also share to a Gather gallery</span><select class="in" data-in="cmpshare"><option value="">Just my profile</option>${albums.map((album) => `<option value="${album.id}" ${pageState.cmp.share === album.id ? 'selected' : ''}>${escapeHtml(album.name)}</option>`).join('')}</select></label>`,
                done: (imageItems, share) => {
                    const album = share && findAlbum(share);
                    const ps = imageItems.map((imageItem, index) => ({
                        id: 'u' + Date.now() + index,
                        src: imageItem.src,
                        ar: imageItem.ar,
                        cap: imageItem.cap || 'New post',
                        loc: pageState.me.city,
                        date: 'Today',
                        likes: 0,
                        people: imageItem.people || [],
                        fresh: true
                    }));
                    pageState.posts.unshift(...ps);
                    if (album) ps.forEach((photoRecord) => sharePostToGallery(photoRecord, album));
                    pageState.ptab = 'posts';
                    refreshPage();
                    setTimeout(() => ps.forEach((photoRecord) => delete photoRecord.fresh), 1500);
                    showToast(
                        album ? `Posted · also in “${album.name}”` : 'Posted to your profile',
                        'camera'
                    );
                }
            });
        };

        actionHandlers.pnew = chooseProfilePhotos;

        actionHandlers.pavatar = chooseProfileAvatar;

        actionHandlers.popen = openProfilePhoto;

        actionHandlers.ptag = openTaggedPhoto;

        actionHandlers.lbdel = deleteCurrentPhoto;

        renderSharingDialog = () => {
            const value = pageState.psh,
                single = !!value.post;
            return `<div class="row sp"><h3 style="font-size:1.8rem">${single ? 'Share to a Gather' : 'Add to ' + escapeHtml(findAlbum(value.a).name)}</h3><button class="chip" data-act="close">${icon('x')}</button></div>
 ${
 single
     ? `<p class="sm mut mt8">Pick the gallery this photo should join.</p><div class="col mt16" style="gap:10px">${albums.map((album) => `<button class="contact" data-act="pshto" data-a="${album.id}" style="text-align:left"><div style="width:54px;height:54px;border-radius:14px;overflow:hidden;position:relative;flex:none">${photo(album.ph, { w: 120, style: 'position:absolute;inset:0' })}</div><div><b>${escapeHtml(album.name)}</b><div class="xs mut">${album.date} · ${album.photos.length} photos</div></div></button>`).join('')}</div>`
     : `<p class="sm mut mt8">Pick from your posts — they join the shared gallery with your name on them.</p><div class="thumbs mt16" style="max-height:40vh;overflow:auto;padding:4px">${pageState.posts.map((photoRecord) => `<button class="${value.sel.includes(photoRecord.id) ? 'on' : ''}" data-act="pshpick" data-id="${photoRecord.id}">${renderPhotoImage(photoRecord, { w: 200 })}</button>`).join('')}</div><button class="btn blk l mt16" data-act="pshgo" ${value.sel.length ? '' : 'disabled'}>${icon('check')}Add ${value.sel.length || ''} to gallery</button>`
}`;
        };

        refreshSharingDialog = () => {
            const dialog = queryElement('.modal');
            if (dialog) dialog.innerHTML = renderSharingDialog();
        };

        actionHandlers.pshare = choosePostsForAlbum;

        actionHandlers.pshpick = toggleSharingSelection;

        actionHandlers.pshgo = shareSelectedPosts;

        actionHandlers.lbshare = shareCurrentPhoto;

        actionHandlers.pshto = sharePostToSelectedAlbum;

        actionHandlers.editprof = editProfile;

        actionHandlers.saveprof = saveProfileChanges;
    }

    function configureSubscriptionFeatures() {

            /* ---------- SUBSCRIPTION ---------- */
        pageViews.subscription = renderSubscriptionPage;

        if (saved?.profile) pageState.me = saved.profile;

        if (saved?.posts) pageState.posts = saved.posts;

        if (saved?.settings) pageState.settings = saved.settings;

        if (saved?.subscription) pageState.subscription = saved.subscription;

        pageState.settings = pageState.settings || {};

        pageState.subscription = pageState.subscription || {};

        currentUserName = pageState.me.name;

        people.me.name = pageState.me.name;
    }

    function configureBrowserPersistence() {

        saveChanges = scheduleMemoriesSave;

        originalRefresh = refreshGallery;

        refreshGallery = (...args) => {
            originalRefresh(...args);
            saveChanges();
            decorate();
        };

        actionHandlers.close = closeDialogFromButton;

        actionHandlers.pavatar = chooseDurableProfileAvatar;

        saveProfile = actionHandlers.saveprof;

        actionHandlers.saveprof = saveProfileAndNavigation;

        actionHandlers.tog = saveSettingChange;

        actionHandlers.notify = persistSubscriptionInterest;

        actionHandlers.gshare = copyGalleryPageLink;
    }

    async function configurePageRendering() {

        renderPage = () => {
            if (
                pageMode === 'gallery' &&
                requestedAlbum &&
                !albums.some((album) => album.id === requestedAlbum)
            ) {
                content.innerHTML =
                    '<div class="page wrap"><h2>Gallery not found</h2><a class="btn mt24" href="../archive/archive.html">Open archive</a></div>';
                return;
            }
            if (pageMode === 'gallery' && !albums.length) {
                content.innerHTML =
                    '<div class="page wrap"><h2>No memories yet</h2><a class="btn mt24" href="../rooms/rooms.html">Open rooms</a></div>';
                return;
            }
            content.innerHTML = pageViews[pageMode](
                requestedAlbum || (pageMode === 'gallery' ? 'a2' : undefined)
            );
            content.classList.add('memoryContent');
            if (pageMode === 'gallery') pageInitializers.gallery(pageState.ga);
            decorate();
            if (pageMode === 'subscription' && pageState.subscription.notify) {
                const button = content.querySelector('[data-act=notify]');
                if (button) {
                    button.textContent = 'You’re on the list';
                    button.disabled = true;
                }
            }
            saveChanges();
        };

        document.addEventListener('click', handleMemoryActionClick);

        document.addEventListener('input', (event) => {
            if (event.target.closest('[data-in]')) saveChanges();
        });

        document.addEventListener('drop', () => setTimeout(saveChanges, 120));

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

    /* ---------- Image loading: selection, reading, and dimensions ---------- */
    async function readSelectedImageFiles(files) {
        const imageRequests = [];
        for (const file of files) {
            if (!file.type.startsWith('image/')) continue;
            if (imageRequests.length === 24) break;
            imageRequests.push(readSingleImageFile(file));
        }
        // Independent files can load together; Promise.all preserves selection order.
        return Promise.all(imageRequests);
    }

    async function readSingleImageFile(file) {
        const imageSource = await readImage(file);
        const imageRatio = await measureImageAspectRatio(imageSource);
        return {
            src: imageSource,
            ar: clamp(imageRatio, 0.65, 1.8),
            name: file.name.replace(/\.[^.]+$/, '').replace(/[-_]+/g, ' ').slice(0, 40)
        };
    }

    function measureImageAspectRatio(imageSource) {
        // Image dimensions are available only after the browser finishes decoding it.
        return new Promise(function (resolve) {
            const image = new Image();
            image.onload = function () { resolve(image.naturalWidth / image.naturalHeight); };
            image.onerror = function () { resolve(1); };
            image.src = imageSource;
        });
    }

    /* ---------- Temporary preview state ---------- */
    function scheduleMemoriesSave() { /* Preview only; refresh restores the examples. */ }

    async function handleMemoryActionClick(event) {
        const button = event.target.closest('[data-act]');
        if (!button || button.disabled) return;
        const handleAction = actionHandlers[button.dataset.act];
        if (!handleAction) return;
        try {
            await handleAction(button, event);
            saveChanges();
            decorate();
        } catch (error) {
            console.error(error);
            showToast('That change could not be saved');
        }
    }


    function renderGalleryWall(album, galleryWall) {
        galleryWall.innerHTML = renderGalleryItems(album);
        applyGalleryAppearance(album);
    }

    initializePage();
})();
