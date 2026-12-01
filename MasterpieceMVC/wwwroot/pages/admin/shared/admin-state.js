/* Gather admin improvements. Uses the prototype's existing components and action dispatcher. */
const ADMIN_DEFAULTS={name:'Gather',contact:'hello@gather.example',logo:'',maintenance:false,primary:'#3347ff',secondary:'#ffe17a',heroTitle:'Good places are better together.',heroDescription:'',heroImage:'',sectionText:'',featureText:'',partnerMonthly:15,partnerYearly:150,maxParticipants:20,galleries:true,zoom:true,signups:true,verification:true,reviewPlaces:true,photoReporting:true,sealedVoting:true,digest:false};
let siteSettings={...ADMIN_DEFAULTS};
let demoSession={role:'admin'};
const adminFilters={users:{query:'',status:'',page:1},rooms:{query:'',status:'',date:'',page:1},places:{query:'',status:'',source:'',page:1},reports:{status:'',page:1}};
USERS.forEach((user,index)=>user.subscription=index%3===0?'Plus':'Free');
APLACES.forEach((place,index)=>{place.id='place-'+index;place.reservation='https://example.com/reservations/'+encodeURIComponent(place.id);place.website='';place.notes='';});
ROOMS.forEach((room,index)=>{room.createdDate='2026-10-'+String(1+index%12).padStart(2,'0');room.adminStatus='Active';});
REPORTS=REPORTS.filter(report=>report.t==='Photo');
ARCHIVE.forEach(gallery=>gallery.photos.forEach((photo,index)=>photo.id=photo.id||gallery.id+'-photo-'+index));
const firstGallery=ARCHIVE.find(gallery=>gallery.photos.length);
if(firstGallery){const picture=firstGallery.photos[0];picture.id=picture.id||'seed-photo';REPORTS[0]={id:1,t:'Photo',w:'Gallery · '+firstGallery.name,why:'Photo uploaded without permission',by:'Demo member',sev:'Medium',st:'Open',date:'2026-10-12',galleryId:firstGallery.id,photoId:picture.id,photo:{...picture}};}
// The parent preview owns this memory, so edits survive admin navigation until a full reload.
const ADMIN_STATE_KEY = 'gather.admin.v1';
function readAdminState() {
    try { return JSON.parse(window.GatherPreviewState.getItem(ADMIN_STATE_KEY)) || null; }
    catch { return null; }
}
function loadAdminState() {
    const saved = readAdminState();
    if (saved?.version === 1) {
        USERS = saved.users || USERS;
        ROOMS = saved.rooms || ROOMS;
        ARCHIVE = saved.archive || ARCHIVE;
        REPORTS = saved.reports || REPORTS;
        APLACES = saved.places || APLACES;
        siteSettings = {...ADMIN_DEFAULTS, ...saved.settings};
        demoSession = saved.session || demoSession;
        for (const [key, value] of Object.entries(saved.filters || {})) {
            if (adminFilters[key]) Object.assign(adminFilters[key], value);
        }
    }
    try {
        const created = JSON.parse(window.GatherPreviewState.getItem('gather.rooms.created.v1'))?.rooms || [];
        for (const room of created) {
            const existing = ROOMS.find(item => item.id === room.id);
            const merged = {...room, adminStatus:existing?.adminStatus || room.adminStatus || 'Active',
                createdDate: existing?.createdDate || room.startDate || ''};
            if (existing) Object.assign(existing, merged);
            else ROOMS.unshift(merged);
        }
    } catch { /* A new preview may have no created rooms yet. */ }
}
function saveAdminState() {
    window.GatherPreviewState.setItem(ADMIN_STATE_KEY, JSON.stringify({version:1,
        users:USERS, rooms:ROOMS, archive:ARCHIVE, reports:REPORTS, places:APLACES,
        settings:siteSettings, filters:adminFilters, session:demoSession}));
    const created = JSON.parse(window.GatherPreviewState.getItem('gather.rooms.created.v1') || '{"rooms":[]}');
    for (const room of created.rooms || []) {
        const moderated = ROOMS.find(item => item.id === room.id);
        if (moderated) room.adminStatus = moderated.adminStatus;
    }
    if (created.rooms?.length) window.GatherPreviewState.setItem('gather.rooms.created.v1', JSON.stringify(created));
    window.dispatchEvent(new Event('gather:admin-changed'));
}
loadAdminState();
function adminButton(label,action,id,extra=''){return `<button class="btn s ghost" data-act="${action}" data-id="${esc(String(id))}" ${extra}>${label}</button>`;}
function emptyAdmin(columns,label){return `<tr><td colspan="${columns}" style="text-align:center;padding:40px"><h3>${label}</h3><p class="mut mt8">Try another search or clear the filters.</p><button class="btn s mt16" data-act="aclear">Clear filters</button></td></tr>`;}
function pageRows(rows,key){const filter=adminFilters[key];filter.page=Math.min(filter.page,Math.max(1,Math.ceil(rows.length/8)));return rows.slice((filter.page-1)*8,filter.page*8);}
function pagination(rows,key){const filter=adminFilters[key],pages=Math.max(1,Math.ceil(rows.length/8));return `<div class="row sp w g16 mt16"><span class="sm mut">${rows.length} results · page ${filter.page} of ${pages}</span><div class="row g8"><button class="btn s w" data-act="apage" data-key="${key}" data-dir="-1" ${filter.page===1?'disabled':''}>Previous</button><button class="btn s w" data-act="apage" data-key="${key}" data-dir="1" ${filter.page===pages?'disabled':''}>Next</button></div></div>`;}
function filterSelect(key,field,label,values){return `<select class="in" aria-label="${label}" data-admin-filter="${field}" data-key="${key}" style="width:auto"><option value="">${label}</option>${values.map(value=>`<option ${adminFilters[key][field]===value?'selected':''}>${value}</option>`).join('')}</select>`;}
function searchField(key,placeholder){return `<input class="in" data-admin-filter="query" data-key="${key}" value="${esc(adminFilters[key].query)}" aria-label="${placeholder}" placeholder="${placeholder}" style="max-width:360px">`;}
function confirmAdmin(title,message,action){S.adminConfirm=action;modal(`<div class="row sp"><h3>${esc(title)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="mt16">${esc(message)}</p><div class="row g8 mt24"><button class="btn w" data-act="close">Cancel</button><button class="btn blk" data-act="aconfirm">Confirm</button></div>`);}
ACT.aconfirm=()=>{const action=S.adminConfirm;S.adminConfirm=null;closeModal();if(action)action();};
ACT.aclear=()=>{const key=CUR.args[0];if(adminFilters[key]){Object.keys(adminFilters[key]).forEach(field=>adminFilters[key][field]=field==='page'?1:'');rerender();}};
ACT.apage=element=>{adminFilters[element.dataset.key].page+=Number(element.dataset.dir);rerender();};
function updateAdminFilter(event){const input=event.target;if(!input.dataset.adminFilter)return;const filter=adminFilters[input.dataset.key];filter[input.dataset.adminFilter]=input.value;filter.page=1;const field=input.dataset.adminFilter,key=input.dataset.key,pos=input.selectionStart;rerender();const replacement=document.querySelector(`[data-admin-filter="${field}"][data-key="${key}"]`);if(replacement){replacement.focus();if(pos!==null&&replacement.type!=='date')replacement.setSelectionRange(pos,pos);}}
document.addEventListener('input',event=>{if(event.target.dataset.adminFilter==='query'){updateAdminFilter(event);saveAdminState();}});
document.addEventListener('change',event=>{if(event.target.dataset.adminFilter&&event.target.dataset.adminFilter!=='query'){updateAdminFilter(event);saveAdminState();}});
const originalAdminShell=admShell;
admShell=function(...args){return originalAdminShell(...args).replace('<div style="flex:1"></div>','<div style="flex:1"></div><a href="#/login" data-act="adminlogout">'+icon('back')+'<span>Log out</span></a>');};
const originalAdmin=V.admin;
V.admin=(tab='')=>demoSession.role==='admin'?originalAdmin(tab):authShell(`${brand()}<h2>Admin access required</h2><p class="mut mt16">Sign in with the administrator demo account to manage Gather.</p><a class="btn mt24" href="#/login">Go to login</a><a class="link mt16" href="#/">Return to Gather</a>`);
const originalLogin=V.login;
V.login=()=>originalLogin().replace('</form>','<p class="xs mut mt16">Frontend demo: use admin@gather.example for admin access; any other email opens the user interface. No credentials are verified.</p></form>');
FORM.login=form=>{const email=(form.querySelector('input[type="email"]').value||'').trim().toLowerCase();demoSession={role:email==='admin@gather.example'?'admin':'user'};go(demoSession.role==='admin'?'admin':'dashboard');};
ACT.adminlogout=()=>{demoSession={role:null};saveAdminState();go('login');};
function safeLink(value){try{const url=new URL(value);return ['https:','http:'].includes(url.protocol)?url.href:'';}catch(error){return '';}}
const originalHomeInit=INIT.home;
INIT.home=function(...args){if(siteSettings.heroTitle){const title=document.querySelector('#htext h1');if(title)title.textContent=siteSettings.heroTitle;}if(siteSettings.heroDescription){const description=document.querySelector('#htext .lead');if(description)description.textContent=siteSettings.heroDescription;}if(siteSettings.sectionText){const section=document.querySelector('#how p');if(section)section.textContent=siteSettings.sectionText;}if(siteSettings.featureText){const feature=document.querySelector('#features .txt p');if(feature)feature.textContent=siteSettings.featureText;}if(originalHomeInit)originalHomeInit(...args);};
const originalHydrate=hydrate;
hydrate=function(...args){document.documentElement.style.setProperty('--cob',siteSettings.primary);document.documentElement.style.setProperty('--but',siteSettings.secondary);if(!siteSettings.heroImage)document.documentElement.style.removeProperty('--hero');if(siteSettings.heroImage)document.documentElement.style.setProperty('--hero',`url("${safeLink(siteSettings.heroImage)}")`);document.querySelectorAll('.brand').forEach(brand=>{Array.from(brand.childNodes).filter(node=>node.nodeType===3&&node.textContent.includes('Gather')).forEach(node=>node.textContent=siteSettings.name);if(siteSettings.logo){const mark=brand.querySelector('.mark');if(mark)mark.innerHTML=`<img src="${esc(safeLink(siteSettings.logo))}" alt="" style="width:100%;height:100%;object-fit:contain">`;}});document.querySelectorAll('a[href^="mailto:"]').forEach(link=>link.href='mailto:'+siteSettings.contact);return originalHydrate(...args);};
const originalCreate=ACT.ccreate;
ACT.ccreate=()=>{originalCreate();const room=ROOMS[0];room.createdDate=new Date().toISOString().slice(0,10);room.adminStatus='Active';saveAdminState();};
const originalGallery=V.gallery;
V.gallery=(...args)=>siteSettings.galleries?originalGallery(...args):`<div class="page wrap"><h2>Shared galleries are currently disabled</h2><a class="btn mt24" href="#/dashboard">Back to Gather</a></div>`;
const originalRender=render;
render=function(options={}){const route=parse();if(siteSettings.maintenance&&demoSession.role!=='admin'&&!AUTH.includes(route.name)&&route.name!=='admin'){app().innerHTML=`<div class="page wrap"><h1>We’ll be back soon</h1><p class="mut mt16">${esc(siteSettings.name)} is under maintenance. Contact ${esc(siteSettings.contact)}.</p><a class="btn mt24" href="#/login">Administrator login</a></div>`;return;}if(['room','prefs','combine','recs','vote','final','invite'].includes(route.name)){const target=ROOMS.find(room=>room.id===route.args[0]);if(target&&target.adminStatus==='Suspended'){app().innerHTML='<div class="page wrap"><h2>This room is suspended</h2><a class="btn mt24" href="#/rooms">Back to rooms</a></div>';return;}}originalRender(options);};
/* Keep optional-feature controls connected to the existing user flows. */
const originalInviteMember=ACT.invite1;
ACT.invite1=element=>{const target=room(element.dataset.r);if(target.members.length>=siteSettings.maxParticipants)return toast('This room has reached the participant limit');originalInviteMember(element);};
const originalAddInvite=ACT.addinv;
ACT.addinv=element=>{const target=room(element.dataset.r);if(target.members.length>=siteSettings.maxParticipants)return toast('This room has reached the participant limit');originalAddInvite(element);};
const originalMeetCard=meetCard;
meetCard=room=>siteSettings.zoom?originalMeetCard(room):'';
const originalAddMeeting=ACT.addmeet;
ACT.addmeet=element=>{if(!siteSettings.zoom)return toast('Zoom integration is disabled');originalAddMeeting(element);};
const originalRegister=V.register;
V.register=()=>siteSettings.signups?originalRegister():authShell(`${brand()}<h2>Sign-ups are paused</h2><a class="btn mt24" href="#/login">Log in</a>`);
FORM.register=()=>{if(!siteSettings.signups)return toast('Sign-ups are paused');if(siteSettings.verification)go('verify');else{demoSession={role:'user'};go('dashboard');}};
const originalVoteView=V.vote;
V.vote=(id,...args)=>{const html=originalVoteView(id,...args);if(siteSettings.sealedVoting)return html;const target=room(id),counts=[0,0,0];Object.values(target.votes||{}).forEach(vote=>counts[vote]++);return html+'<div class="wrap card mt24"><h3>Current votes</h3><p class="mut mt16">'+counts.map((count,index)=>'Option '+(index+1)+': '+count).join(' · ')+'</p></div>';};
const originalFeaturePanel=featPanel;
featPanel=index=>{let html=originalFeaturePanel(index);if(siteSettings.featureText&&index===0)html=html.replace(FEAT[0][2],esc(siteSettings.featureText));return html;};


const originalFooter=footer;
footer=()=>originalFooter()+ '<div class="wide sm mut" style="padding-bottom:24px">Contact <a class="link" href="mailto:'+esc(siteSettings.contact)+'">'+esc(siteSettings.contact)+'</a></div>';
