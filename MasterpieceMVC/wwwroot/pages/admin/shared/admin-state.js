/* Gather admin improvements. Uses the prototype's existing components and action dispatcher. */
const ADMIN_DEFAULTS={name:'Gather',contact:'hello@gather.example',logo:'',maintenance:false,primary:'#3347ff',secondary:'#ffe17a',heroTitle:'Good places are better together.',heroDescription:'',heroImage:'',sectionText:'',featureText:'',partnerMonthly:15,partnerYearly:150,maxParticipants:20,galleries:true,zoom:true,signups:true,verification:true,reviewPlaces:true,photoReporting:true,sealedVoting:true,digest:false};
let siteSettings={...ADMIN_DEFAULTS};
const adminFilters={users:{query:'',status:'',page:1},rooms:{query:'',status:'',date:'',page:1},places:{query:'',status:'',page:1},reports:{status:'',page:1}};
function adminButton(label,action,id,extra=''){return `<button class="btn s ghost" data-act="${action}" data-id="${esc(String(id))}" ${extra}>${label}</button>`;}
function emptyAdmin(columns,label){return `<tr><td colspan="${columns}" style="text-align:center;padding:40px"><h3>${label}</h3><p class="mut mt8">Try another search or clear the filters.</p><button class="btn s mt16" data-act="aclear">Clear filters</button></td></tr>`;}
function pagination(rows,key){
const filter=adminFilters[key],server=window.GatherAdminData?.page(key);
const total=server?.total ?? rows.length, size=server?.size ?? 8, current=server?.page ?? filter.page;
const pages=Math.max(1,Math.ceil(total/size));return `<div class="row sp w g16 mt16"><span class="sm mut">${total} results · page ${current} of ${pages}</span><div class="row g8"><button class="btn s w" data-act="apage" data-key="${key}" data-dir="-1" ${current===1?'disabled':''}>Previous</button><button class="btn s w" data-act="apage" data-key="${key}" data-dir="1" ${current===pages?'disabled':''}>Next</button></div></div>`;}
function filterSelect(key,field,label,values){return `<select class="in" aria-label="${label}" data-admin-filter="${field}" data-key="${key}" style="width:auto"><option value="">${label}</option>${values.map(value=>`<option ${adminFilters[key][field]===value?'selected':''}>${value}</option>`).join('')}</select>`;}
function searchField(key,placeholder){return `<input class="in" data-admin-filter="query" data-key="${key}" value="${esc(adminFilters[key].query)}" aria-label="${placeholder}" placeholder="${placeholder}" style="max-width:360px">`;}
function confirmAdmin(title,message,action,{reasonMinimum=0}={}){S.adminConfirm=action;modal(`<div class="row sp"><h3>${esc(title)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="mt16">${esc(message)}</p>${reasonMinimum ? '<label class="field mt16"><span>Reason</span><textarea class="in" data-admin-reason rows="3" maxlength="300" minlength="'+reasonMinimum+'" required></textarea></label>' : ''}<div class="row g8 mt24"><button class="btn w" data-act="close">Cancel</button><button class="btn blk" data-act="aconfirm">Confirm</button></div>`);}
ACT.aconfirm=()=>{
    const field=document.querySelector('[data-admin-reason]');
    const reason=field?.value.trim();
    if(field && (reason.length<field.minLength || reason.length>field.maxLength)){
        field.focus();
        toast(field.minLength===1 ? 'Enter a reason.' : 'Enter a reason between 3 and 300 characters.');
        return;
    }
    const action=S.adminConfirm;
    S.adminConfirm=null;
    closeModal();
    action?.(reason);
};
ACT.aclear=()=>{const key=CUR.args[0];if(adminFilters[key]){Object.keys(adminFilters[key]).forEach(field=>adminFilters[key][field]=field==='page'?1:'');if(window.GatherAdminData?.supports(key))return window.GatherAdminData.refresh(key);rerender();}};
ACT.apage=element=>{adminFilters[element.dataset.key].page+=Number(element.dataset.dir);if(window.GatherAdminData?.supports(element.dataset.key))return window.GatherAdminData.refresh(element.dataset.key);rerender();};
function updateAdminFilter(event){const input=event.target;if(!input.dataset.adminFilter)return;const filter=adminFilters[input.dataset.key];filter[input.dataset.adminFilter]=input.value;filter.page=1;const field=input.dataset.adminFilter,key=input.dataset.key,pos=input.selectionStart;if(window.GatherAdminData?.supports(key))return window.GatherAdminData.refresh(key,input);rerender();const replacement=document.querySelector(`[data-admin-filter="${field}"][data-key="${key}"]`);if(replacement){replacement.focus();if(pos!==null&&replacement.type!=='date')replacement.setSelectionRange(pos,pos);}}
document.addEventListener('input',event=>{if(event.target.dataset.adminFilter==='query'){updateAdminFilter(event);}});
document.addEventListener('change',event=>{if(event.target.dataset.adminFilter&&event.target.dataset.adminFilter!=='query'){updateAdminFilter(event);}});
function safeLink(value){try{const url=new URL(value);return ['https:','http:'].includes(url.protocol)?url.href:'';}catch(error){return '';}}

ACT.adminlogout=async()=>{
    try {
        await gatherPost('/account/logout', new FormData());
        go('login');
    } catch (error) {
        toast(error.message);
    }
};
