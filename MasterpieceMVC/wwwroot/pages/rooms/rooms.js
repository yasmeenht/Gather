/* Gather rooms. Rendering is independent of the data source below. */
(() => {
'use strict';
    const roomsRepository = {
      endpoint: '/api/rooms',
      async load() {
            // X-Requested-With makes the server answer 401 instead of redirecting to the login HTML.
            const response = await fetch(this.endpoint, {headers:{Accept:'application/json','X-Requested-With':'XMLHttpRequest'}});
            if (response.status === 401) {
                location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
                return new Promise(() => {});
            }
            if (!response.ok) throw new Error('Rooms request failed (' + response.status + ')');
            const result = await response.json();
            if (!Array.isArray(result.rooms) || !result.people || !result.types || !result.photos) throw new Error('Invalid rooms data');
            for (const room of result.rooms) {
                if (!room.id || !room.name || !result.types[room.type] || !Array.isArray(room.members) || !room.votes || !room.window || !result.stages.some(value=>value.k===room.stage)) throw new Error('Invalid room record');
            }
            return result;
        }
    };
    window.GatherRoomsRepository = roomsRepository;
    let projectData, rooms, people, gatherTypes;
    const pageState={rfilter:'all'};
    let renderRooms;
    const content=document.querySelector('#app');
    const filters=new Set(['all','need','plan','final']);
    const savedFilter=new URLSearchParams(location.search).get('filter');
    if(filters.has(savedFilter)) pageState.rfilter=savedFilter;
    let lastFocus;
    function closeModal(){
        const scrim=document.querySelector('.scrim');
        if(!scrim)return;
        scrim.remove();document.body.style.overflow='';lastFocus?.focus();
    }
    async function showNotifications(){
        closeModal();lastFocus=document.activeElement;
        const scrim=document.createElement('div');scrim.className='scrim';
        const dialog=document.createElement('div');dialog.className='modal';dialog.role='dialog';dialog.setAttribute('aria-modal','true');dialog.setAttribute('aria-labelledby','notificationHeading');
        dialog.innerHTML='<div class="row sp"><h3 id="notificationHeading" style="font-size:2rem">Notifications</h3><button class="chip modalClose" data-close aria-label="Close notifications">×</button></div>';
        const list=document.createElement('div');list.className='mt16 col';list.style.gap='10px';
        list.textContent='Loading notifications…';
        dialog.append(list);scrim.append(dialog);document.body.append(scrim);document.body.style.overflow='hidden';dialog.querySelector('button').focus();
        scrim.addEventListener('click',event=>{if(event.target===scrim||event.target.closest('[data-close]'))closeModal()});
        try {
            const notifications=await GatherMessages.notifications();
            list.replaceChildren();
            if (!notifications.length) list.textContent='All caught up.';
            for(const item of notifications){
                const row=document.createElement('div');row.className='contact';row.style.background='var(--fog)';
                const avatar=document.createElement('span');avatar.className='av c'+item.actorColor;
                avatar.textContent=(item.actorName||'Gather').trim().split(/\s+/).map(word=>word[0]).join('').slice(0,2);
                const text=document.createElement('div');const title=document.createElement('b');title.textContent=item.title;
                const detail=document.createElement('div');detail.className='xs mut';detail.textContent=item.detail;
                text.append(title,detail);row.append(avatar,text);
                if(item.href){
                    const link=document.createElement('a');link.className='btn s';link.href=item.href;
                    link.textContent=item.kind==='room_invite'?'View invitation':'Open';
                    link.addEventListener('click',async event=>{
                        if (item.readAt || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
                        event.preventDefault();
                        try { await GatherMessages.markRead(item.id); } catch { /* Keep the destination available. */ }
                        location.assign(link.href);
                    });
                    row.append(link);
                }
                list.append(row);
            }
        } catch(error) { list.textContent=error.message; }
    }
    document.addEventListener('keydown',event=>{
        const dialog=document.querySelector('.modal');if(!dialog)return;
        if(event.key==='Escape')closeModal();
        if(event.key==='Tab'){event.preventDefault();dialog.querySelector('button').focus()}
    });
    async function loadNavbar(){
        try {
            const navbar=document.querySelector('#dashboardNavbarTemplate').content.querySelector('.dashboardNavbar').cloneNode(true);
            navbar.querySelectorAll('.dashboardNavLinks a').forEach(link=>{const active=link.textContent.trim() === 'Rooms';if(active)link.href='rooms.html';link.classList.toggle('active',active);if(active)link.setAttribute('aria-current','page')});
            document.querySelector('#dashboardNavbar').replaceChildren(navbar);
            navbar.querySelector('.dashboardNotifications')?.addEventListener('click',event=>{event.preventDefault();showNotifications()});
        }catch(error){console.error(error)}
    }
// Startup loads data first, then configures helpers and rendering.
    async function initializePage(){
        const navbarTask=loadNavbar();
        try {
            projectData=await roomsRepository.load();({rooms:rooms,people:people,types:gatherTypes}=projectData);

            configurePageHelpers();
            configureIconPaths();
            configurePhotoCatalog();
        }catch(error){console.error(error);content.innerHTML='<div class="page wide"><h1 style="font-size:3rem">Rooms</h1><p class="roomsMessage" role="alert">We couldn’t load your rooms. Please try again.</p><button class="btn" data-retry>Try again</button></div>'}
        await navbarTask;
    }
    // Page-local values are assigned by startup sections in their original order.
    let queryElement, queryElements, escapeHtml, initials;
    let clamp, getPageContent, iconPaths, icon;
    let photoCatalog, fallbackArtwork, unsplashUrl, person;
    let renderAvatar, renderAvatarStack, createMemberRecord, getRoomType;
    let getRoomHost, isRoomManager, getRoomMembers, prog;
    let observer;

    function artSvg(kind){return `<svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">${fallbackArtwork[kind]||fallbackArtwork.hills}</svg>`}

    function photo(key,options={}){
        const photoDetails=photoCatalog[key]||photoCatalog.hike1; const [id,kind,gradientStart,gradientEnd,backgroundPosition,zoom]=photoDetails; const className=options.cls||''; const width=options.w||800;
        const local=id==='LOCAL';
        return `<div class="ph ${className} ${local?'local':''}" style="--g1:${gradientStart};--g2:${gradientEnd};${local?`--local:var(--hero);--bp:${backgroundPosition};--zoom:${zoom};`:''}${options.style||''}"${options.attr?' '+options.attr:''}>
   ${local?'':`<div class="art">${artSvg(kind)}</div>`}
   ${local?'':`<img src="${unsplashUrl(id,width)}" alt="${escapeHtml(options.alt||'')}" loading="lazy" onload="this.classList.add('ok')" onerror="this.remove()">`}${options.inner||''}</div>`;
    }

    function getRoomStatus(room){
        const joined=room.members.filter(member=>member.joined).length,total=room.members.length, submittedPreferenceCount=room.members.filter(member=>member.prefs).length, voteCount=Object.keys(room.votes).length, me=room.members.find(member=>member.id==='me');
        if(room.stage==='setup')return{text:`${joined} of ${total} joined`,cta:'Invite members',to:`invite/${room.id}`,cls:'a'};
        if(room.stage==='prefs'){ if(me&&!me.prefs) return{text:`Waiting for your preferences · ${submittedPreferenceCount}/${total}`,cta:'Add preferences',to:`prefs/${room.id}/1`,cls:'a'}; return{text:`${submittedPreferenceCount}/${total} submitted`,cta:submittedPreferenceCount===total?'Find the top 3':'Open room',to:submittedPreferenceCount===total?`combine/${room.id}`:`room/${room.id}`,cls:'a'}; }
        if(room.stage==='recs')return{text:'Recommendations ready',cta:'See top 3',to:`recs/${room.id}`,cls:'c'};
        if(room.stage==='vote'){ if(!('me' in room.votes)) return{text:`Your vote is needed · ${voteCount}/${total} voted`,cta:'Vote now',to:`vote/${room.id}`,cls:'b'}; return{text:`${voteCount}/${total} voted`,cta:'See voting',to:`vote/${room.id}`,cls:'b'}; }
        if(room.stage==='final')return{text:'Final plan ready',cta:'View plan',to:`final/${room.id}`,cls:'c'};
        return{text:'Completed',cta:'View memories',to:'archive',cls:'c'};
    }

    function roomsNeedingMe(){ return rooms.filter(room=>{const value=getRoomStatus(room);return ['Add preferences','Vote now','See top 3','Invite members'].includes(value.cta)}); }

    function roomsView(){
        const filterName=pageState.rfilter||'all';
        const list=rooms.filter(room=>filterName==='all'||(filterName==='need'&&roomsNeedingMe().includes(room))||(filterName==='plan'&&['setup','prefs','recs','vote'].includes(room.stage))||(filterName==='final'&&room.stage==='final'));
        const percentage=room=>({setup:8,prefs:30,recs:52,vote:72,final:92,done:100}[room.stage]);
        return `<div class="page"><div class="wide">
   <div class="row sp w g24" style="align-items:flex-end"><div><div class="cap" style="color:var(--cob)">Your rooms</div><h1 class="mt16" style="font-size:clamp(3rem,7vw,6rem)">Rooms</h1></div><a class="btn l" href="../create/create.html">${icon('plus')}Create a Gather</a></div>
   <div class="filters mt32"${rooms.length?'':' style="display:none"'}>${[['all','All'],['need','Needs you'],['plan','Planning'],['final','Locked in']].map(([key,l])=>`<button class="chip ${filterName===key?'on':''}" data-act="rfilter" data-k="${key}" aria-pressed="${filterName===key}">${l}</button>`).join('')}</div>
   <div class="grid mt24 roomsGrid" style="grid-template-columns:repeat(auto-fill,minmax(360px,1fr));gap:26px">${list.map((room,index)=>{ const value=getRoomStatus(room),target=getRoomType(room); return `
    <a class="tilt rv" href="../room/room.html?id=${encodeURIComponent(room.id)}" style="--i:${index};--hr:${[-1.5,1.2][index%2]}deg;background:#fff;border-radius:32px;overflow:hidden;box-shadow:var(--sh);text-decoration:none;display:block">
     ${photo(target.ph,{cls:'zoom',w:700,style:'height:200px',inner:`<span class="chip sm ov" style="left:14px;top:14px;background:${target.color};color:#fff">${icon(target.ic)}${target.short}</span><span class="chip sm ov" style="right:14px;top:14px">${room.window.split(',')[0]}</span>`})}
     <div style="padding:20px 22px 22px"><h3 style="font-size:1.7rem">${escapeHtml(room.name)}</h3><p class="sm mut mt8">${icon('pin')} ${escapeHtml(room.area)}</p>
      <div class="row sp mt16"><span class="sm b roomStatus">${escapeHtml(value.text)}</span></div>${prog(percentage(room),'cob mt8')}
      <div class="row sp mt16 roomFooter">${renderAvatarStack(getRoomMembers(room),'sm')}<span class="btn s ${value.cls==='a'?'y':value.cls==='b'?'':'m'}">${escapeHtml(value.cta)}</span></div></div></a>`}).join('')||(rooms.length
      ?gatherEmptyState({compact:true,icon:'calendar',tone:'mint',title:'Nothing here right now',text:'No room matches this filter. Try “All”.'})
      :gatherEmptyState({note:'your first plan starts here',title:'No rooms yet',text:'A room is where your group answers a few questions and Gather finds the plan that fits everyone.',action:{label:'Start a Gather →',href:'/pages/create/create.html'}}))}</div>
  </div></div>`; }
    function configurePageHelpers() {
/* ================= GATHER — core ================= */
        queryElement = (selector,rootElement=document)=>rootElement.querySelector(selector);
        queryElements = (selector,rootElement=document)=>[...rootElement.querySelectorAll(selector)];

        escapeHtml = text=>String(text??'').replace(/[&<>"]/g,color=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[color]));

        initials = fullName=>fullName.split(' ').map(width=>width[0]).join('').slice(0,2).toUpperCase();

        clamp = (value,minimum,maximum)=>Math.max(minimum,Math.min(maximum,value));

        getPageContent = ()=>queryElement('#app');
    }

    function configureIconPaths() {

/* ---------- icons ---------- */
        iconPaths = {
         cal:'<rect x="3" y="4.5" width="18" height="16" rx="3"/><path d="M8 2.5v4M16 2.5v4M3 10h18"/>',
         wallet:'<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5H19a2 2 0 0 1 2 2v2"/><path d="M3 7.5V17a2.5 2.5 0 0 0 2.5 2.5H19a2 2 0 0 0 2-2V10a1 1 0 0 0-1-1H5.5A2.5 2.5 0 0 1 3 6.5"/><circle cx="16.5" cy="14" r="1.2"/>',
         spark:'<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
         check:'<path d="M5 12.5l4.5 4.5L19 7.5"/>',
         x:'<path d="M6 6l12 12M18 6L6 18"/>',
         pin:'<path d="M12 21s7-6.2 7-11.5a7 7 0 1 0-14 0C5 14.8 12 21 12 21z"/><circle cx="12" cy="9.5" r="2.5"/>',
         clock:'<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3.5 2"/>',
         users:'<circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.6-3.6 3.2-5.5 6.5-5.5s5.9 1.9 6.5 5.5"/><path d="M16 4.7a3.5 3.5 0 0 1 0 6.6M18 14.8c2 .6 3.2 2.3 3.5 5.2"/>',
         vote:'<path d="M4 12l3-8h10l3 8v7a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1z"/><path d="M4 12h5l1 2h4l1-2h5"/><path d="M9 8.5l2 2 4-4"/>',
         camera:'<path d="M4 8h3l1.5-2.5h7L17 8h3a1 1 0 0 1 1 1v9a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9a1 1 0 0 1 1-1z"/><circle cx="12" cy="13" r="3.8"/>',
         video:'<rect x="2.5" y="6" width="13" height="12" rx="3"/><path d="M15.5 10.5l6-3.5v10l-6-3.5"/>',
         link:'<path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1"/><path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1"/>',
         bell:'<path d="M6 16.5V11a6 6 0 1 1 12 0v5.5l1.5 2h-15z"/><path d="M10 21h4"/>',
         heart:'<path d="M12 20s-8-4.8-8-10.5A4.5 4.5 0 0 1 12 7a4.5 4.5 0 0 1 8 2.5C20 15.2 12 20 12 20z"/>',
         search:'<circle cx="11" cy="11" r="6.5"/><path d="M16 16l4.5 4.5"/>',
         plus:'<path d="M12 5v14M5 12h14"/>',
         arrow:'<path d="M5 12h14M13 6l6 6-6 6"/>',
         back:'<path d="M19 12H5M11 6l-6 6 6 6"/>',
         star:'<path d="M12 3.5l2.6 5.4 5.9.8-4.3 4.1 1 5.9L12 17l-5.2 2.7 1-5.9L3.5 9.7l5.9-.8z"/>',
         lock:'<rect x="4.5" y="10.5" width="15" height="10" rx="3"/><path d="M8 10.5V8a4 4 0 0 1 8 0v2.5"/>',
         gift:'<rect x="3.5" y="9" width="17" height="11" rx="2"/><path d="M12 9v11M3.5 13h17M12 9c-3 0-5-1-5-3a2 2 0 0 1 3.5-1.3C11.5 6 12 9 12 9zM12 9c3 0 5-1 5-3a2 2 0 0 0-3.5-1.3C12.5 6 12 9 12 9z"/>',
         map:'<path d="M9 4L3 6.5v13.5l6-2.5 6 2.5 6-2.5V4l-6 2.5z"/><path d="M9 4v13.5M15 6.5V20"/>',
         compass:'<circle cx="12" cy="12" r="9"/><path d="M15.5 8.5l-2 5-5 2 2-5z"/>',
         home:'<path d="M3.5 11L12 4l8.5 7"/><path d="M5.5 9.5V20h13V9.5"/>',
         food:'<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
         run:'<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
         bank:'<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
         user:'<circle cx="12" cy="8" r="4"/><path d="M4 21c.7-4 3.8-6 8-6s7.3 2 8 6"/>',
         gear:'<circle cx="12" cy="12" r="3"/><path d="M12 2.5v3M12 18.5v3M2.5 12h3M18.5 12h3M5.3 5.3l2.1 2.1M16.6 16.6l2.1 2.1M18.7 5.3l-2.1 2.1M7.4 16.6l-2.1 2.1"/>',
         flag:'<path d="M5 21V4M5 4h11l-2 4 2 4H5"/>',
         chart:'<path d="M4 20V10M10 20V4M16 20v-8M22 20H2"/>',
         grid:'<rect x="3.5" y="3.5" width="7" height="7" rx="2"/><rect x="13.5" y="3.5" width="7" height="7" rx="2"/><rect x="3.5" y="13.5" width="7" height="7" rx="2"/><rect x="13.5" y="13.5" width="7" height="7" rx="2"/>',
         upload:'<path d="M12 16V4M7 9l5-5 5 5M4 16v3a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-3"/>',
         trash:'<path d="M4 7h16M9 7V4h6v3M6 7l1 13h10l1-13"/>',
         eye:'<path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z"/><circle cx="12" cy="12" r="3"/>',
         copy:'<rect x="8.5" y="8.5" width="12" height="12" rx="3"/><path d="M15.5 8.5V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v7.5a2 2 0 0 0 2 2h2.5"/>',
         tag:'<path d="M3 12.5V4h8.5L21 13.5 13.5 21z"/><circle cx="7.5" cy="8.5" r="1.3"/>',
         mic:'<rect x="9" y="3" width="6" height="11" rx="3"/><path d="M5.5 11a6.5 6.5 0 0 0 13 0M12 17.5V21"/>',
         mail:'<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3.5 7l8.5 6 8.5-6"/>',
         ext:'<path d="M14 4h6v6M20 4l-9 9M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/>',
         mountain:'<path d="M2.5 20L9 8l4 7 2.5-4 6 9z"/>',
         sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2.5M12 19v2.5M2.5 12H5M19 12h2.5M5.3 5.3l1.8 1.8M16.9 16.9l1.8 1.8M18.7 5.3l-1.8 1.8M7.1 16.9l-1.8 1.8"/>',
         moon:'<path d="M20 14.5A8.5 8.5 0 0 1 9.5 4 8.5 8.5 0 1 0 20 14.5z"/>',
         ticket:'<path d="M3 8a2 2 0 0 1 2-2h14a2 2 0 0 1 2 2v2a2 2 0 0 0 0 4v2a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-2a2 2 0 0 0 0-4z"/><path d="M14 6v12" stroke-dasharray="2 3"/>',
         shield:'<path d="M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z"/>',
         dots:'<circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/>',
         shuffle:'<path d="M3 7h3c4 0 5 10 9 10h6M3 17h3c1.4 0 2.4-1.4 3.2-3M15 7h6M18 4l3 3-3 3M18 14l3 3-3 3"/>'
        };

        icon = (iconName,className='')=>`<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName]||''}</svg>`;
    }

    // Keep the original illustration behind each photo when an external image fails.
    function configurePhotoCatalog() {

/* ---------- photography ---------- */
/* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = {
         sunset:'<circle cx="270" cy="150" r="46" fill="#fff" opacity=".85"/><path d="M0 190c60-30 110-14 170-4s150-34 230-8v122H0z" fill="#000" opacity=".16"/><path d="M0 230c80-26 140-8 210-2s130-20 190-6v78H0z" fill="#000" opacity=".26"/><g fill="#000" opacity=".3"><rect x="60" y="214" width="14" height="22"/><rect x="80" y="206" width="12" height="30"/><rect x="250" y="220" width="16" height="20"/></g>',
         hills:'<circle cx="310" cy="70" r="30" fill="#fff" opacity=".6"/><path d="M-10 240L100 90l70 100 60-70 190 140z" fill="#fff" opacity=".28"/><path d="M-10 270L70 160l60 70 70-90 120 140z" fill="#000" opacity=".2"/><path d="M60 280c60-30 40-60 100-80" stroke="#fff" stroke-width="5" fill="none" stroke-dasharray="8 10" opacity=".7"/><circle cx="162" cy="198" r="7" fill="#fff"/>',
         forest:'<g fill="#000" opacity=".22"><path d="M40 300l30-130 30 130zM110 300l34-160 34 160zM190 300l28-120 28 120zM260 300l36-170 36 170z"/></g><g fill="#fff" opacity=".22"><path d="M10 300l26-100 26 100zM330 300l24-90 24 90z"/></g><circle cx="330" cy="60" r="26" fill="#fff" opacity=".55"/>',
         desert:'<circle cx="90" cy="90" r="34" fill="#fff" opacity=".7"/><path d="M-10 250c80-70 150-30 220-10s140-40 200-10v80H-10z" fill="#000" opacity=".18"/><path d="M-10 290c90-40 160-10 240 0s120-20 180 0v30H-10z" fill="#000" opacity=".3"/><path d="M230 250v-70c0-30 50-30 50 0v70z" fill="#000" opacity=".25"/>',
         night:'<g fill="#fff"><circle cx="60" cy="50" r="2"/><circle cx="140" cy="90" r="3"/><circle cx="250" cy="40" r="2"/><circle cx="330" cy="100" r="2.5"/><circle cx="200" cy="60" r="1.5"/><circle cx="90" cy="130" r="1.5"/></g><circle cx="300" cy="60" r="22" fill="#fff" opacity=".85"/><path d="M-10 260c90-50 190-20 260-10s110-20 160 0v60H-10z" fill="#000" opacity=".4"/><path d="M120 250l16-34 16 34z" fill="#ffb347"/>',
         ruins:'<g fill="#fff" opacity=".42"><rect x="50" y="110" width="26" height="150"/><rect x="110" y="110" width="26" height="150"/><rect x="170" y="110" width="26" height="150"/><rect x="230" y="110" width="26" height="150"/><rect x="290" y="110" width="26" height="150"/></g><g fill="#fff" opacity=".6"><rect x="40" y="96" width="46" height="14" rx="3"/><rect x="100" y="96" width="46" height="14" rx="3"/><rect x="160" y="96" width="46" height="14" rx="3"/><rect x="220" y="96" width="46" height="14" rx="3"/><rect x="280" y="96" width="46" height="14" rx="3"/></g><rect x="0" y="260" width="400" height="40" fill="#000" opacity=".22"/>',
         city:'<g fill="#000" opacity=".22"><rect x="20" y="150" width="46" height="150"/><rect x="74" y="110" width="40" height="190"/><rect x="122" y="170" width="52" height="130"/><rect x="182" y="90" width="38" height="210"/><rect x="228" y="140" width="56" height="160"/><rect x="292" y="120" width="44" height="180"/><rect x="344" y="180" width="50" height="120"/></g><g fill="#fff" opacity=".5"><rect x="30" y="170" width="8" height="8"/><rect x="48" y="196" width="8" height="8"/><rect x="84" y="140" width="8" height="8"/><rect x="190" y="120" width="8" height="8"/><rect x="238" y="170" width="8" height="8"/><rect x="302" y="150" width="8" height="8"/></g><circle cx="320" cy="60" r="24" fill="#fff" opacity=".6"/>',
         table:'<circle cx="140" cy="150" r="82" fill="#fff" opacity=".55"/><circle cx="140" cy="150" r="58" fill="#000" opacity=".12"/><circle cx="118" cy="140" r="14" fill="#fff" opacity=".6"/><circle cx="160" cy="162" r="18" fill="#fff" opacity=".45"/><circle cx="290" cy="100" r="46" fill="#fff" opacity=".5"/><circle cx="290" cy="100" r="28" fill="#000" opacity=".13"/><circle cx="300" cy="230" r="38" fill="#fff" opacity=".4"/><rect x="236" y="196" width="10" height="80" rx="5" fill="#fff" opacity=".6" transform="rotate(20 241 236)"/>',
         cafe:'<ellipse cx="140" cy="200" rx="70" ry="14" fill="#000" opacity=".15"/><path d="M80 130h120v50a60 60 0 0 1-120 0z" fill="#fff" opacity=".75"/><path d="M200 146h22a18 18 0 0 1 0 36h-26" stroke="#fff" stroke-width="10" fill="none" opacity=".7"/><path d="M110 108c-10-18 10-24 0-42M150 108c-10-18 10-24 0-42M180 108c-10-18 10-24 0-42" stroke="#fff" stroke-width="5" fill="none" opacity=".6" stroke-linecap="round"/><circle cx="310" cy="210" r="46" fill="#fff" opacity=".35"/>',
         bowl:'<g fill="#fff" opacity=".8"><rect x="230" y="70" width="26" height="70" rx="13"/><rect x="270" y="90" width="26" height="70" rx="13"/><rect x="310" y="70" width="26" height="70" rx="13"/><rect x="250" y="120" width="26" height="70" rx="13"/><rect x="290" y="120" width="26" height="70" rx="13"/></g><circle cx="120" cy="190" r="56" fill="#000" opacity=".4"/><g fill="#fff" opacity=".6"><circle cx="106" cy="170" r="6"/><circle cx="126" cy="166" r="6"/><circle cx="116" cy="184" r="6"/></g><path d="M0 260h400" stroke="#fff" stroke-width="6" opacity=".4"/>',
         games:'<rect x="60" y="90" width="96" height="96" rx="20" fill="#fff" opacity=".85" transform="rotate(-12 108 138)"/><g fill="#000" opacity=".5" transform="rotate(-12 108 138)"><circle cx="86" cy="116" r="8"/><circle cx="130" cy="116" r="8"/><circle cx="108" cy="138" r="8"/><circle cx="86" cy="160" r="8"/><circle cx="130" cy="160" r="8"/></g><rect x="210" y="130" width="96" height="96" rx="20" fill="#fff" opacity=".7" transform="rotate(14 258 178)"/><g fill="#000" opacity=".45" transform="rotate(14 258 178)"><circle cx="236" cy="156" r="8"/><circle cx="280" cy="200" r="8"/></g><circle cx="320" cy="60" r="22" fill="#fff" opacity=".5"/>',
         water:'<circle cx="300" cy="70" r="32" fill="#fff" opacity=".7"/><path d="M-10 170c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v160H-10z" fill="#fff" opacity=".3"/><path d="M-10 220c30-20 60-20 90 0s60 20 90 0 60-20 90 0 60 20 90 0 40-20 50-12v100H-10z" fill="#000" opacity=".16"/><ellipse cx="150" cy="190" rx="44" ry="10" fill="#fff" opacity=".5"/>',
         museum:'<rect x="40" y="50" width="120" height="150" fill="#fff" opacity=".7" rx="4"/><rect x="52" y="62" width="96" height="126" fill="#000" opacity=".2"/><circle cx="100" cy="110" r="26" fill="#fff" opacity=".5"/><rect x="200" y="70" width="150" height="100" fill="#fff" opacity=".6" rx="4"/><rect x="212" y="82" width="126" height="76" fill="#000" opacity=".18"/><rect x="0" y="250" width="400" height="50" fill="#000" opacity=".2"/>',
         friends:'<g fill="#fff" opacity=".7"><circle cx="110" cy="120" r="30"/><circle cx="200" cy="100" r="34"/><circle cx="292" cy="124" r="30"/></g><g fill="#000" opacity=".22"><path d="M50 280c0-60 30-86 60-86s60 26 60 86zM140 280c0-66 30-94 60-94s60 28 60 94zM232 280c0-60 30-86 60-86s60 26 60 86z"/></g>',
         market:'<path d="M0 50h400" stroke="#fff" stroke-width="3" opacity=".6"/><g fill="#fff" opacity=".85"><ellipse cx="60" cy="100" rx="22" ry="28"/><ellipse cx="150" cy="120" rx="26" ry="32"/><ellipse cx="250" cy="96" rx="22" ry="28"/><ellipse cx="340" cy="124" rx="24" ry="30"/></g><g stroke="#fff" stroke-width="2" opacity=".6"><path d="M60 50v22M150 50v38M250 50v22M340 50v44"/></g><rect x="0" y="230" width="400" height="70" fill="#000" opacity=".22"/>',
         picnic:'<rect x="40" y="130" width="320" height="140" fill="#fff" opacity=".45" transform="skewX(-12)"/><g fill="#000" opacity=".12" transform="skewX(-12)"><rect x="40" y="130" width="40" height="140"/><rect x="120" y="130" width="40" height="140"/><rect x="200" y="130" width="40" height="140"/><rect x="280" y="130" width="40" height="140"/></g><circle cx="150" cy="190" r="26" fill="#fff" opacity=".8"/><circle cx="240" cy="210" r="20" fill="#fff" opacity=".7"/><circle cx="320" cy="70" r="28" fill="#fff" opacity=".55"/>',
         castle:'<g fill="#000" opacity=".28"><rect x="110" y="110" width="40" height="120"/><rect x="170" y="80" width="50" height="150"/><rect x="240" y="120" width="40" height="110"/><rect x="100" y="100" width="60" height="12"/><rect x="160" y="70" width="70" height="12"/><rect x="230" y="110" width="60" height="12"/></g><g fill="#000" opacity=".22"><path d="M0 300l40-100 40 100zM300 300l36-110 36 110z"/></g><circle cx="50" cy="60" r="26" fill="#fff" opacity=".6"/>'
        };

        unsplashUrl = (id,width)=>`https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = id=>people[id]||{id,name:id,c:0};

        renderAvatar = (member,className='',extra='')=>`<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.id==='me'&&typeof pageState!=='undefined'&&pageState.me&&pageState.me.avatar?`<img src="${pageState.me.avatar}" alt="">`:initials(member.name)}</span>`;

        renderAvatarStack = (list,className='',maximumVisible=6)=>`<span class="stack ${className}">${list.slice(0,maximumVisible).map((member,index)=>renderAvatar(member,'', `style="--i:${index}"`)).join('')}${list.length>maximumVisible?`<span class="av sm c2" style="margin-left:-9px">+${list.length-maximumVisible}</span>`:''}</span>`;

        createMemberRecord = (person2,options={})=>({id:person2.id,name:person2.name,c:person2.c,prefs:false,voted:false,joined:true,...options});

        getRoomType = room=>gatherTypes[room.type]||gatherTypes.other;

        getRoomHost = room=>room.members.find(member=>member.host)||room.members[0];

        isRoomManager = room=>{const host=getRoomHost(room);return host&&host.id==='me'};

        getRoomMembers = room=>room.members.map(member=>({...person(member.id),...member}));

        prog = (preference,className='')=>`<div class="prog ${className}" role="progressbar" aria-label="Room progress" aria-valuemin="0" aria-valuemax="100" aria-valuenow="${preference}"><i data-w="${preference}"></i></div>`;

        renderRooms=()=>{
            observer?.disconnect();content.innerHTML=roomsView();
            const reduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
            const reveal=button=>{button.classList.add('vis');const bar=button.querySelector('[data-w]');if(bar)requestAnimationFrame(()=>bar.style.width=bar.dataset.w+'%')};
            if(!reduced&&'IntersectionObserver' in window){observer=new IntersectionObserver(entries=>entries.forEach(entry=>{if(entry.isIntersecting){reveal(entry.target);observer.unobserve(entry.target)}}),{threshold:.08});content.querySelectorAll('.rv').forEach(button=>observer.observe(button))}
            else content.querySelectorAll('.rv').forEach(reveal);
        };

        renderRooms();
    }

    content.addEventListener('click',event=>{
        if(event.target.closest('[data-retry]')){initializePage();return}
        const filter=event.target.closest('[data-act="rfilter"]');if(!filter||!renderRooms)return;
        pageState.rfilter=filter.dataset.k;const url=new URL(location.href);if(pageState.rfilter==='all')url.searchParams.delete('filter');else url.searchParams.set('filter',pageState.rfilter);history.replaceState(null,'',url);renderRooms();content.querySelector('[data-k="'+pageState.rfilter+'"]').focus();
    });
    initializePage();
})();
