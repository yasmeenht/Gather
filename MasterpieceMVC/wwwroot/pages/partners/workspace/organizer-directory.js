// organizer-directory.js
/* The organizer directory an event organizer can open to see how groups find them. */
(() => {
const S=HubStore,W=HubWS,WS=HubWorkspace,E=HubVisuals.esc;
const service=WS.sections['events.services'];WS.sections['events.services']=(ws,s)=>service(ws,s)+`<div class="h-panel"><h2>How people find you</h2><p class="mut">Your profile appears in the organizer directory after you publish. People narrow the list, look through your portfolio and ask for a quote. Sending a brief does not book or pay for an event.</p><p class="mut">Edit the occasions you plan in your profile.</p><button class="btn ghost" data-organizer-browser>See the group’s organizer directory →</button></div>`;
let filters={area:'All',occasion:'All',size:0},directory=[];
const providers=()=>directory;
function browser(){const all=providers(),options=key=>['All',...new Set(all.flatMap(p=>Array.isArray(p[key])?p[key]:[p[key]]))];const select=(label,key,values)=>`<label class="field"><span>${label}</span><select class="in" data-browse-filter="${key}">${values.map(v=>`<option ${filters[key]===v?'selected':''}>${E(v)}</option>`).join('')}</select></label>`;const shown=all.filter(p=>(filters.area==='All'||p.area===filters.area)&&(filters.occasion==='All'||p.occasions.includes(filters.occasion))&&(!filters.size||p.max>=filters.size));HubUI.info(`<div class="organizer-browser"><span class="chip sm">Group view</span><h2>Find help planning your event</h2><p class="mut">Choose an organizer whose services fit your occasion, then share a brief for a custom quote.</p><div class="browser-filters">${select('Area','area',options('area'))}${select('Occasion','occasion',options('occasions'))}<label class="field"><span>Guests</span><input class="in" type="number" min="0" data-browse-filter="size" value="${filters.size||''}" placeholder="e.g. 20"></label></div><p>${shown.length} organizers match</p>${shown.map(p=>`<article class="organizer-result"><h3>${E(p.name)} </h3><p>${E(p.area)} · Up to ${p.max} guests</p><p>${E(p.scope)}</p><div class="h-tags">${p.occasions.map(t=>`<span class="chip sm">${E(t)}</span>`).join('')}</div><button class="btn ghost small" data-organizer-profile="${p.id}">View portfolio & details</button></article>`).join('')||'<p>No matches. Try another area, occasion, or guest count.</p>'}</div>`)}
const profile=p=>p&&HubEventProfile.openPublic(p.liveId,true);
document.addEventListener('input',e=>{if(e.target.dataset.eventFilter&&S.state.workspace){S.state.workspace.service[e.target.dataset.eventFilter]=e.target.value.split(',').map(v=>v.trim()).filter(Boolean)}});
document.addEventListener('change',e=>{const key=e.target.dataset.browseFilter;if(!key)return;filters[key]=key==='size'?Math.max(0,+e.target.value||0):e.target.value;browser()});
async function openOrganizerDirectory(){
 if(S.state.workspace?.eventProfile){
     try {directory=(await HubEventProfile.directory()).map(p=>({...p,id:String(p.id),liveId:p.id,ws:true,scope:''}));}
     catch(error){return HubShell.toast(error.message);}
 }
 browser();
}
document.addEventListener('click',e=>{if(e.target.closest('[data-organizer-browser]'))return openOrganizerDirectory();const p=e.target.closest('[data-organizer-profile]');if(p)return profile(providers().find(x=>x.id===p.dataset.organizerProfile));});
})();
