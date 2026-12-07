/* SETTINGS — page rendering and its action handlers. */
const storedPartnerPrices = document.getElementById('app').dataset;
siteSettings.partnerMonthly = Number(storedPartnerPrices.partnerMonthly);
siteSettings.partnerYearly = Number(storedPartnerPrices.partnerYearly);

let savingPartnerSettings = false;
function settingsInput(key,label,type='text'){return `<label class="field mt16"><span>${label}</span><input class="in" name="${key}" type="${type}" value="${esc(String(siteSettings[key]))}" ${type==='number'?(key==='partnerMonthly'||key==='partnerYearly'?'min="0.01" max="99999999.99" step="0.01" required':'min="0" max="10000" required'):''} ${['name','contact'].includes(key)?'required':''}></label>`;
}
function settingsSwitch(key,label,description){return `<div class="setrow"><div><b>${label}</b><div class="sm mut">${description}</div></div><input type="checkbox" class="sw" name="${key}" ${siteSettings[key]?'checked':''} aria-label="${label}" style="appearance:none;cursor:pointer"></div>`;
}
adminSettings=function(){return admShell('settings','Settings','Preview rules, appearance and defaults.',`<form data-form="adminsettings"><div class="grid g2" style="align-items:start"><div class="card"><h3>General settings</h3>${settingsInput('name','Website name')}${settingsInput('logo','Logo URL','url')}${settingsInput('contact','Contact email','email')}${settingsSwitch('maintenance','Maintenance mode','Pause regular user pages')}${settingsSwitch('signups','Allow new sign-ups','People can create accounts')}${settingsSwitch('verification','Require email verification','Verify before first Gather')}</div><div class="card"><h3>Appearance & content</h3><div class="grid g2">${settingsInput('primary','Primary color','color')}${settingsInput('secondary','Secondary color','color')}</div>${settingsInput('heroTitle','Homepage hero title')}${settingsInput('heroDescription','Hero description')}${settingsInput('heroImage','Homepage image URL','url')}${settingsInput('sectionText','How it works introduction')}${settingsInput('featureText','Feature description')}<div id="settings-preview" class="card mt16" style="background:${siteSettings.primary};color:#fff"><b>${esc(siteSettings.heroTitle||'Good places are better together.')}</b><p class="sm mt8">${esc(siteSettings.heroDescription||'Plan together, decide together.')}</p></div></div><div class="card"><h3>Plans & access</h3>${settingsInput('partnerMonthly','Partner price per month (JD)','number')}${settingsInput('partnerYearly','Partner price per year (JD)','number')}${settingsInput('maxParticipants','Maximum room participants','number')}${settingsSwitch('galleries','Shared galleries','Enable shared memories')}${settingsSwitch('zoom','Zoom integration','Allow members to open Zoom') }<p class="xs mut mt16">No private meeting controls or invented usage statistics.</p></div><div class="card"><h3>Moderation</h3>${settingsSwitch('reviewPlaces','Review new places','Hold curated additions for approval')}${settingsSwitch('photoReporting','Photo reporting','Members can report gallery photos')}${settingsSwitch('sealedVoting','Hide results until all voted','Sealed voting default')}${settingsSwitch('digest','Weekly digest to admins','Saved preference for future email integration')}<p class="xs mut mt16">Saved changes stay across admin pages until this preview is reloaded.</p></div></div><div class="row g8 mt24"><button class="btn blk">Save changes</button><button class="btn w" type="button" data-act="settingscancel">Cancel</button></div></form>`);
};
ACT.settingscancel=()=>{rerender();
toast('Unsaved changes discarded');
};
FORM.adminsettings=async form=>{if(savingPartnerSettings)return;const data=new FormData(form),next={...siteSettings};
Object.keys(ADMIN_DEFAULTS).forEach(key=>{next[key]=typeof ADMIN_DEFAULTS[key]==='boolean'?data.has(key):typeof ADMIN_DEFAULTS[key]==='number'?Number(data.get(key)):String(data.get(key)||'').trim();
});
if(!(next.partnerMonthly>0)||!(next.partnerYearly>0))return toast('Partner prices must be more than 0');
if(!Number.isInteger(next.maxParticipants)||next.maxParticipants<2)return toast('Maximum participants must be at least 2');
for(const key of ['logo','heroImage'])if(next[key]&&!safeLink(next[key]))return toast('Images need an http or https URL');
const pricesChanged=next.partnerMonthly!==siteSettings.partnerMonthly||next.partnerYearly!==siteSettings.partnerYearly;
if(pricesChanged){
    savingPartnerSettings=true;
    const submit=form.querySelector('button:not([type="button"])');
    submit.disabled=true;
    try {
        await gatherPost('/admin/api/settings/prices',{partnerMonthly:next.partnerMonthly,partnerYearly:next.partnerYearly});
    } catch(error) {
        return toast(error.message);
    } finally {
        savingPartnerSettings=false;
        submit.disabled=false;
    }
}
siteSettings=next;
saveAdminState();
closeModal();
rerender();
toast(pricesChanged?'Partner prices saved':'Settings preview updated');
};
document.addEventListener('input',event=>{const form=event.target.closest('[data-form="adminsettings"]');
if(!form)return;
const preview=document.querySelector('#settings-preview');
if(preview){preview.style.background=form.elements.primary.value;
preview.querySelector('b').textContent=form.elements.heroTitle.value||'Good places are better together.';
preview.querySelector('p').textContent=form.elements.heroDescription.value||'Plan together, decide together.';
}});
