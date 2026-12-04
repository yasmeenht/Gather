/* Gather profile — reference markup and styles are preserved.
 * Sections: sample data and startup, visual helpers, uploads and composer,
 * lightbox, profile tabs and actions, preview state and delegated events.
 * Short record keys (cap, loc, k, ar) belong to the shared album data format.
 */
(function initializeGatherProfilePage() {
  'use strict';

  // This function runs once and keeps page variables separate from other scripts.

  const scriptURL = document.currentScript.src;
  const content = document.querySelector('#app');
  let roomData, people, albums;
  // Keys match existing data-act attributes; function names describe what each action does.
  const actionHandlers = {};
  const profileState = {
    me: {},
    savedPlaces: []
  };
  let saveTimer,
    returnFocus;
  // All edits exist only in this page preview.
  const repository = {
    async json(relative) {
      const response = await fetch(new URL(relative, scriptURL), {
        headers: {
          Accept: 'application/json'
        }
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
    const pageName = parts[0];
    const recordId = parts[1];
    const pagePath = paths[pageName] || '../dashboard/dashboard.html';
    if (!recordId) return pagePath;
    let parameterName = 'room';
    if (pageName === 'gallery') parameterName = 'archive';
    return pagePath + '?' + parameterName + '=' + encodeURIComponent(recordId);
  }
  function closeModal() {
    document.querySelector('.scrim')?.remove();
    document.body.style.overflow = '';
    returnFocus?.focus();
  }
  // FileReader is event-based too. This small wrapper lets uploads use async/await.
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
    navbar.innerHTML = '<div class="bar"><a class="brand" href="../home/home.html"><span class="mark"><i></i><i></i><i></i></span>Gather</a><div class="nav-links"><a href="../dashboard/dashboard.html">Dashboard</a><a class="on" aria-current="page" href="../rooms/rooms.html">Rooms</a><a href="../archive/archive.html">Archive</a><a href="../profile/profile.html">Profile</a></div><span style="width:8px"></span><button class="bell" type="button" aria-label="Notifications"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/></svg><s></s></button><a class="btn s" href="../create/create.html"><svg class="ic " viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>New Gather</a><a href="../profile/profile.html" style="padding:0"><span class="av c0">' + (window.gatherCurrentUser?.initials || 'LH') + '</span></a></div>';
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
      profile.textContent = (window.gatherCurrentUser?.name || profileState.me.name || 'Lina Haddad').split(' ').map(word => word[0]).join('').slice(0, 2);
      if (profileState.me.avatar) profile.innerHTML = '<img src="' + profileState.me.avatar + '" alt="">';
    }
    document.querySelector('#dashboardNavbar').replaceChildren(navbar);
  }
  /* ================= Startup and album data ================= */
  async function initializeProfile() {
    try {
      const savedState = await loadProfileData();
      initializeDefaultPosts();
      restoreSavedProfile(savedState);
      profileState.highlightIds = albums.slice(0, 2).map(album => album.id);
      renderProfile();
      await loadNavbar();
    } catch (error) {
      console.error(error);
      content.innerHTML = '<div class="page wrap"><h2>Gather</h2><p class="mt16" role="alert">We couldn’t load this page. Please open this prototype through a local web server.</p><button class="btn mt24" onclick="location.reload()">Try again</button></div>';
    }
  }

  async function loadProfileData() {
    // These files are independent, so fetch them together instead of waiting three times.
    const [roomsData, archiveData, profileData] = await Promise.all([
      repository.json('../../rooms.json'),
      repository.json('../../archive.json'),
      repository.json('../../profile.json')
    ]);
    roomData = window.GatherRoomStore.merge(roomsData);
    people = roomData.people;
    for (const room of roomData.rooms) {
      for (const member of room.members || []) people[member.id] ||= member;
    }
    photoCatalog = roomData.photos;
    const savedState = null;

    // Copy seed data so edits belong to this profile, not the fetched reference object.
    profileState.me = structuredClone(profileData.profile);
    profileState.savedPlaces = profileData.savedPlaces;
    let initialAlbums = archiveData.albums;
    if (savedState && savedState.albums) initialAlbums = savedState.albums;
    albums = buildAlbumsFromRooms(initialAlbums, roomData.rooms);
    return savedState;
  }

  function buildAlbumsFromRooms(initialAlbums, rooms) {
    const mergedAlbums = [];
    for (const album of initialAlbums) {
      const existingIndex = mergedAlbums.findIndex(existingAlbum => existingAlbum.id === album.id);
      if (existingIndex === -1) mergedAlbums.push(album);
      else mergedAlbums[existingIndex] = album;
    }
    for (const room of rooms) {
      if (room.stage !== 'done') continue;
      let albumId = 'a-' + room.id;
      if (room.archive && room.archive.id) albumId = room.archive.id;
      const existingAlbum = mergedAlbums.find(album => album.id === albumId);
      // Keep existing photos when a completed room already has an album.
      if (!existingAlbum) mergedAlbums.push(createAlbumFromCompletedRoom(room, albumId));
    }
    mergedAlbums.sort(compareAlbumDates);
    return mergedAlbums;
  }

  function compareAlbumDates(firstAlbum, secondAlbum) {
    return new Date(secondAlbum.date) - new Date(firstAlbum.date);
  }

  function createAlbumFromCompletedRoom(room, albumId) {
    const completedDate = new Date(room.completedAt || Date.now());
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
    for (const member of room.members) memberIds.push(member.id);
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
  const iconPaths = {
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
    shuffle: '<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
  };
  const icon = (iconName, className = '') => `<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName] || ''}</svg>`;

  /* ---------- photography ---------- */
  /* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
  let photoCatalog;
  const fallbackArtwork = {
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
    friends: '<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
    market: '<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
    picnic: '<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
    castle: '<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
  };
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

  const person = id => people[id] || {
    id,
    name: id,
    c: 0
  };
  function renderAvatar(member, className = '', extraAttributes = '') {
    let avatarContents = initials(member.name);
    if (member.id === 'me' && profileState.me.avatar) {
      avatarContents = '<img src="' + profileState.me.avatar + '" alt="">';
    }
    return `<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extraAttributes}>${avatarContents}</span>`;
  }

  function renderAvatarStack(members, className = '', maximumVisible = 6) {
    let avatarMarkup = '';
    const visibleMembers = members.slice(0, maximumVisible);
    for (let index = 0; index < visibleMembers.length; index++) {
      avatarMarkup += renderAvatar(visibleMembers[index], '', 'style="--i:' + index + '"');
    }
    if (members.length > maximumVisible) {
      avatarMarkup += '<span class="av sm c2" style="margin-left:-9px">+' + (members.length - maximumVisible) + '</span>';
    }
    return '<span class="stack ' + className + '">' + avatarMarkup + '</span>';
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
    scheduleSave();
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
    scheduleSave();
  }
  const albumMembers = album => album.members.map(id => person(id));

  /* ================= shared helpers: files, photos, inputs ================= */
  const inputHandlers = {};
  let currentUserName;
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
        showToast('Those photos could not be loaded');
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
    const imageSource = await readImage(file);
    const measuredRatio = await measureImageAspectRatio(imageSource);
    // Existing layouts support this range; preserve it for unusually tall or wide images.
    const aspectRatio = Math.max(0.65, Math.min(1.8, measuredRatio));
    const captionName = file.name.replace(/\.[^.]+$/, '').replace(/[-_]+/g, ' ').slice(0, 40);
    return { src: imageSource, ar: aspectRatio, name: captionName };
  }

  async function loadImageFiles(files) {
    const imageRequests = [];
    for (const file of files) {
      if (!file.type.startsWith('image/')) continue;
      if (imageRequests.length === 24) break;
      imageRequests.push(loadSingleImageFile(file));
    }
    // Decode images together, but retain their selection order in the resulting array.
    return Promise.all(imageRequests);
  }

  function renderPostImage(photoRecord, options = {}) {
    if (!photoRecord.src) return photo(photoRecord.k, options);
    return `<div class="ph ${options.cls || ''}" style="${options.style || ''}"><img class="ok" src="${photoRecord.src}" alt="${escapeHtml(photoRecord.cap || '')}" loading="lazy"></div>`;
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
      title, cta: 'Post to my profile', items: imageItems, share: ''
    };
    openModal(renderPostComposer());
  }

  function renderAlbumSharingOptions() {
    let albumOptions = '';
    for (const album of albums) {
      let selectedAttribute = '';
      if (profileState.composer.share === album.id) selectedAttribute = 'selected';
      albumOptions += `<option value="${album.id}" ${selectedAttribute}>${escapeHtml(album.name)}</option>`;
    }
    return `<label class="field mt16" style="margin-bottom:0"><span>Also share to a Gather gallery</span><select class="in" data-in="cmpshare"><option value="">Just my profile</option>${albumOptions}</select></label>`;
  }

  const renderPostComposer = () => {
    const options = profileState.composer,
      count = options.items.length;
    return `<div class="row sp">
<h3 style="font-size:2rem">${options.title}</h3><button class="chip" data-act="close">${icon('x')}</button></div>
<p class="sm mut mt8">${count} photo${count > 1 ? 's' : ''} ready. Give each a caption — you can change everything later.</p>
 <div class="cmp mt16">${options.items.map((imageItem, index) => `<div class="cmpi" style="--i:${index}">
<div class="tb" style="--r:${[-3, 2, -1, 3][index % 4]}deg">
<div class="ph"><img class="ok" src="${imageItem.src}" alt=""></div><button data-act="cmprm" data-i="${index}" aria-label="Remove">${icon('x')}</button></div><input class="in" data-in="cmpcap" data-i="${index}" value="${escapeHtml(imageItem.cap)}" placeholder="Caption (optional)"></div>`).join('')}</div>
 ${renderComposerPeople()}${renderAlbumSharingOptions()}<div class="row mt16"><button class="chip" data-act="cmpmore">${icon('plus')}Add more</button></div><button class="btn blk l mt16" data-act="cmpdone" ${count ? '' : 'disabled'}>${icon('check')}${options.cta}</button>`;
  };
  function renderComposerPeople() {
    return profileState.composer.items.map((item, index) => '<fieldset class="field mt16"><legend>Tag people · photo ' + (index + 1) + '</legend><div class="row g8 w">' + Object.values(people).filter(person => person.id !== 'me' && (albums.find(album => album.id === profileState.composer.share)?.members || []).includes(person.id)).map(person => '<label class="chip line"><input type="checkbox" data-tag-photo="' + index + '" value="' + escapeHtml(person.name) + '" ' + ((item.people || []).includes(person.name) ? 'checked' : '') + '> ' + escapeHtml(person.name) + '</label>').join('') + '</div></fieldset>').join('');
  }
  document.addEventListener('change', event => {
    const input = event.target.closest('[data-tag-photo]');
    if (!input) return;
    const item = profileState.composer.items[Number(input.dataset.tagPhoto)];
    item.people = [...document.querySelectorAll('[data-tag-photo="' + input.dataset.tagPhoto + '"]:checked')].map(box => box.value);
  });
  const refreshPostComposer = () => {
    const composerDialog = document.querySelector('.modal');
    if (composerDialog) composerDialog.innerHTML = renderPostComposer();
  };
  inputHandlers.cmpcap = item => {
    profileState.composer.items[Number(item.dataset.i)].cap = item.value;
  };
  inputHandlers.cmpshare = item => {
    profileState.composer.share = item.value;
    profileState.composer.items.forEach(photo => { photo.people = []; });
    refreshPostComposer();
  };
  actionHandlers.cmprm = button => {
    profileState.composer.items.splice(Number(button.dataset.i), 1);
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

  function publishComposedPosts() {
    const composer = profileState.composer;
    closeModal();
    let sharedAlbum = null;
    if (composer.share) sharedAlbum = findAlbum(composer.share);
    const newPosts = [];
    for (let index = 0; index < composer.items.length; index++) {
      const imageItem = composer.items[index];
      newPosts.push({
        id: 'u' + Date.now() + index, src: imageItem.src, ar: imageItem.ar,
        cap: imageItem.cap || 'New post', loc: profileState.me.city,
        date: 'Today', likes: 0, people: imageItem.people || [], fresh: true
      });
    }
    profileState.posts.unshift(...newPosts);
    if (sharedAlbum) {
      for (const post of newPosts) sharePostToGallery(post, sharedAlbum);
    }
    profileState.selectedTab = 'posts';
    refreshProfile();
    // The CSS entrance effect should apply only to newly published posts.
    setTimeout(function clearNewPostAnimation() {
      for (const post of newPosts) delete post.fresh;
    }, 1500);
    if (sharedAlbum) showToast('Posted · also in “' + sharedAlbum.name + '”');
    else showToast('Posted to your profile');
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
      element.querySelector('.lbbg').style.backgroundImage = `url(${photoRecord.src})`;
    } else {
      element.querySelector('.lbbg').style.backgroundImage = `linear-gradient(135deg,${fallbackPhoto[2]},${fallbackPhoto[3]})`;
    }
    element.querySelector('.lbst').innerHTML = `<figure class="lbf ${animationClass}" style="--ar:${photoAspectRatio(photoRecord)};--r:${[-1.5, 1.2, -0.8][index % 3]}deg">
<div class="lbimg">${renderPostImage(photoRecord, {
      w: 1400
    })}</div><input class="lbcap" data-in="lbcap" value="${escapeHtml(photoRecord.cap || '')}" placeholder="Add a caption…" maxlength="60" aria-label="Caption"></figure>
  <div class="lbmeta">${photoRecord.loc ? `<span class="chip sm lil">${icon('pin')}${escapeHtml(photoRecord.loc)}</span>` : ''}${photoRecord.date ? `<span class="chip sm">${icon('cal')}${escapeHtml(photoRecord.date)}</span>` : ''}${(photoRecord.people || []).map(count => `<span class="chip sm but">${escapeHtml(count)}</span>`).join('')}<button class="lbheart ${photoRecord.liked ? 'on' : ''}" data-act="lbheart" aria-label="Like">${icon('heart')}</button>${renderLightboxActions()}<span class="chip sm ink">${index + 1} / ${items.length}</span></div>`;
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

  function updateLightboxCaption(input) {
    const currentPhoto = lightboxState.items[lightboxState.selectedIndex];
    currentPhoto.cap = input.value;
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

  inputHandlers.lbcap = updateLightboxCaption;
  actionHandlers.lbclose = closeLightboxFromButton;
  actionHandlers.lbnav = moveLightboxFromButton;
  actionHandlers.lbgo = selectLightboxThumbnail;

  function closeLightboxFromButton() {
    closeLightbox();
  }
  function moveLightboxFromButton(button) {
    moveLightboxPhoto(Number(button.dataset.d));
  }

  actionHandlers.lbheart = button => {
    const photoRecord = lightboxState.items[lightboxState.selectedIndex];
    photoRecord.liked = !photoRecord.liked;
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
      showToast('Those photos could not be loaded');
    });
  });

  /* ================= PROFILE ================= */
  function initializeDefaultPosts() {
    // Seed values are replaced by saved browser data later in initialization.
    profileState.me.tags = ['Levantine food', 'Sunsets', 'History', 'Quiet terraces', 'Day trips', 'Board games', 'Up to 20 JD'];
    profileState.me.avatar = null;
    profileState.selectedTab = 'posts';
    profileState.posts = [['lanterns', 'Golden hour hoarder', 'Rainbow Street', '3 Oct', 24],
      ['sunset', 'Chasing the last light', 'Umm Qais', '28 Sep', 41],
      ['mezze', 'Dips. So many dips.', 'Downtown', '11 Jul', 18],
      ['hike2', 'Climb to the sunset rock', 'Wadi Rum', '18 Apr', 63],
      ['friends1', 'The usual suspects', 'Amman', '2 May', 35],
      ['picnic', 'Lunch in the shade', 'Ajloun', '23 Aug', 29],
      ['castle', 'Every. Single. Tower.', 'Ajloun Castle', '23 Aug', 52]].map((entry, index) => ({
      id: 'sp' + index,
      k: entry[0],
      cap: entry[1],
      loc: entry[2],
      date: entry[3],
      likes: entry[4],
      people: []
    }));
    }
  function taggedPhotos() {
    const taggedPhotoList = [];
    for (const album of albums) {
      for (const photoRecord of album.photos) {
        const taggedPeople = photoRecord.people || [];
        const isTagged = taggedPeople.includes(currentUserName);
        const isOwnPhoto = photoRecord.by === 'me';
        if (!isTagged || isOwnPhoto) continue;
        // Keep the original gallery record separate from its profile display information.
        const taggedPhoto = { ...photoRecord, date: album.date, g: album };
        taggedPhotoList.push(taggedPhoto);
      }
    }
    return taggedPhotoList;
  }

  function sharePostToGallery(photoRecord, album) {
    if (album.photos.some(entry => entry.from === photoRecord.id)) return false;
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
  /* ================= Profile tab markup ================= */
  function renderPostsTab() {
    let postCards = '';
    for (let index = 0; index < profileState.posts.length; index++) {
      postCards += renderPostCard(profileState.posts[index], index);
    }
    return '<div class="pgrid"><button class="pt up" data-act="pnew">' + icon('upload') + '<div>Add photos<div class="xs" style="font-weight:500">tap, or drop files here</div></div></button>' + postCards + '</div>';
  }

  function renderPostCard(post, index) {
    let sizeClass = '';
    let entranceClass = '';
    let galleryBadge = '';
    let likeCount = post.likes;
    if (profileState.posts.length > 3 && index % 9 === 0) sizeClass = 'big';
    if (post.fresh) entranceClass = 'fresh';
    if (post.liked) likeCount++;
    if (post.gather) {
      const sharedAlbum = findAlbum(post.gather);
      galleryBadge = '<span class="chip sm but gtag">' + icon('ticket') + escapeHtml(sharedAlbum.name) + '</span>';
    }
    return `<figure class="pt ${sizeClass} ${entranceClass}" data-act="popen" data-i="${index}">${renderPostImage(post, { cls: 'zoom', w: 700 })}${galleryBadge}<figcaption class="ov2">
<div class="hand">${escapeHtml(post.cap)}</div><span>${icon('heart')}${likeCount}<i style="font-style:normal;opacity:.7;margin-left:6px">${escapeHtml(post.loc || '')}</i></span></figcaption></figure>`;
  }

  function renderGathersTab() {
    let gatherCards = '';
    for (let index = 0; index < albums.length; index++) {
      gatherCards += renderGatherCard(albums[index], index);
    }
    return '<div class="gcards">' + gatherCards + '</div>';
  }

  function renderGatherCard(album, index) {
  const mine = profileState.posts.filter(photoRecord => photoRecord.gather === album.id).length,
    taggedCount = album.photos.filter(photoRecord => (photoRecord.people || []).includes(currentUserName) && photoRecord.by !== 'me').length;
  return `<div class="card gc1 rv z" style="--i:${index % 2}"><a class="hd" href="#/gallery/${album.id}" style="display:block">${photo(album.ph, {
    cls: 'zoom',
    w: 800
  })}<span class="chip sm but" style="position:absolute;left:14px;top:14px;z-index:4">${icon('pin')}${escapeHtml(album.location)}</span></a>
<div class="bd">
<div class="row sp">
<h3 style="font-size:1.6rem">${escapeHtml(album.name)}</h3><span class="sm mut">${album.date}</span></div>
<p class="hand mt8" style="font-size:1.5rem;color:var(--cob-d)">“${escapeHtml(album.note)}”</p>
  <div class="row sp mt16">${renderAvatarStack(albumMembers(album), 'sm')}<div class="memstrip" style="margin:0">${album.photos.slice(0, 4).map((photoRecord, key) => `<div class="m" style="--r:${[-6, 4, -3, 6][key]}deg">${renderPostImage(photoRecord, {
    w: 160
  })}</div>`).join('')}</div></div>
  <div class="thread"><i></i><span>${mine} of your posts · ${taggedCount} tagged</span><b class="chip sm ink">${album.photos.length} in gallery</b></div>
  <div class="row g8 mt16 w"><a class="btn s" href="#/gallery/${album.id}">${icon('camera')}Open gallery</a><button class="btn s w" data-act="pshare" data-a="${album.id}">${icon('upload')}Add my photos</button></div></div></div>`;
  }

  function renderTaggedTab() {
    const taggedPhotoList = taggedPhotos();
    return `<p class="hand" style="font-size:2rem;color:var(--cob-d);margin-bottom:16px">photos your friends tagged you in</p>
<div class="pgrid">${taggedPhotoList.map((photoRecord, index) => `<figure class="pt" data-act="ptag" data-i="${index}">${renderPostImage(photoRecord, {
      cls: 'zoom',
      w: 600
    })}<span class="chip sm but gtag">${icon('ticket')}${escapeHtml(photoRecord.g.name)}</span>
<figcaption class="ov2">
<div class="hand">${escapeHtml(photoRecord.cap)}</div></figcaption></figure>`).join('') || '<p class="mut">Nothing yet.</p>'}</div>`;
  }
  function renderSettingsTab() {
    return `<div class="grid g2" style="gap:24px;align-items:start">
<div class="col" style="gap:24px">
<div class="card">
<div class="row sp">
<h3>Saved places</h3><span class="sm mut">${profileState.savedPlaces.length} saved</span></div>
<div class="grid g4 mt16" style="gap:12px">${profileState.savedPlaces.map(key => `<div style="border-radius:20px;overflow:hidden;aspect-ratio:1;position:relative">${photo(key, {
      cls: 'zoom',
      w: 300,
      style: 'position:absolute;inset:0'
    })}</div>`).join('')}</div></div></div>
  <div class="card">
<h3>Settings</h3>
<div class="mt16">${[['Push notifications', 1], ['Email me when it’s my turn', 1], ['Show me in friends’ suggestions', 0]].map(([settingLabel, enabledByDefault]) => `<div class="setrow"><span>${settingLabel}</span><button class="sw ${enabledByDefault ? 'on' : ''}" data-act="tog" aria-label="${settingLabel}"></button></div>`).join('')}<div class="setrow"><span>Email</span><span class="mut">${escapeHtml(profileState.me.email)}</span></div>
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
        if (!friendIds.includes(memberId)) friendIds.push(memberId);
      }
    }
    return friendIds.length;
  }

  function renderProfileMarkup() {
    const me = profileState.me,
      tab = profileState.selectedTab || 'posts',
      taggedCount = taggedPhotos(),
      friendCount = countFriendsAcrossAlbums();
    const statistics = [[profileState.posts.length, 'posts'], [albums.length, 'Gathers'], [friendCount, 'friends'], [albums.length * 2 + 3, 'places']];
    const profileTabs = [['posts', 'grid', 'Posts', profileState.posts.length], ['tagged', 'tag', 'Tagged', taggedCount.length], ['settings', 'gear', 'Settings']];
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
<p class="mut" style="margin-top:6px">@${escapeHtml(me.user)} · ${escapeHtml(me.city)}</p></div>
<div class="row g8"><button class="btn w s" data-act="editprof">${icon('gear')}Edit profile</button><button class="btn s" data-act="pnew">${icon('plus')}New post</button></div></div>
   <div class="pnums">${statistics.map(count => `<div><b data-count="${count[0]}">0</b><span>${count[1]}</span></div>`).join('')}</div>
<p style="max-width:52ch;font-size:1.05rem">${escapeHtml(me.bio)}</p>
<div class="chips2 mt16">${me.tags.map((item, index) => `<span class="chip ${['but', 'mint', 'lil', 'coral', 'but', 'mint', 'lil'][index % 7]}">${escapeHtml(item)}</span>`).join('')}</div></div></div>
  <div class="hls"><button class="hl1 new" data-act="phighlight" aria-label="Add highlight">
<div class="rg2">${icon('plus')}</div>Add highlight</button>${albums.filter(album => !profileState.highlightIds || profileState.highlightIds.includes(album.id)).map(album => `<a class="hl1" href="#/gallery/${album.id}">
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
    openModal('<div class="row sp"><h3>Add highlight</h3><button class="chip" data-act="close" aria-label="Close">' + icon('x') + '</button></div><p class="mut mt16">Choose a Shared Gallery archive.</p><div class="col mt16" style="gap:12px">' + albums.map(album => '<button class="contact" data-act="phighlightpick" data-a="' + album.id + '"><b>' + escapeHtml(album.name) + '</b><span class="sm mut">' + escapeHtml(album.date) + ' · ' + album.photos.length + ' photos</span></button>').join('') + '</div>');
  };
  actionHandlers.phighlightpick = button => {
    profileState.highlightIds = profileState.highlightIds || albums.slice(0, 2).map(album => album.id);
    if (!profileState.highlightIds.includes(button.dataset.a)) profileState.highlightIds.push(button.dataset.a);
    closeModal(); refreshProfile(); showToast('Highlight preview updated');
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

  actionHandlers.lbdel = () => {
    const {
      items,
      selectedIndex: index,
      isProfilePost
    } = lightboxState;
    items.splice(index, 1);
    if (!items.length) {
      closeLightbox();
      return;
    }
    openLightbox(items, Math.min(index, items.length - 1), isProfilePost);
    showToast('Post deleted', 'trash');
  };
  /* ================= Sharing profile posts with albums ================= */
  function renderGallerySharingDialog() {
    const sharing = profileState.gallerySharing;
    let title;
    let dialogContents;
    if (sharing.post) {
      title = 'Share to a Gather';
      dialogContents = renderAlbumChoices();
    } else {
      title = 'Add to ' + escapeHtml(findAlbum(sharing.albumId).name);
      dialogContents = renderShareablePosts(sharing.selectedPostIds);
    }
    return `<div class="row sp">
<h3 style="font-size:1.8rem">${title}</h3><button class="chip" data-act="close">${icon('x')}</button></div>
 ${dialogContents}`;
  }

  function renderAlbumChoices() {
    let albumButtons = '';
    for (const album of albums) {
      albumButtons += `<button class="contact" data-act="pshto" data-a="${album.id}" style="text-align:left">
<div style="width:54px;height:54px;border-radius:14px;overflow:hidden;position:relative;flex:none">${photo(album.ph, { w: 120, style: 'position:absolute;inset:0' })}</div>
<div><b>${escapeHtml(album.name)}</b>
<div class="xs mut">${album.date} · ${album.photos.length} photos</div></div></button>`;
    }
    return '<p class="sm mut mt8">Pick the gallery this photo should join.</p>\n<div class="col mt16" style="gap:10px">' + albumButtons + '</div>';
  }

  function renderShareablePosts(selectedPostIds) {
    let postButtons = '';
    for (const post of profileState.posts) {
      let selectedClass = '';
      if (selectedPostIds.includes(post.id)) selectedClass = 'on';
      postButtons += `<button class="${selectedClass}" data-act="pshpick" data-id="${post.id}">${renderPostImage(post, { w: 200 })}</button>`;
    }
    let disabledAttribute = '';
    let selectionCount = '';
    if (selectedPostIds.length === 0) disabledAttribute = 'disabled';
    else selectionCount = selectedPostIds.length;
    return `<p class="sm mut mt8">Pick from your posts — they join the shared gallery with your name on them.</p>
<div class="thumbs mt16" style="max-height:40vh;overflow:auto;padding:4px">${postButtons}</div><button class="btn blk l mt16" data-act="pshgo" ${disabledAttribute}>${icon('check')}Add ${selectionCount} to gallery</button>`;
  }

  function refreshGallerySharingDialog() {
    const dialog = document.querySelector('.modal');
    if (dialog) dialog.innerHTML = renderGallerySharingDialog();
  }

  function choosePostsForAlbum(button) {
    profileState.gallerySharing = { albumId: button.dataset.a, selectedPostIds: [] };
    openModal(renderGallerySharingDialog());
  }

  function togglePostSharingSelection(button) {
    const selectedPostIds = profileState.gallerySharing.selectedPostIds;
    const selectionIndex = selectedPostIds.indexOf(button.dataset.id);
    if (selectionIndex >= 0) selectedPostIds.splice(selectionIndex, 1);
    else selectedPostIds.push(button.dataset.id);
    refreshGallerySharingDialog();
  }

  function shareSelectedPosts() {
    const sharing = profileState.gallerySharing;
    const album = findAlbum(sharing.albumId);
    let addedPostCount = 0;
    for (const postId of sharing.selectedPostIds) {
      const post = profileState.posts.find(entry => entry.id === postId);
      if (post && sharePostToGallery(post, album)) addedPostCount++;
    }
    closeModal();
    if (addedPostCount > 0) showToast(addedPostCount + ' added to “' + album.name + '”');
    else showToast('Already in that gallery');
    refreshProfile();
  }

  function chooseAlbumForCurrentPost() {
    const post = lightboxState.items[lightboxState.selectedIndex];
    closeLightbox(true);
    profileState.gallerySharing = { post };
    openModal(renderGallerySharingDialog());
  }

  function shareCurrentPostToAlbum(button) {
    const album = findAlbum(button.dataset.a);
    const wasAdded = sharePostToGallery(profileState.gallerySharing.post, album);
    closeModal();
    if (wasAdded) showToast('Shared to “' + album.name + '”');
    else showToast('Already in that gallery');
    refreshProfile();
  }

  actionHandlers.pshare = choosePostsForAlbum;
  actionHandlers.pshpick = togglePostSharingSelection;
  actionHandlers.pshgo = shareSelectedPosts;
  actionHandlers.lbshare = chooseAlbumForCurrentPost;
  actionHandlers.pshto = shareCurrentPostToAlbum;

  actionHandlers.editprof = () => openModal(`<div class="row sp">
<h3 style="font-size:2rem">Edit profile</h3><button class="chip" data-act="close">${icon('x')}</button></div>
 <div class="row g16 mt16">${renderAvatar(people.me, 'lg')}<button class="btn s w" data-act="pavatar">${icon('camera')}Change photo</button></div>
 <label class="field mt16"><span>Name</span><input class="in" id="epn" value="${escapeHtml(profileState.me.name)}"></label>
<div class="grid g2" style="gap:12px">
<label class="field"><span>Username</span><input class="in" id="epu" value="${escapeHtml(profileState.me.user)}"></label>
<label class="field"><span>City</span><input class="in" id="epc" value="${escapeHtml(profileState.me.city)}"></label></div>
 <label class="field"><span>Bio</span><textarea class="in" id="epb" maxlength="160">${escapeHtml(profileState.me.bio)}</textarea></label>
<label class="field"><span>Interests <small class="mut">(comma separated)</small></span><input class="in" id="epi" value="${escapeHtml(profileState.me.tags.join(', '))}"></label><button class="btn blk l" data-act="saveprof">${icon('check')}Save changes</button>`);
  /* ================= Profile editing ================= */
  function updateProfileDetailsFromForm() {
    const name = document.querySelector('#epn').value.trim();
    const username = document.querySelector('#epu').value.trim();
    const city = document.querySelector('#epc').value.trim();
    if (name) profileState.me.name = name;
    if (username) profileState.me.user = username;
    if (city) profileState.me.city = city;
    people.me.name = profileState.me.name;
    profileState.me.bio = document.querySelector('#epb').value.trim();

    const interestsText = document.querySelector('#epi').value.trim();
    const interests = [];
    for (const interestText of interestsText.split(',')) {
      const interest = interestText.trim();
      if (!interest) continue;
      interests.push(interest);
      if (interests.length === 10) break;
    }
    profileState.me.tags = interests;
  }

  function saveProfileChanges() {
    updateProfileDetailsFromForm();
    closeModal();
    showToast('Profile updated');
    refreshProfile();
    currentUserName = profileState.me.name;
    scheduleSave();
    loadNavbar();
  }
  actionHandlers.saveprof = saveProfileChanges;

  function restoreSavedProfile(savedState) {
    if (savedState) {
      if (savedState.profile) profileState.me = savedState.profile;
      if (savedState.posts) profileState.posts = savedState.posts;
      if (savedState.settings) profileState.settings = savedState.settings;
      if (savedState.subscription) profileState.subscription = savedState.subscription;
    }
    if (!profileState.settings) profileState.settings = {};
    if (!profileState.subscription) profileState.subscription = {};
    currentUserName = profileState.me.name;
    people.me.name = currentUserName;
  }

  /* ================= Temporary preview state ================= */
  function scheduleSave() { /* Preview only; refresh restores the examples. */ }

  async function updateAvatarFromFiles(files) {
    // A temporary object URL would stop working after reload; keep a durable data URL.
    profileState.me.avatar = await readImage(files[0]);
    showToast('Profile picture updated');
    refreshProfile();
    await loadNavbar();
  }

  function chooseAvatar() {
    chooseImageFiles(updateAvatarFromFiles, false);
  }
  actionHandlers.close = closeModal;
  actionHandlers.pavatar = chooseAvatar;

  actionHandlers.tog = button => {
    button.classList.toggle('on');
    button.setAttribute('aria-checked', button.classList.contains('on'));
    profileState.settings[button.getAttribute('aria-label')] = button.classList.contains('on');
    scheduleSave();
  };
  function initializeRenderedElements() {
    document.querySelectorAll('a[href^="#/"]').forEach(link => link.href = destination(link.getAttribute('href')));
    content.querySelectorAll('.rv').forEach(node => node.classList.add('vis'));
    content.querySelectorAll('[data-count]').forEach(node => node.textContent = node.dataset.count);
    content.querySelectorAll('[data-w]').forEach(node => node.style.width = node.dataset.w + '%');
    content.querySelectorAll('.setrow .sw').forEach(button => {
      const key = button.getAttribute('aria-label');
      if (key in profileState.settings) button.classList.toggle('on', profileState.settings[key]);
      button.setAttribute('role', 'switch');
      button.setAttribute('aria-checked', button.classList.contains('on'));
    });
  }
  function renderProfile() {
    content.innerHTML = renderProfileMarkup();
    content.classList.add('memoryContent');
    initializeRenderedElements();
    scheduleSave();
  }
  /* ================= Page event listeners ================= */
  async function handleProfileClick(event) {
    const button = event.target.closest('[data-act]');
    if (!button || button.disabled) return;
    const handleAction = actionHandlers[button.dataset.act];
    if (!handleAction) return;
    try {
      await handleAction(button, event);
      scheduleSave();
      initializeRenderedElements();
    } catch (error) {
      console.error(error);
      showToast('That change could not be saved');
    }
  }

  function handleProfileInput(event) {
    const input = event.target.closest('[data-in]');
    if (!input) return;
    const handleInput = inputHandlers[input.dataset.in];
    if (handleInput) handleInput(input, event);
    scheduleSave();
  }

  function saveAfterFileDrop() {
    // File reading starts in the drop listener; a later save follows its changes.
    setTimeout(scheduleSave, 120);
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
  document.addEventListener('drop', saveAfterFileDrop);
  document.addEventListener('keydown', handleModalKeyboard);

  initializeProfile();
})();
