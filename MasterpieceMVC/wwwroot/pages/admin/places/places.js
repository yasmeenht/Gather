/* PLACES — server-paged catalogue. */
adminPlaces=function(){const rows=APLACES;
return admShell('places','Places',`${GatherAdminData.page('places')?.total ?? 0} places in the catalogue`,`<div class="row g16 w" style="margin-bottom:16px">${searchField('places','Search places or area')}${filterSelect('places','status','All statuses',['Live','Review','Hidden'])}</div><div class="tbl"><table><thead><tr><th>Place</th><th>Category</th><th>Area</th><th>Price</th><th>Status</th><th></th></tr></thead><tbody>${rows.map(place=>`<tr><td><div class="row g16"><div style="width:48px;height:48px;border-radius:14px;overflow:hidden;position:relative;flex:none">${placeThumbnail(place.ph)}</div><b>${esc(place.n)}</b></div></td><td>${esc(place.c)}</td><td>${esc(place.a)}</td><td>${esc(place.pr)}</td><td><span class="chip sm line">${place.st}</span></td><td>${adminButton('Details','aplace',place.id)}</td></tr>`).join('')||emptyAdmin(6,'No matching places')}</tbody></table></div>${pagination(rows,'places')}`,`<button class="btn" data-act="addplace">${icon('plus')}Add place</button>`);
};
ACT.aplace=element=>{const place=APLACES.find(place=>place.id===Number(element.dataset.id));
modal(`<div class="row sp"><h3>${esc(place.n)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="mut mt16">${esc(place.a)}</p><div class="row g8 w mt16"><a class="btn s w" href="https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(place.n+' '+place.a)}" target="_blank" rel="noopener">Google Maps</a>${safeLink(place.reservation)?`<a class="btn s w" href="${esc(safeLink(place.reservation))}" target="_blank" rel="noopener">Reservation link</a>`:''}${safeLink(place.website)?`<a class="btn s w" href="${esc(safeLink(place.website))}" target="_blank" rel="noopener">Website</a>`:''}</div><p class="sm mt16">${esc(place.notes||'No curated notes yet.')}</p><div class="row g8 w mt24">${adminButton('Edit place','aplaceedit',place.id)}${adminButton(place.st==='Live'?'Hide':'Publish','aplacestatus',place.id)}</div>`);
};

function placeThumbnail(source) {
    const style='position:absolute;inset:0';
    if (source && (safeLink(source) || (source.startsWith('/assets/') || source.startsWith('/uploads/'))))
        return pim({src:esc(source)},{style});
    return '<div class="ph" style="'+style+'"><div class="art"><svg viewBox="0 0 400 300" preserveAspectRatio="xMidYMid slice" aria-hidden="true">'+window.GatherArt.fallbackArtwork.hills+'</svg></div></div>';
}
function placeEditor(place){
    const value = key => place?.[key] ?? '';
    const option = (key, label, selected) => `<option value="${esc(String(key))}" ${selected?'selected':''}>${esc(label)}</option>`;
    const select = (key, label, options) => `<label class="field mt16"><span>${label}</span><select class="in" name="${key}">${options.join('')}</select></label>`;
    modal(`<div class="row sp"><h3>${place?'Edit place':'Add a place'}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>
        <form data-form="adminplace" data-id="${place?.id ?? ''}" class="mt16">
        ${[['n','Name',120],['c','Category',80],['a','Location',140],['priceFrom','Price from (JD), empty when unknown',0],['mandatoryFeePerPerson','Required fee per person (JD)',0],['website','Website URL',500],['reservation','Reservation link',500],['notes','Curated notes',1000]].map(([key,label,max])=>
            `<label class="field mt16"><span>${label}</span><input class="in" name="${key}" value="${esc(String(value(key)))}" ${max?'maxlength="'+max+'"':''} ${['n','a','c'].includes(key)?'required':''} ${['website','reservation'].includes(key)?'type="url"':['priceFrom','mandatoryFeePerPerson'].includes(key)?'type="number" min="0" max="99999999.99" step="0.01"':''}></label>`).join('')}
        <label class="row g8 mt16"><input type="checkbox" name="confirmFreeEntry"> <span>Entry is free (use with a price of 0)</span></label>
        ${select('kind','Kind',['venue','destination'].map(kind=>option(kind,kind==='venue'?'Venue':'Destination',kind===value('kind'))))}
        ${select('cityId','City',[option('','No city',!value('cityId')),...GatherAdminData.cities().map(city=>option(city.id,city.name,city.id===value('cityId')))])}
        ${select('townSection','Town section',[['','None'],['local_favorites','Local favorites'],['things_to_do','Things to do'],['cultural_spots','Cultural spots'],['meeting_places','Meeting places']].map(([key,label])=>option(key,label,key===value('townSection'))))}
        <button class="btn blk">Save place</button></form>`);
}
ACT.addplace=()=>placeEditor(null);
ACT.aplaceedit=element=>placeEditor(APLACES.find(place=>place.id===Number(element.dataset.id)));
FORM.adminplace=async form=>{
    const submit=form.querySelector('button:last-child');
    if(submit.disabled)return;
    submit.disabled=true;
    const values=Object.fromEntries(new FormData(form));
    try{
        await gatherPost('/admin/api/places'+(form.dataset.id?'/'+form.dataset.id:''),{
            name:values.n,kind:values.kind,category:values.c,area:values.a,
            cityId:values.cityId?Number(values.cityId):null,priceFrom:values.priceFrom?Number(values.priceFrom):null,
            mandatoryFeePerPerson:values.mandatoryFeePerPerson?Number(values.mandatoryFeePerPerson):null,
            confirmFreeEntry:values.confirmFreeEntry==='on'&&values.priceFrom!==''&&Number(values.priceFrom)===0,
            website:values.website,reservation:values.reservation,notes:values.notes,townSection:values.townSection||null
        });
        closeModal();
        await GatherAdminData.refresh('places');
        toast('Place updated');
    }catch(error){toast(error.message);}
    finally{submit.disabled=false;}
};
ACT.aplacestatus=element=>{
    const place=APLACES.find(place=>place.id===Number(element.dataset.id));
    if(!place)return;
    const action=place.st==='Live'?'Hide':'Publish';
    confirmAdmin('Change visibility',action+' '+place.n+'?',
        ()=>GatherAdminData.moderate('places',place.id,'status',action==='Hide'?'hidden':'live',null,'Visibility updated'));
};
