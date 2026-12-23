(() => {
const S=HubStore,W=HubWS,WS=HubWorkspace,E=HubVisuals.esc,originalRender=WS.render;
const steps=ws=>[ 
 {title:'Introduce yourself',sub:'Start with the story people will see on your card.',tab:'profile'},
 {title:ws.type==='events'?'Occasions':ws.type==='guide'?'Languages and experience':'Set the practical details',sub:ws.type==='events'?'Choose the occasions you plan.':ws.type==='guide'?'Tell travelers which languages you guide in.':'Choose your group sizes and opening hours.',tab:'profile'},
 {title:'Add your photos',sub:'Choose at least three photos or Gather scenes. Set your favourite as the cover.',tab:'gallery'},
 {title:ws.type==='restaurant'?'Build your menu':ws.type==='activity'?'Describe your activities':ws.type==='guide'?'Your guiding service':'Your planning service',sub:ws.type==='restaurant'?'Add your first menu item. You will need 5 dishes before you can publish.':ws.type==='activity'?'Describe what people can do, how pricing works, and whether booking is needed.':'Tell groups where you work, what you help with and how you quote.',tab:ws.type==='restaurant'?'menu':ws.type==='activity'?'activities':'services'},
 
 {title:'Review your listing',sub:'Check your details and see what’s needed before publishing.',tab:'review'}];
const field=(label,key,value,extra='')=>`<label class="field"><span>${label}</span><input class="in" data-pf="${key}" value="${E(value??'')}" ${extra}></label>`;
function intro(ws) {
    const p = ws.profile;
    return `<section class="h-panel setup-profile"><h2>Your listing</h2>
        <div class="setup-fields">${field(ws.type==='guide'?'Public name':'Business name','name',p.name)}${field('One-line introduction','tagline',p.tagline)}</div>
        <label class="field"><span>Your story <small>at least 40 characters</small></span><textarea class="in" rows="3" data-pf="description">${E(p.description)}</textarea></label>
        <details class="setup-contact"><summary>${ws.type==='guide'?'Contact from your application':'Contact and address from your application'}</summary>
            <div class="setup-fields">${ws.type==='guide'?field('WhatsApp number','whatsapp',p.whatsapp,'type="tel"'):field('District or neighbourhood','area',p.area)}${field('City','city',p.city)}${ws.type==='guide'?'':field('Street and building number','streetAddress',p.streetAddress)}${field('Phone','phone',p.phone)}${field('Email','email',p.email,'type="email"')}</div>${GatherPartnerLocation.field(p, [], true)}
        </details></section>`;
}
function details(ws){const p=ws.profile,cap=p.capacity;if(ws.type==='events')return window.GatherListingEditor.markup(ws);if(ws.type==='guide')return HubWorkspace.guideDetails(ws);return `${window.GatherListingEditor?.markup(ws) || ''}` + `<div class="h-panel setup-practical"><h2>Group capacity</h2>${cap?`<div class="h-cap">${[['Smallest group','minGroup'],['Biggest group','maxGroup'],['Total seats','seats']].map(([l,k])=>`<label class="field"><span>${l}</span><input class="in" type="number" min="1" data-cap="${k}" value="${cap[k]}"></label>`).join('')}</div>`:`<div class="h-cap">${field('Smallest group','minGroup',p.minGroup,'type="number" min="1"')}${field('Biggest group','maxGroup',p.maxGroup,'type="number" min="1"')}</div>`}${p.hours?'<h3 class="setup-hours-heading">Opening hours</h3><div class="setup-hours-tools"><p class="mut">Set one day and copy it if your hours are the same.</p><button class="btn ghost small" data-setup="copy-hours">Copy first open day</button></div>'+WS.hoursPanel(ws):field('Years of experience','experience',p.experience,'type="number" min="0"')+(ws.type==='guide'?`<div class="field"><span>Languages</span><div class="h-chips">${[...new Set(['Arabic','English','French','Spanish',...(p.languages||[])])].map(l=>`<button class="h-pick-chip ${p.languages.includes(l)?'on':''}" data-ws="pchip" data-key="languages" data-multi="1" data-value="${l}">${l}</button>`).join('')}</div><button class="h-linkbtn" data-ux="language">+ Other language</button></div>`:'')}${ws.type==='guide'?'<button class="btn ghost small" data-ux="expertise">Add expertise</button><p class="mut">'+E((ws.profile.expertise||[]).join(', '))+'</p>':''}</div>`}
function issue(ws,n){const p=ws.profile,c=p.capacity||p;if(n===0){if(!p.name.trim()||!p.tagline.trim()||p.description.trim().length<40||(ws.type!=='guide'&&!p.area.trim())||!p.city.trim()||!p.phone.trim()||!/^\S+@\S+\.\S+$/.test(p.email))return 'Add your name, introduction, story (40+ characters), location and valid contact details.';}
if(n===1 && ws.type==='events' && !ws.service?.occasions?.length)return 'Choose at least one occasion.';
if(n===1 && ws.type==='guide' && (!p.languages?.length || p.experience==='' || +p.experience<0))return 'Add experience and at least one language.';
if(n===1 && !['guide','events'].includes(ws.type)){if(!Number.isInteger(+c.minGroup)||+c.minGroup<1||!Number.isInteger(+c.maxGroup)||+c.maxGroup<+c.minGroup)return 'Choose whole group sizes, with the maximum at least the minimum.';if(p.capacity&&(!Number.isInteger(+c.seats)||+c.seats<+c.maxGroup))return 'Total seats must cover your largest group.';if(p.hours){const open=p.hours.filter(d=>!d.closed);if(!open.length||open.some(d=>!d.open||!d.close||d.open===d.close))return 'Set valid opening and closing times for at least one day.';}else if((ws.type==='guide'&&!p.languages.length)||p.experience===''||+p.experience<0)return 'Add your experience and, for guides, at least one language.';}
if(n===2&&ws.gallery.length<3)return 'Add at least three photos or scenes before continuing.';
if(n===3){if(ws.menu&&!ws.menu.items.some(i=>!i.hidden))return 'Add your first visible menu item before continuing.';if(ws.type==='activity'&&!ws.activities.some(a=>a.status==='active'))return 'Add at least one active activity.';if(ws.type==='guide'&&!ws.service?.places?.length)return 'List at least one specific place you guide.';if(['guide','events'].includes(ws.type)&&(!ws.service?.scope?.trim()||!ws.service?.availability?.trim()))return 'Describe your service and availability.';}
return '';}
function setupReview(ws) {
    const profile = ws.profile;
    const count = ws.counts.listings + ' listings';
    const address = [profile.streetAddress, profile.area, profile.city].filter(Boolean).join(', ');
    const missing = W.completion(ws).missing;
    return `<div class="setup-review">
        <section class="h-panel setup-review-overview"><header><div><h2>${E(profile.name)}</h2>
            <p class="setup-review-tagline">${E(profile.tagline)}</p></div><span class="chip but">Draft listing</span></header>
            <p class="mut">${E(profile.description)}</p>
            <dl class="setup-review-facts"><div><dt>Address</dt><dd>${E(address)}</dd></div>
                <div><dt>Gallery</dt><dd>${ws.gallery.length} photos</dd></div><div><dt>Listings</dt><dd>${E(count)}</dd></div></dl>
        </section>
        <section class="h-panel setup-publish-summary"><h2>Publishing checklist</h2>
            ${missing.length ? '<ul>' + missing.map(item => '<li><strong>' + E(item.label) + '</strong><span>' + E(item.hint) + '</span></li>').join('') + '</ul>' : '<p>Everything required is ready. You can publish from your profile preview.</p>'}</section>
    </div>`;
}
function setupRender(s){const ws=s.workspace,q=ws.setup,all=steps(ws),step=all[q.step];s.wsTab=step.tab==='review'?'profile':step.tab;let content='';if(q.step===0)content=intro(ws);else if(q.step===1)content=details(ws);else if(step.tab==='review'){content=setupReview(ws);}else{const section=WS.sections[ws.type+'.'+step.tab]||WS.sections[step.tab];content=section(ws,s);}
return `<div class="h-ws setup-shell" data-kind="${ws.type}" style="--tc:${HubData.types[ws.type].color};--tc2:${HubData.types[ws.type].color2}"><nav class="setup-top"><a class="h-brand" href="../home/home.html">Gather</a><span class="chip mint">Approved partner</span><span class="mut">${E(ws.profile.name)}</span>${window.GatherProviderHub.accountAction()}</nav><main class="setup-main"><div class="setup-progress"><span>Step ${q.step+1} of ${all.length}</span><span>${E(HubData.types[ws.type].name)}</span></div><div class="setup-track">${all.map((x,i)=>`<i class="${i<=q.step?'filled':''}"></i>`).join('')}</div><header class="setup-heading"><span class="hand">${q.step===0?'you’re approved — let’s make it yours':'a little at a time'}</span><h1>${step.title}</h1><p>${step.sub}</p></header><div class="setup-content">${content}</div>${q.error?`<p class="setup-error" role="alert">${E(q.error)}</p>`:''}<footer class="setup-footer"><button class="btn ghost" data-setup="back" ${q.step===0?'disabled':''}>← Back</button><small class="mut">Changes are saved to your workspace.</small><button class="btn" data-setup="next">${q.step===all.length-1?'Open my profile →':'Continue →'}</button></footer></main></div>`;}
WS.render=s=>{if(s.workspace&&!s.workspace.eventProfile&&!s.workspace.readOnly&&!s.workspace.setup.done)return setupRender(s);return originalRender(s)};
document.addEventListener('click',async e=>{const t=e.target.closest('[data-setup]');if(!t)return;const ws=S.state.workspace;if(!ws||ws.readOnly)return;const q=ws.setup,n=steps(ws).length;const a=t.dataset.setup;
if(a==='edit'&&q.done){ws.setup={step:0,done:false,error:'',reviewing:true};return WS.refresh();}
if(a!=='copy-hours'){
    if(a==='next'){
        const error=issue(ws,q.step);
        if(error){q.error=error;return WS.refresh();}
        if(q.step===n-1){
            for(let i=0;i<n-1;i++){const missing=issue(ws,i);if(missing){q.step=i;q.error=missing;return WS.refresh();}}
        }
    }
    t.disabled=true;
    try {
        if(a==='next' && !await HubApi.saveSetup(ws,q.step))return;
        const step=a==='edit'?0:a==='back'?Math.max(0,q.step-1):q.step+1;
        if(q.reviewing){
            if(step===5) ws.setup={step:4,done:true,error:''};
            else {q.step=step;q.error='';}
            WS.refresh();
        } else if(!await HubApi.change(ws,'setup',{step}))return;
        if(step===5){S.state.wsTab=ws.published?'profile':'preview';WS.refresh();} // a finished setup is still a draft, and Publish is on the preview
        else if(steps(ws)[step]?.tab==='menu') HubApi.loadMenu(ws);
    } finally { t.disabled=false; }
    return;
}if(a==='copy-hours'){const hours=ws.profile.hours;const first=hours.find(day=>!day.closed&&day.open&&day.close);if(!first)return HubShell.toast('Choose opening and closing times for one day first.');hours.filter(day=>!day.closed).forEach(day=>{day.open=first.open;day.close=first.close;day.rooftopOpen=first.rooftopOpen||''});HubApi.hours(ws);return WS.refresh()}});
// Navigation inside a setup step must not expose the dashboard prematurely.
const tabAction=WS.actions.tab;WS.actions.tab=(t,ws,s)=>{if(!ws.eventProfile&&!ws.setup.done&&!ws.readOnly)return;tabAction(t,ws,s)};
window.HubSetup={steps,issue,render:setupRender};
})();
