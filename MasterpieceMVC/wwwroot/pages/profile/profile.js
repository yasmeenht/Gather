/* Gather profile — reference markup and styles are preserved.
 * Sections: server data and startup, visual helpers, uploads and composer,
 * lightbox, profile tabs and actions, delegated events.
 * Short record keys (cap, loc, k, ar) belong to the shared album data format.
 */
(function initializeGatherProfilePage() {
  'use strict';

  // This function runs once and keeps page variables separate from other scripts.

  const content = document.querySelector('#app');
  let roomData, people, albums;
  // Keys match existing data-act attributes; function names describe what each action does.
  const actionHandlers = {};
  const profileState = {
    me: {},
    savedPlaces: []
  };
  let returnFocus;
  const repository = {
    async json(url) {
      const response = await fetch(url, {headers:{Accept:'application/json','X-Requested-With':'XMLHttpRequest'}});
      if (response.status === 401) {
        location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
        throw new Error('Please sign in again.');
      }
      if (!response.ok) throw Object.assign(new Error('We couldn’t load this data.'), {status: response.status});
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
    const pageName = parts[0];
    const recordId = parts[1];
    const pagePath = paths[pageName] || '../dashboard/dashboard.html';
    if (!recordId) return pagePath;
    let parameterName = 'room';
    if (pageName === 'gallery') parameterName = 'archive';
    return pagePath + '?' + parameterName + '=' + encodeURIComponent(recordId);
  }
  function closeModal() {
    if (document.querySelector('.scrim [data-act="cmpdone"]')) {
      for (const item of profileState.composer?.items || []) URL.revokeObjectURL(item.src);
      profileState.composer = null;
    }
    document.querySelector('.scrim')?.remove();
    document.body.style.overflow = '';
    returnFocus?.focus();
  }
  async function loadNavbar() {
    const navbar = document.createElement('div');
    navbar.className = 'nav';
    navbar.innerHTML = '<div class="bar"><a class="brand" href="/start"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
    navbar.querySelectorAll('.nav-links a').forEach(link => {
      const text = link.textContent.trim();
      const active = text === 'Profile';
      link.classList.toggle('on', active);
      if (active) {
        link.setAttribute('aria-current', 'page');
      } else {
        link.removeAttribute('aria-current');
      }
    });
    const profile = navbar.querySelector('.av');
    if (profile) {
      profile.textContent = initials(profileState.me.name);
      if (profileState.me.avatar) profile.innerHTML = '<img src="' + escapeHtml(profileState.me.avatar) + '" alt="">';
    }
    document.querySelector('#dashboardNavbar').replaceChildren(navbar);
  }
  /* ================= Startup and album data ================= */
  async function initializeProfile() {
    try {
      await loadProfileData();
      profileState.selectedTab = 'posts';
      profileState.highlightIds = albums.slice(0, 2).map(album => album.id);
      renderProfile();
      await loadNavbar();
    } catch (error) {
      console.error(error);
      content.innerHTML = '<div class="page wrap"><h2>Gather</h2><p class="mt16" role="alert">We couldn’t load your profile.</p><button class="btn mt24" onclick="location.reload()">Try again</button></div>';
    }
  }

  async function loadProfileData() {
    const [roomsData, profile, tagged] = await Promise.all([
      // Admins never join rooms (D5): the room API answers 403, so their profile simply has no albums.
      repository.json('/api/rooms').catch(error => {
        if (error.status === 403) return {rooms: [], people: {}, photos: {}};
        throw error;
      }),
      repository.json('/api/me'), repository.json('/api/me/tagged-posts')
    ]);
    roomData = roomsData;
    people = roomData.people;
    for (const room of roomData.rooms) {
      for (const member of room.members || []) people[member.id] ||= member;
    }
    photoCatalog = roomData.photos;
    albums = roomsData.rooms.filter(room => room.stage === 'done' &&
      room.members.some(member => member.id === 'me' && member.joined))
      .map(room => createAlbumFromCompletedRoom(room, 'a-' + room.id))
      .sort(compareAlbumDates);
    profileState.tagged = tagged.map(photo => ({...photo, src:photo.url, g:albums.find(album=>album.id==='a-'+photo.roomId)}));
    applyProfile(profile);
  }

  function applyProfile(data) {
    profileState.me = {...data.profile, tags:data.interests};
    profileState.savedPlaces = data.savedPlaces;
    profileState.settings = data.settings;
    profileState.posts = data.posts.map(post => ({...post, id:String(post.id), src:post.url}));
    people.me.name = profileState.me.name;
  }

  async function reloadProfile(animatePosts = false) {
    const previousIds = new Set(profileState.posts.map(post => post.id));
    applyProfile(await repository.json('/api/me'));
    if (animatePosts) {
      const added = profileState.posts.filter(post => !previousIds.has(post.id));
      added.forEach(post => post.fresh = true);
      setTimeout(() => added.forEach(post => delete post.fresh), 1500);
    }
    refreshProfile();
    await loadNavbar();
  }

  function compareAlbumDates(firstAlbum, secondAlbum) {
    return new Date(secondAlbum.date) - new Date(firstAlbum.date);
  }

  function createAlbumFromCompletedRoom(room, albumId) {
    const completedDate = new Date(room.completedAt || room.endDate);
    const dateText = new Intl.DateTimeFormat('en-GB', {
      day: 'numeric', month: 'short', year: 'numeric'
    }).format(completedDate);
    const monthText = new Intl.DateTimeFormat('en-GB', {
      month: 'short', year: 'numeric'
    }).format(completedDate);
    let placeName = room.name;
    if (room.archive && room.archive.place) placeName = room.archive.place;
    if (room.finalPlan && room.finalPlan.name) placeName = room.finalPlan.name;
    let location = room.area;
    if (room.finalPlan && room.finalPlan.area) location = room.finalPlan.area;

    let photoKey = 'friends1';
    const roomType = roomData.types[room.type];
    if (roomType && roomType.ph) photoKey = roomType.ph;
    let winnerIndex = room.winner;
    if (winnerIndex === undefined || winnerIndex === null) winnerIndex = 0;
    if (room.recommendations) {
      const winningRecommendation = room.recommendations[winnerIndex];
      if (winningRecommendation && winningRecommendation.ph) photoKey = winningRecommendation.ph;
    }
    const memberIds = [];
    for (const member of room.members) if (member.joined) memberIds.push(member.id);
    return {
      id: albumId, name: room.name, type: room.type, place: placeName,
      location, date: dateText, mon: monthText, ph: photoKey,
      members: memberIds, note: 'Just happened — add the first memory.', photos: []
    };
  }

  /* ================= GATHER — core ================= */
  // Escape text before inserting it into markup, so captions remain text, not HTML.
  const escapeHtml = value => String(value ?? '').replace(/[&<>"]/g, character => ({
    '&': '&amp;',
    '<': '&lt;',
    '>': '&gt;',
    '"': '&quot;'
  })[character]);
  function initials(fullName) {
    let nameInitials = '';
    for (const word of fullName.split(' ')) {
      if (word.length > 0) nameInitials += word[0];
    }
    return nameInitials.slice(0, 2).toUpperCase();
  }

  /* ---------- icons ---------- */
  const iconPaths = window.GatherArt.iconPaths;
  const icon = (iconName, className = '') => `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;

  /* ---------- photography ---------- */
  /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
  let photoCatalog;
  const fallbackArtwork = window.GatherArt.fallbackArtwork;
  function artSvg(kind) {
    return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind] || fallbackArtwork.hills}</svg>`;
  }
  const unsplashUrl = (id, width) => `https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;
  function photo(photoKey, options = {}) {
    const photoDetails = photoCatalog[photoKey] || photoCatalog.hike1;
    const photoId = photoDetails[0];
    const artworkKind = photoDetails[1];
    const gradientStart = photoDetails[2];
    const gradientEnd = photoDetails[3];
    const className = options.cls || '';
    const width = options.w || 800;
    let localClass = '';
    let localStyle = '';
    let artworkMarkup = '';
    let imageMarkup = '';
    if (photoId === 'LOCAL') {
      // Embedded reference photos use the existing CSS background and crop settings.
      localClass = 'local';
      localStyle = '--local:var(--hero);--bp:' + photoDetails[4] + ';--zoom:' + photoDetails[5] + ';';
    } else {
      // Keep the illustration underneath: it stays visible if the remote image fails.
      artworkMarkup = '<div class="art">' + artSvg(artworkKind) + '</div>';
      imageMarkup = `<img src="${unsplashUrl(photoId, width)}" alt="${escapeHtml(options.alt || '')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`;
    }
    let extraAttributes = '';
    if (options.attr) extraAttributes = ' ' + options.attr;
    return `<div class="ph ${className} ${localClass}" style="--g1:${gradientStart};--g2:${gradientEnd};${localStyle}${options.style || ''}"${extraAttributes}>
   ${artworkMarkup}
   ${imageMarkup}${options.inner || ''}</div>`;
  }
  function renderAvatar(member, className = '', extraAttributes = '') {
    let avatarContents = initials(member.name);
    if (member.id === 'me' && profileState.me.avatar) {
      avatarContents = '<img src="' + escapeHtml(profileState.me.avatar) + '" alt="">';
    }
    return `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extraAttributes}>${avatarContents}</span>`;
  }

  const findAlbum = id => albums.find(album => album.id === id) || albums[0];
  function showToast(message) {
    document.querySelector('.toast')?.remove();
    const node = document.createElement('div');
    node.className = 'toast';
    node.role = 'status';
    node.textContent = message;
    document.body.append(node);
    setTimeout(() => node.remove(), 3000);
  }
  function openModal(markup) {
    closeModal();
    returnFocus = document.activeElement;
    const node = document.createElement('div');
    node.className = 'scrim';
    node.innerHTML = '<div class="modal" role="dialog" aria-modal="true">' + markup + '</div>';
    document.body.append(node);
    document.body.style.overflow = 'hidden';
    node.addEventListener('click', event => {
      if (event.target === node) closeModal();
    });
    node.querySelector('input,textarea,button,a')?.focus();
    return node;
  }
  function refreshProfile() {
    renderProfile();
  }

  /* ================= shared helpers: files, photos, inputs ================= */
  const inputHandlers = {};
  /* ================= Image selection and loading ================= */
  function chooseImageFiles(onFilesChosen, allowMultiple = true) {
    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.accept = 'image/*';
    fileInput.multiple = allowMultiple;
    fileInput.addEventListener('change', handleImageSelection);
    fileInput.click();

    async function handleImageSelection() {
      if (fileInput.files.length === 0) return;
      try {
        await onFilesChosen(fileInput.files);
      } catch (error) {
        console.error(error);
        showToast(error.message || 'Those photos could not be loaded');
      }
    }
  }

  function measureImageAspectRatio(imageSource) {
    // Image dimensions exist only after the browser finishes decoding the image.
    // This promise lets loadSingleImageFile wait for that browser event.
    return new Promise(function (resolve) {
      const image = new Image();
      image.onload = function () {
        resolve(image.naturalWidth / image.naturalHeight);
      };
      image.onerror = function () {
        resolve(1);
      };
      image.src = imageSource;
    });
  }

  async function loadSingleImageFile(file) {
    const imageSource = URL.createObjectURL(file);
    const measuredRatio = await measureImageAspectRatio(imageSource);
    // Existing layouts support this range; preserve it for unusually tall or wide images.
    const aspectRatio = Math.max(0.65, Math.min(1.8, measuredRatio));
    const captionName = file.name.replace(/\.[^.]+$/, '').replace(/[-_]+/g, ' ').slice(0, 40);
    return { file, src: imageSource, ar: aspectRatio, name: captionName };
  }

  async function loadImageFiles(files) {
    const imageRequests = [];
    for (const file of files) {
      if (imageRequests.length === 24) break;
      imageRequests.push(loadSingleImageFile(file));
    }
    // Decode images together, but retain their selection order in the resulting array.
    return Promise.all(imageRequests);
  }

  function renderPostImage(photoRecord, options = {}) {
    if (!photoRecord.src) return photo(photoRecord.k, options);
    return `<div class="ph ${options.cls || ''}" style="${options.style || ''}"><img class="ok" src="${escapeHtml(photoRecord.src)}" alt="${escapeHtml(photoRecord.cap || '')}" loading="lazy"></div>`;
  }

  function photoAspectRatio(photoRecord) {
    if (photoRecord.ar) return photoRecord.ar;
    if (photoRecord.lay === 'ls') return 1.5;
    if (photoRecord.lay === 'p') return 0.8;
    return 1;
  }

  /* composer modal (used by gallery + profile) */
  /* ================= Post composer ================= */
  function openPostComposer(imageItems) {
    let title = 'New post';
    if (imageItems.length > 1) title = 'New posts';
    profileState.composer = {
      title, cta: 'Post to my profile', items: imageItems
    };
    openModal(renderPostComposer());
  }

  const renderPostComposer = () => {
    const options = profileState.composer,
      count = options.items.length;
    return `<div class="row sp">
<h3 style="font-size:2rem">${options.title}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
<p class="sm mut mt8">${count} photo${count > 1 ? 's' : ''} ready. Give each a caption — you can change everything later.</p>
 <div class="cmp mt16">${options.items.map((imageItem, index) => `<div class="cmpi" style="--i:${index}">
<div class="tb" style="--r:${[-3, 2, -1, 3][index % 4]}deg">
<div class="ph"><img class="ok" src="${imageItem.src}" alt=""></div><button data-act="cmprm" data-i="${index}" aria-label="Remove">${icon('x')}</button></div><input class="in" data-in="cmpcap" data-i="${index}" value="${escapeHtml(imageItem.cap)}" maxlength="60" placeholder="Caption (optional)"></div>`).join('')}</div>
 <div class="row mt16"><button class="chip" data-act="cmpmore">${icon('plus')}Add more</button></div><button class="btn blk l mt16" data-act="cmpdone" ${count ? '' : 'disabled'}>${icon('check')}${options.cta}</button>`;
  };
  const refreshPostComposer = () => {
    const composerDialog = document.querySelector('.modal');
    if (composerDialog) composerDialog.innerHTML = renderPostComposer();
  };
  inputHandlers.cmpcap = item => {
    profileState.composer.items[Number(item.dataset.i)].cap = item.value;
  };
  actionHandlers.cmprm = button => {
    const [removed] = profileState.composer.items.splice(Number(button.dataset.i), 1);
    if (removed) URL.revokeObjectURL(removed.src);
    if (profileState.composer.items.length > 0) {
      refreshPostComposer();
    } else {
      closeModal();
    }
  };
  async function addMoreComposerPhotos(files) {
    const imageItems = await loadImageFiles(files);
    for (const imageItem of imageItems) {
      imageItem.cap = imageItem.name;
      profileState.composer.items.push(imageItem);
    }
    refreshPostComposer();
  }

  function chooseMoreComposerPhotos() {
    chooseImageFiles(addMoreComposerPhotos);
  }

  async function publishComposedPosts(button) {
    const composer = profileState.composer;
    button.disabled = true;
    try {
      while (composer.items.length) {
        const item = composer.items[0];
        const data = new FormData();
        data.append('file', item.file);
        data.append('caption', item.cap);
        data.append('location', profileState.me.city || '');
        await gatherUpload('/api/me/posts', data);
        composer.items.shift();
        URL.revokeObjectURL(item.src);
      }
      closeModal();
      profileState.selectedTab = 'posts';
      await reloadProfile(true);
      showToast('Posted to your profile');
    } catch (error) {
      if (profileState.composer === composer) refreshPostComposer();
      throw error;
    } finally {
      button.disabled = false;
    }
  }

  actionHandlers.cmpmore = chooseMoreComposerPhotos;
  actionHandlers.cmpdone = publishComposedPosts;

  /* lightbox */
  let lightboxState = null;
  function openLightbox(items, index, isProfilePost = false) {
    closeLightbox(true);
    lightboxState = {
      items,
      selectedIndex: index,
      isProfilePost
    };
    const element = document.createElement('div');
    element.className = 'lb';
    element.id = 'lb';
    element.innerHTML = `<div class="lbbg"></div><button class="chip lbx" data-act="lbclose" aria-label="Close">${icon('x')}</button><button class="lbnav prev" data-act="lbnav" data-d="-1" aria-label="Previous">${icon('back')}</button><button class="lbnav next" data-act="lbnav" data-d="1" aria-label="Next">${icon('arrow')}</button>
<div class="lbst"></div>
<div class="lbth">${items.map((photoRecord, key) => `<button data-act="lbgo" data-i="${key}" aria-label="Photo ${key + 1}">${renderPostImage(photoRecord, {
      w: 120
    })}</button>`).join('')}</div>`;
    document.body.appendChild(element);
    document.body.style.overflow = 'hidden';
    let touchStartX = 0;
    element.addEventListener('touchstart', event => {
      touchStartX = event.touches[0].clientX;
    }, {
      passive: true
    });
    element.addEventListener('touchend', event => {
      const swipeDistance = event.changedTouches[0].clientX - touchStartX;
      if (Math.abs(swipeDistance) <= 60) return;
      if (swipeDistance < 0) moveLightboxPhoto(1);
      else moveLightboxPhoto(-1);
    });
    renderLightboxPhoto(0);
  }
  function renderLightboxPhoto(direction) {
    const items = lightboxState.items;
    const index = lightboxState.selectedIndex;
    const photoRecord = items[index];
    const element = document.querySelector('#lb');
    let animationClass = '';
    if (direction < 0) animationClass = 'l';
    else if (direction > 0) animationClass = 'r';
    const fallbackPhoto = photoCatalog[photoRecord.k] || photoCatalog.hike1;
    if (photoRecord.src) {
      element.querySelector('.lbbg').style.backgroundImage = `url(${JSON.stringify(String(photoRecord.src))})`;
    } else {
      element.querySelector('.lbbg').style.backgroundImage = `linear-gradient(135deg,${fallbackPhoto[2]},${fallbackPhoto[3]})`;
    }
    element.querySelector('.lbst').innerHTML = `<figure class="lbf ${animationClass}" style="--ar:${photoAspectRatio(photoRecord)};--r:${[-1.5, 1.2, -0.8][index % 3]}deg">
<div class="lbimg">${renderPostImage(photoRecord, {
      w: 1400
    })}</div><input class="lbcap" data-post-caption ${lightboxState.isProfilePost?'':'readonly'} value="${escapeHtml(photoRecord.cap || '')}" placeholder="Add a caption…" maxlength="60" aria-label="Caption"></figure>
  <div class="lbmeta">${photoRecord.loc ? `<span class="chip sm lil">${icon('pin')}${escapeHtml(photoRecord.loc)}</span>` : ''}${photoRecord.date ? `<span class="chip sm">${icon('cal')}${escapeHtml(photoRecord.date)}</span>` : ''}${(photoRecord.people || []).map(count => `<span class="chip sm but">${escapeHtml(count)}</span>`).join('')}<button class="lbheart ${photoRecord.liked ? 'on' : ''}" data-act="lbheart" aria-label="Like" ${lightboxState.isProfilePost?'':'disabled'}>${icon('heart')}</button>${renderLightboxActions()}<span class="chip sm ink">${index + 1} / ${items.length}</span></div>`;
    element.querySelectorAll('.lbth button').forEach((b, key) => {
      b.classList.toggle('on', key === index);
      if (key === index) b.scrollIntoView({
        inline: 'center',
        block: 'nearest'
      });
    });
  }
  function renderLightboxActions() {
    if (!lightboxState.isProfilePost) return '';
    return '<button class="chip sm" data-act="lbshare">' + icon('ticket') + 'Share to a Gather</button><button class="chip sm coral" data-act="lbdel" aria-label="Delete post">' + icon('trash') + '</button>';
  }

  function closeLightbox(silent = false) {
    const lightboxElement = document.querySelector('#lb');
    if (!lightboxElement) return;
    lightboxElement.remove();
    document.body.style.overflow = '';
    const wasProfilePost = lightboxState && lightboxState.isProfilePost;
    lightboxState = null;
    // Posts can be edited here, so refresh their cards when returning to the profile.
    if (!silent && wasProfilePost) refreshProfile();
  }

  function moveLightboxPhoto(direction) {
    if (!lightboxState) return;
    let nextIndex = lightboxState.selectedIndex + direction;
    const photoCount = lightboxState.items.length;
    // Wrap at either end so arrows and touch swipes cycle through the whole album.
    if (nextIndex < 0) nextIndex = photoCount - 1;
    if (nextIndex >= photoCount) nextIndex = 0;
    lightboxState.selectedIndex = nextIndex;
    renderLightboxPhoto(direction);
  }

  function selectLightboxThumbnail(button) {
    const selectedIndex = Number(button.dataset.i);
    if (selectedIndex === lightboxState.selectedIndex) return;
    let direction = -1;
    if (selectedIndex > lightboxState.selectedIndex) direction = 1;
    lightboxState.selectedIndex = selectedIndex;
    renderLightboxPhoto(direction);
  }

  document.addEventListener('change', async event => {
    const input = event.target.closest('[data-post-caption]');
    if (!input || !lightboxState?.isProfilePost) return;
    const post = lightboxState.items[lightboxState.selectedIndex];
    try {
      await gatherPut('/api/me/posts/' + post.id, {caption:input.value});
      post.cap = input.value;
    } catch(error) {
      input.value = post.cap || '';
      showToast(error.message);
    }
  });
  actionHandlers.lbclose = closeLightboxFromButton;
  actionHandlers.lbnav = moveLightboxFromButton;
  actionHandlers.lbgo = selectLightboxThumbnail;

  function closeLightboxFromButton() {
    closeLightbox();
  }
  function moveLightboxFromButton(button) {
    moveLightboxPhoto(Number(button.dataset.d));
  }

  actionHandlers.lbheart = async button => {
    if (!lightboxState?.isProfilePost) return;
    const photoRecord = lightboxState.items[lightboxState.selectedIndex];
    button.disabled = true;
    try {
      const result = await gatherPost('/api/me/posts/' + photoRecord.id + '/like',{liked:!photoRecord.liked});
      photoRecord.liked = result.liked;
      photoRecord.likes = result.count;
    } finally { button.disabled = false; }
    button.classList.toggle('on', photoRecord.liked);
    if (photoRecord.liked) {
      const rootElement = button.getBoundingClientRect();
      for (let key = 0; key < 7; key++) {
        const heartElement = document.createElement('span');
        heartElement.className = 'fh';
        heartElement.textContent = ['❤️', '💛', '💙', '✨'][key % 4];
        heartElement.style.left = rootElement.left + rootElement.width / 2 - 10 + 'px';
        heartElement.style.top = rootElement.top + 'px';
        heartElement.style.setProperty('--dx', Math.random() * 120 - 60 + 'px');
        heartElement.style.animationDelay = key * 70 + 'ms';
        document.body.appendChild(heartElement);
        setTimeout(() => heartElement.remove(), 1700);
      }
    }
  };
  document.addEventListener('click', event => {
    if (event.target.id === 'lb' || event.target.classList && event.target.classList.contains('lbst')) closeLightbox();
  });
  function handleLightboxKeyboard(event) {
    if (!lightboxState) return;
    if (event.key === 'Escape') {
      closeLightbox();
      return;
    }
    const focusedTag = document.activeElement.tagName;
    // Let left/right arrows move the caret while someone edits a caption.
    if (focusedTag === 'INPUT' || focusedTag === 'TEXTAREA') return;
    if (event.key === 'ArrowRight') moveLightboxPhoto(1);
    if (event.key === 'ArrowLeft') moveLightboxPhoto(-1);
  }
  document.addEventListener('keydown', handleLightboxKeyboard);

  // File drops use the same composer as the New post button.
  document.addEventListener('dragover', event => {
    if (!document.querySelector('#pprof')) return;
    if ([...(event.dataTransfer?.types || [])].includes('Files')) event.preventDefault();
  });
  document.addEventListener('drop', event => {
    const files = event.dataTransfer?.files;
    if (!files?.length || !document.querySelector('#pprof')) return;
    event.preventDefault();
    createPostsFromFiles(files).catch(error => {
      console.error(error);
      showToast(error.message || 'Those photos could not be loaded');
    });
  });

  /* ================= PROFILE ================= */
  function taggedPhotos() {
    return profileState.tagged;
  }

  /* ================= Profile tab markup ================= */
  function renderPostsTab() {
    let postCards = '';
    for (let index = 0; index < profileState.posts.length; index++) {
      postCards += renderPostCard(profileState.posts[index], index);
    }
    // Q13: with no photos yet, the upload tile is a short strip instead of a big empty square.
    return '<div class="pgrid' + (profileState.posts.length ? '' : ' empty') + '"><button class="pt up" data-act="pnew">' + icon('upload') + '<div>Add photos from your Gathers<div class="xs" style="font-weight:500">tap, or drop files here</div></div></button>' + postCards + '</div>';
  }

  function renderPostCard(post, index) {
    let sizeClass = '';
    let entranceClass = '';
    let galleryBadge = '';
    const likeCount = post.likes;
    if (profileState.posts.length > 3 && index % 9 === 0) sizeClass = 'big';
    if (post.fresh) entranceClass = 'fresh';
    if (post.gather) {
      const sharedAlbum = findAlbum(post.gather);
      galleryBadge = '<span class="chip sm but gtag">' + icon('ticket') + escapeHtml(sharedAlbum.name) + '</span>';
    }
    return `<figure class="pt ${sizeClass} ${entranceClass}" data-act="popen" data-i="${index}">${renderPostImage(post, { cls: 'zoom', w: 700 })}${galleryBadge}<figcaption class="ov2">
<div class="hand">${escapeHtml(post.cap)}</div><span>${icon('heart')}${likeCount}<i style="font-style:normal;opacity:.7;margin-left:6px">${escapeHtml(post.loc || '')}</i></span></figcaption></figure>`;
  }

  function renderTaggedTab() {
    const taggedPhotoList = taggedPhotos();
    return `<p class="hand" style="font-size:2rem;color:var(--cob-d);margin-bottom:16px">photos your friends tagged you in</p>
<div class="pgrid">${taggedPhotoList.map((photoRecord, index) => `<figure class="pt" data-act="ptag" data-i="${index}">${renderPostImage(photoRecord, {
      cls: 'zoom',
      w: 600
    })}<span class="chip sm but gtag">${icon('ticket')}${escapeHtml(photoRecord.g?.name || 'Shared gallery')}</span>
<figcaption class="ov2">
<div class="hand">${escapeHtml(photoRecord.cap)}</div></figcaption></figure>`).join('') || '<p class="mut">Nothing yet.</p>'}</div>`;
  }
  function renderSettingsTab() {
    return `<div class="grid g2" style="gap:24px;align-items:start">
<div class="col" style="gap:24px">
<div class="card">
<div class="row sp">
<h3>Saved places</h3><div class="row g8"><span class="sm mut">${profileState.savedPlaces.length} saved</span><button class="btn s w" data-act="savedplaces">Manage</button></div></div>
<div class="grid g4 mt16" style="gap:12px">${profileState.savedPlaces.map(place => `<div title="${escapeHtml(place.name+' · '+place.area)}" style="border-radius:20px;overflow:hidden;aspect-ratio:1;position:relative">${photo(place.k, {
      cls: 'zoom',
      w: 300,
      style: 'position:absolute;inset:0'
    })}</div>`).join('')}</div></div></div>
  <div class="card">
<h3>Settings</h3>
<div class="mt16">${[['Push notifications', 'pushEnabled'], ['Email me when it’s my turn', 'emailMyTurn'], ['Show me in friends’ suggestions', 'showInSuggestions']].map(([settingLabel, key]) => `<div class="setrow"><span>${settingLabel}</span><button class="sw ${profileState.settings[key] ? 'on' : ''}" data-act="tog" data-setting="${key}" aria-label="${settingLabel}"></button></div>`).join('')}<div class="setrow"><span>Email</span><span class="mut">${escapeHtml(profileState.me.email)}</span></div>
<div class="setrow"><span>Password</span><a class="link sm" href="#/forgot">Change</a></div>
<div class="setrow"><span>Log out</span><form method="post" action="/account/logout" style="margin:0"><input type="hidden" name="__RequestVerificationToken" value="${escapeHtml(document.querySelector('meta[name="gather-antiforgery"]')?.content || '')}"><button type="submit" class="btn s ghost">Log out</button></form></div></div></div></div>`;
  }
  function renderProfileTab(tabName) {
    if (tabName === 'tagged') return renderTaggedTab();
    if (tabName === 'settings') return renderSettingsTab();
    return renderPostsTab();
  }

  function countFriendsAcrossAlbums() {
    const friendIds = [];
    for (const album of albums) {
      for (const memberId of album.members) {
        if (memberId !== 'me' && !friendIds.includes(memberId)) friendIds.push(memberId);
      }
    }
    return friendIds.length;
  }

  function renderProfileMarkup() {
    const me = profileState.me,
      tab = profileState.selectedTab || 'posts',
      taggedCount = taggedPhotos(),
      friendCount = countFriendsAcrossAlbums();
    // Q13: planning first. Same data, clearer labels.
    const statistics = [[albums.length, albums.length === 1 ? 'Gather' : 'Gathers'], [friendCount, friendCount === 1 ? 'person you plan with' : 'people you plan with'], [profileState.savedPlaces.length, profileState.savedPlaces.length === 1 ? 'saved place' : 'saved places'], [profileState.posts.length, profileState.posts.length === 1 ? 'photo' : 'photos']];
    const profileTabs = [['posts', 'grid', 'Photos', profileState.posts.length], ['tagged', 'tag', 'Photos of you', taggedCount.length], ['settings', 'gear', 'Settings']];
    return `<div class="page" id="pprof">
<div class="wrap">
  <div class="pcov rv z">
<div class="doodle" style="right:30px;top:20px;opacity:.25;color:#fff"><svg width="180" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1"><path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/></svg></div>${profileState.posts.slice(0, 2).map((photoRecord, index) => `<div class="polaroid hide-s fl" style="position:absolute;right:${5 + index * 10}%;top:${index ? 22 : 12}px;width:78px;rotate:${index ? 7 : -6}deg;--i:${index};z-index:2">${renderPostImage(photoRecord, {
      w: 240
    })}<span class="cp" style="font-size:17px">${escapeHtml(photoRecord.cap)}</span></div>`).join('')}</div>
  <div class="ptop">
<div class="pavw">${renderAvatar(people.me, 'xl')}<button class="pcam" data-act="pavatar" aria-label="Change profile picture">${icon('camera')}</button></div>
   <div>
<div class="row sp w g16">
<div>
<h1 style="font-size:clamp(2.2rem,5vw,3.6rem)">${escapeHtml(me.name)}</h1>
<p class="mut" style="margin-top:6px">${[me.user && '@'+me.user,me.city].filter(Boolean).map(escapeHtml).join(' · ')}</p></div>
<div class="row g8 w"><a class="btn w s" href="../messages/messages.html">${icon('mail')}Messages</a><button class="btn w s" data-act="editprof">${icon('gear')}Edit profile</button><button class="btn s" data-act="pnew">${icon('plus')}Add photo</button></div></div>
   <div class="pnums">${statistics.map(count => `<div><b data-count="${count[0]}">0</b><span>${count[1]}</span></div>`).join('')}</div>
<p style="max-width:52ch;font-size:1.05rem">${escapeHtml(me.bio)}</p>
<div class="chips2 mt16">${me.tags.map((item, index) => `<span class="chip ${['but', 'mint', 'lil', 'coral', 'but', 'mint', 'lil'][index % 7]}">${escapeHtml(item)}</span>`).join('')}</div></div></div>
  <div class="hls"><button class="hl1 new" data-act="phighlight" aria-label="Pin a Gather">
<div class="rg2">${icon('plus')}</div>Pin a Gather</button>${albums.filter(album => !profileState.highlightIds || profileState.highlightIds.includes(album.id)).map(album => `<a class="hl1" href="#/gallery/${album.id}">
<div class="rg2">${photo(album.ph, {
      w: 200
    })}</div>${escapeHtml(album.name)}</a>`).join('')}</div>
  <div class="ptabs">
<div>${profileTabs.map(([tabName, iconName, tabLabel, tabCount]) => `<button class="ptab ${tab === tabName ? 'on' : ''}" data-act="ptab" data-k="${tabName}">${icon(iconName)}${tabLabel}${tabCount != null ? `<small>${tabCount}</small>` : ''}</button>`).join('')}</div></div>
  <div id="ptab">${renderProfileTab(tab)}</div></div></div>`;
  }
  function selectProfileTab(button) {
    profileState.selectedTab = button.dataset.k;
    for (const tabButton of document.querySelectorAll('.ptab')) {
      tabButton.classList.toggle('on', tabButton === button);
    }
    document.querySelector('#ptab').innerHTML = renderProfileTab(profileState.selectedTab);
    for (const element of document.querySelectorAll('#ptab .rv')) element.classList.add('vis');
  }
  actionHandlers.phighlight = () => {
    openModal('<div class="row sp"><h3>Pin a Gather to your profile</h3><button class="chip" data-act="close" aria-label="Close">' + icon('x') + '</button></div><p class="mut mt16">Choose a Shared Gallery archive.</p><div class="col mt16" style="gap:12px">' + albums.map(album => '<button class="contact" data-act="phighlightpick" data-a="' + album.id + '"><b>' + escapeHtml(album.name) + '</b><span class="sm mut">' + escapeHtml(album.date) + ' · ' + album.photos.length + ' photos</span></button>').join('') + '</div>');
  };
  actionHandlers.phighlightpick = button => {
    profileState.highlightIds = profileState.highlightIds || albums.slice(0, 2).map(album => album.id);
    if (!profileState.highlightIds.includes(button.dataset.a)) profileState.highlightIds.push(button.dataset.a);
    closeModal(); refreshProfile(); showToast('Highlight selected');
  };
  profileState.highlightIds = null;
  actionHandlers.ptab = selectProfileTab;

  async function createPostsFromFiles(files) {
    const imageItems = await loadImageFiles(files);
    if (imageItems.length === 0) {
      showToast('Choose image files (JPG, PNG, WebP)');
      return;
    }
    for (const imageItem of imageItems) imageItem.cap = imageItem.name;
    openPostComposer(imageItems);
  }

  actionHandlers.pnew = () => chooseImageFiles(createPostsFromFiles);
  function openProfilePost(button) {
    openLightbox(profileState.posts, Number(button.dataset.i), true);
  }

  function openTaggedPhoto(button) {
    openLightbox(taggedPhotos(), Number(button.dataset.i));
  }
  actionHandlers.popen = openProfilePost;
  actionHandlers.ptag = openTaggedPhoto;

  actionHandlers.lbdel = async () => {
    const {
      items,
      selectedIndex: index,
      isProfilePost
    } = lightboxState;
    await gatherDelete('/api/me/posts/' + items[index].id);
    items.splice(index, 1);
    if (!items.length) {
      closeLightbox();
      return;
    }
    openLightbox(items, Math.min(index, items.length - 1), isProfilePost);
    showToast('Post deleted', 'trash');
  };
  actionHandlers.lbshare = async () => {
    const post = lightboxState.items[lightboxState.selectedIndex];
    const galleries = (await repository.json('/api/albums')).filter(album => !album.readOnly);
    closeLightbox(true);
    openModal(`<div class="row sp"><h3>Share to a Gather</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
      <div class="col mt16" style="gap:12px">${galleries.map(album => `<button class="contact" data-act="pshto" data-a="${album.id}" data-id="${post.id}"><b>${escapeHtml(album.name)}</b><span class="sm mut">${escapeHtml(album.date)}</span></button>`).join('') || '<p class="mut">No galleries available.</p>'}</div>`);
  };
  actionHandlers.pshto = async button => {
    button.disabled = true;
    try {
      await gatherPost('/api/albums/' + button.dataset.a + '/photos', {sourcePhotoId:Number(button.dataset.id)});
      closeModal();
      showToast('Shared to the gallery');
    } finally { button.disabled = false; }
  };

  actionHandlers.editprof = async () => {
    const cities = await repository.json('/api/me/cities');
    openModal(`<div class="row sp">
<h3 style="font-size:2rem">Edit profile</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
 <div class="row g16 mt16">${renderAvatar(people.me, 'lg')}<button class="btn s w" data-act="pavatar">${icon('camera')}Change photo</button>${profileState.me.avatar?'<button class="btn s ghost" data-act="removeavatar">Remove photo</button>':''}</div>
 <label class="field mt16"><span>Name</span><input class="in" id="epn" value="${escapeHtml(profileState.me.name)}"></label>
<div class="grid g2" style="gap:12px">
<label class="field"><span>Username</span><input class="in" id="epu" value="${escapeHtml(profileState.me.user)}"></label>
<label class="field"><span>City</span><select class="in" id="epc"><option value="">No city</option>${cities.map(city=>`<option value="${city.id}" ${city.id === profileState.me.cityId ? 'selected' : ''}>${escapeHtml(city.name)}</option>`).join('')}</select></label></div>
 <label class="field"><span>Bio</span><textarea class="in" id="epb" maxlength="160">${escapeHtml(profileState.me.bio)}</textarea></label>
<label class="field"><span>Interests <small class="mut">(comma separated)</small></span><input class="in" id="epi" value="${escapeHtml(profileState.me.tags.join(', '))}"></label><button class="btn blk l" data-act="saveprof">${icon('check')}Save changes</button>`);
  /* ================= Profile editing ================= */
  };

  function profileInput() {
    const {me,settings} = profileState;
    return {fullName:me.name, handle:me.user, bio:me.bio, cityId:me.cityId,
      interests:me.tags, ...settings};
  }

  async function saveProfileChanges(button) {
    const value = selector => document.querySelector(selector).value.trim();
    button.disabled = true;
    try {
      await gatherPut('/api/me', {...profileInput(),
        fullName:value('#epn'), handle:value('#epu') || null, cityId:Number(value('#epc')) || null,
        bio:value('#epb'), interests:value('#epi').split(',').map(interest=>interest.trim()).filter(Boolean)});
      closeModal();
      await reloadProfile();
      showToast('Profile updated');
    } finally { button.disabled = false; }
  }
  actionHandlers.saveprof = saveProfileChanges;

  async function updateAvatarFromFiles(files) {
    const data = new FormData();
    data.append('file', files[0]);
    const result = await gatherUpload('/api/me/avatar', data);
    profileState.me.avatar = result.avatar;
    closeModal();
    refreshProfile();
    await loadNavbar();
    showToast('Profile picture updated');
  }

  actionHandlers.close = closeModal;
  actionHandlers.pavatar = () => chooseImageFiles(updateAvatarFromFiles, false);
  actionHandlers.removeavatar = async () => {
    await gatherDelete('/api/me/avatar');
    closeModal();
    await reloadProfile();
  };

  let savingSettings = false;
  actionHandlers.tog = async button => {
    if (savingSettings) return;
    savingSettings = true;
    try {
      const key = button.dataset.setting;
      await gatherPut('/api/me', {...profileInput(), [key]:!profileState.settings[key]});
      await reloadProfile();
    } finally { savingSettings = false; }
  };

  async function openSavedPlaces(query = '') {
    const choices = await repository.json('/api/me/places?q=' + encodeURIComponent(query));
    const saved = new Set(profileState.savedPlaces.map(place=>place.id));
    openModal(`<div class="row sp"><h3>Saved places</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
      <div class="row g8 mt16"><input class="in" id="savedPlaceQuery" value="${escapeHtml(query)}" placeholder="Search places" aria-label="Search places"><button class="btn s" data-act="searchsaved">Search</button></div>
      <div class="col mt16" style="gap:12px">${choices.map(place=>`<div class="row sp g8"><div><b>${escapeHtml(place.name)}</b><div class="xs mut">${escapeHtml(place.area)}</div></div><button class="btn s w" data-act="togsaveplace" data-id="${place.id}" aria-label="${saved.has(place.id)?'Remove':'Save'} ${escapeHtml(place.name)}">${saved.has(place.id)?'Remove':'Save'}</button></div>`).join('') || '<p class="mut">No live places found.</p>'}</div>`);
  }

  actionHandlers.savedplaces = () => openSavedPlaces();
  actionHandlers.searchsaved = () => openSavedPlaces(document.querySelector('#savedPlaceQuery').value);
  actionHandlers.togsaveplace = async button => {
    button.disabled = true;
    const id = Number(button.dataset.id);
    const url = '/api/me/saved-places/' + id;
    const query = document.querySelector('#savedPlaceQuery').value;
    try {
      if (profileState.savedPlaces.some(place=>place.id===id)) await gatherDelete(url);
      else await gatherPost(url);
      await reloadProfile();
      await openSavedPlaces(query);
    } finally { button.disabled = false; }
  };

  function initializeRenderedElements() {
    document.querySelectorAll('a[href^="#/"]').forEach(link => link.href = destination(link.getAttribute('href')));
    content.querySelectorAll('.rv').forEach(node => node.classList.add('vis'));
    content.querySelectorAll('[data-count]').forEach(node => node.textContent = node.dataset.count);
    content.querySelectorAll('[data-w]').forEach(node => node.style.width = node.dataset.w + '%');
    content.querySelectorAll('.setrow .sw').forEach(button => {
      const key = button.dataset.setting;
      if (key in profileState.settings) button.classList.toggle('on', profileState.settings[key]);
      button.setAttribute('role', 'switch');
      button.setAttribute('aria-checked', button.classList.contains('on'));
    });
  }
  function renderProfile() {
    content.innerHTML = renderProfileMarkup();
    content.classList.add('memoryContent');
    initializeRenderedElements();
  }
  /* ================= Page event listeners ================= */
  async function handleProfileClick(event) {
    const button = event.target.closest('[data-act]');
    if (!button || button.disabled) return;
    const handleAction = actionHandlers[button.dataset.act];
    if (!handleAction) return;
    try {
      await handleAction(button, event);
        initializeRenderedElements();
    } catch (error) {
      showToast(error.message || 'That change could not be saved');
    }
  }

  function handleProfileInput(event) {
    const input = event.target.closest('[data-in]');
    if (!input) return;
    const handleInput = inputHandlers[input.dataset.in];
    if (handleInput) handleInput(input, event);
  }

  function handleModalKeyboard(event) {
    if (event.key === 'Escape') closeModal();
    const dialog = document.querySelector('.modal');
    if (event.key !== 'Tab' || !dialog) return;
    keepFocusInsideDialog(event, dialog);
  }

  function keepFocusInsideDialog(event, dialog) {
    const controls = dialog.querySelectorAll('button:not(:disabled),input,textarea,select,a[href]');
    const firstControl = controls[0];
    const lastControl = controls[controls.length - 1];
    // Keyboard users should stay in an open modal until they close it.
    if (event.shiftKey && document.activeElement === firstControl) {
      event.preventDefault();
      if (lastControl) lastControl.focus();
    } else if (!event.shiftKey && document.activeElement === lastControl) {
      event.preventDefault();
      if (firstControl) firstControl.focus();
    }
  }

  // A single listener also handles controls inserted by a tab, composer, or lightbox.
  // The handler objects are simple action-name lists, not a separate UI framework.
  document.addEventListener('click', handleProfileClick);
  document.addEventListener('input', handleProfileInput);
  document.addEventListener('keydown', handleModalKeyboard);

  initializeProfile();
})();
