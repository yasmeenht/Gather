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
        const dialog=document.createElement('div');dialog.className='modal roomsNotifications';dialog.role='dialog';dialog.setAttribute('aria-modal','true');dialog.setAttribute('aria-labelledby','notificationHeading');
        dialog.innerHTML='<div class="row sp"><h3 id="notificationHeading" style="font-size:2rem">Notifications</h3><button class="chip modalClose" data-close aria-label="Close notifications">×</button></div>';
        const list=document.createElement('div');list.className='roomsNotificationList';
        list.textContent='Loading notifications…';
        dialog.append(list);scrim.append(dialog);document.body.append(scrim);document.body.style.overflow='hidden';dialog.querySelector('button').focus();
        scrim.addEventListener('click',event=>{if(event.target===scrim||event.target.closest('[data-close]'))closeModal()});
        try {
            const notifications=await GatherMessages.notifications();
            list.replaceChildren();
            if (!notifications.length) list.textContent='All caught up.';
            for(const item of notifications){
                const row=document.createElement('div');row.className='roomsNotification';
                const avatar=document.createElement('span');avatar.className='av c'+item.actorColor;
                avatar.textContent=(item.actorName||'Gather').trim().split(/\s+/).map(word=>word[0]).join('').slice(0,2);
                const text=document.createElement('div');text.className='roomsNotificationText';const title=document.createElement('b');title.textContent=item.title;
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
        if (event.key === 'Tab') {
            const controls = [...dialog.querySelectorAll('button, a[href]')];
            const first = controls[0], last = controls.at(-1);
            if (event.shiftKey && document.activeElement === first) {
                event.preventDefault();
                last.focus();
            } else if (!event.shiftKey && document.activeElement === last) {
                event.preventDefault();
                first.focus();
            }
        }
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

    const getRoomStatus = room => window.GatherRoomActions.status(room);

    function roomsNeedingMe() {
        return rooms.filter(room => window.GatherRoomActions.needsYou(room));
    }

    function roomsView(){
        const filterName=pageState.rfilter||'all';
        const list=rooms.filter(room=>filterName==='all'||(filterName==='need'&&roomsNeedingMe().includes(room))||(filterName==='plan'&&['setup','prefs','recs','vote'].includes(room.stage))||(filterName==='final'&&room.stage==='final'));
        const percentage=room=>({setup:8,prefs:30,recs:52,vote:72,final:92,done:100}[room.stage]);
        return `<div class="page"><div class="wide">
   <div class="row sp w g24" style="align-items:flex-end"><div><div class="cap" style="color:var(--cob)">Your rooms</div><h1 class="mt16" style="font-size:clamp(3rem,7vw,6rem)">Rooms</h1></div><a class="btn l" href="../create/create.html">${icon('plus')}Create a Gather</a></div>
   <div class="filters mt32"${rooms.length?'':' style="display:none"'}>${[['all','All'],['need','Needs you'],['plan','Planning'],['final','Locked in']].map(([key,l])=>`<button class="chip ${filterName===key?'on':''}" data-act="rfilter" data-k="${key}" aria-pressed="${filterName===key}">${l}</button>`).join('')}</div>
   <div class="grid mt24 roomsGrid" style="grid-template-columns:repeat(auto-fill,minmax(360px,1fr));gap:26px">${list.map((room,index)=>{ const value=getRoomStatus(room),target=getRoomType(room); return `
    <article class="tilt rv" style="--i:${index};--hr:${[-1.5,1.2][index%2]}deg;background:#fff;border-radius:32px;overflow:hidden;box-shadow:var(--sh);text-decoration:none;display:block">
     ${photo(target.ph,{cls:'zoom',w:700,style:'height:200px',inner:`<span class="chip sm ov" style="left:14px;top:14px;background:${target.color};color:#fff">${icon(target.ic)}${target.short}</span><span class="chip sm ov" style="right:14px;top:14px">${room.window.split(',')[0]}</span>`})}
     <div style="padding:20px 22px 22px"><h3 style="font-size:1.7rem"><a class="roomTitleLink" href="${window.GatherRoomActions.destination('room/' + room.id)}">${escapeHtml(room.name)}</a></h3>${room.area?`<p class="sm mut mt8">${icon('pin')} ${escapeHtml(room.area)}</p>`:''}
      <div class="row sp mt16"><span class="sm b roomStatus">${escapeHtml(value.text)}</span></div>${window.GatherRoomActions.isInvitation(room)?'':prog(percentage(room),'cob mt8')}
      <div class="row sp mt16 roomFooter">${renderAvatarStack(getRoomMembers(room).filter(member=>member.joined),'sm')}<a class="btn s ${value.cls==='a'?'y':value.cls==='b'?'':'m'}" href="${window.GatherRoomActions.destination(value.to)}">${escapeHtml(value.cta)}</a></div></div></article>`}).join('')||(rooms.length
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
        iconPaths = window.GatherArt.iconPaths;

        icon = (iconName,className='')=>`<svg class="ic ${className}" viewBox="0 0 24 24" aria-hidden="true">${iconPaths[iconName]||''}</svg>`;
    }

    // Keep the original illustration behind each photo when an external image fails.
    function configurePhotoCatalog() {

/* ---------- photography ---------- */
/* [unsplash id, scene, g1, g2] — hotlinked; every photo has a drawn fallback so nothing ever looks broken */
        photoCatalog = projectData.photos;

        fallbackArtwork = window.GatherArt.fallbackArtwork;

        unsplashUrl = (id,width)=>`https://images.unsplash.com/photo-${id}?auto=format&fit=crop&w=${width}&q=70`;

        person = id=>people[id]||{id,name:id,c:0};

        renderAvatar = (member,className='',extra='')=>`<span class="av c${member.c} ${className}" title="${escapeHtml(member.name)}" ${extra}>${member.avatar?`<img src="${escapeHtml(member.avatar)}" alt="">`:member.id==='me'&&typeof pageState!=='undefined'&&pageState.me&&pageState.me.avatar?`<img src="${pageState.me.avatar}" alt="">`:initials(member.name)}</span>`;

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
