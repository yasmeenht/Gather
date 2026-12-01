/* PLACES — page rendering and its action handlers. */
adminPlaces=function(){const filter=adminFilters.places;
const rows=APLACES.filter(place=>(!filter.query||(place.n+' '+place.a+' '+place.c).toLowerCase().includes(filter.query.toLowerCase()))&&(!filter.status||place.st===filter.status));
return admShell('places','Places',`${APLACES.length} places in the catalogue`,`<div class="row g16 w" style="margin-bottom:16px">${searchField('places','Search places or area')}${filterSelect('places','status','All statuses',['Live','Review','Hidden'])}</div><div class="tbl"><table><thead><tr><th>Place</th><th>Category</th><th>Area</th><th>Price</th><th>Status</th><th></th></tr></thead><tbody>${pageRows(rows,'places').map(place=>`<tr><td><div class="row g16"><div style="width:48px;height:48px;border-radius:14px;overflow:hidden;position:relative;flex:none">${photo(place.ph,{w:120,style:'position:absolute;inset:0'})}</div><b>${esc(place.n)}</b></div></td><td>${esc(place.c)}</td><td>${esc(place.a)}</td><td>${esc(place.pr)}</td><td><span class="chip sm line">${place.st}</span></td><td>${adminButton('Details','aplace',place.id)}</td></tr>`).join('')||emptyAdmin(6,'No matching places')}</tbody></table></div>${pagination(rows,'places')}`,`<button class="btn" data-act="addplace">${icon('plus')}Add place</button>`);
};
ACT.aplace=element=>{const place=APLACES.find(place=>place.id===element.dataset.id);
modal(`<div class="row sp"><h3>${esc(place.n)}</h3><button class="chip" data-act="close">${icon('x')}</button></div><p class="mut mt16">${esc(place.a)}</p><div class="row g8 w mt16"><a class="btn s w" href="https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(place.n+' '+place.a)}" target="_blank" rel="noopener">Google Maps</a>${safeLink(place.reservation)?`<a class="btn s w" href="${esc(safeLink(place.reservation))}" target="_blank" rel="noopener">Reservation link (example)</a>`:''}${safeLink(place.website)?`<a class="btn s w" href="${esc(safeLink(place.website))}" target="_blank" rel="noopener">Website</a>`:''}</div><p class="sm mt16">${esc(place.notes||'No curated notes yet.')}</p><div class="row g8 w mt24">${adminButton('Edit place','aplaceedit',place.id)}${adminButton('Remove','aplaceremove',place.id)}${adminButton(place.st==='Live'?'Hide':'Publish','aplacestatus',place.id)}</div>`);
};
function placeEditor(place){S.editPlaceId=place?place.id:null;
const data=place||{n:'',c:'Restaurant',a:'',pr:'',website:'',notes:''};

modal(`<div class="row sp"><h3>${place?'Edit place':'Add a place'}</h3><button class="chip" data-act="close">${icon('x')}</button></div><form data-form="adminplace" class="mt16"><p class="xs mut">Preview a catalogue entry. Changes reset on refresh.</p>${[['n','Name'],['c','Category'],['a','Location'],['pr','Price'],['website','Website URL'],['reservation','Reservation link'],['notes','Curated notes']].map(([key,label])=>`<label class="field mt16"><span>${label}</span><input class="in" name="${key}" value="${esc(data[key]||'')}"  ${['n','a','c'].includes(key)?'required':''} ${['website','reservation'].includes(key)?'type="url"':''}></label>`).join('')}<button class="btn blk">Save place</button></form>`);
}
ACT.addplace=()=>placeEditor(null);
ACT.aplaceedit=element=>placeEditor(APLACES.find(place=>place.id===element.dataset.id));
FORM.adminplace=form=>{const values=Object.fromEntries(new FormData(form));
if((values.website&&!safeLink(values.website))||(values.reservation&&!safeLink(values.reservation)))return toast('Use an http or https link');
let place=APLACES.find(place=>place.id===S.editPlaceId);
if(place){Object.assign(place,values);}else APLACES.unshift({...values,id:'manual-'+Date.now(),ph:'mideast',st:siteSettings.reviewPlaces?'Review':'Live',v:0});
saveAdminState();
closeModal();
rerender();
toast('Place updated');
};
ACT.aplaceremove=element=>{const place=APLACES.find(place=>place.id===element.dataset.id);

confirmAdmin('Remove place',`Remove ${place.n} from the catalogue?`,()=>{APLACES=APLACES.filter(item=>item.id!==place.id);
saveAdminState();
rerender();
toast('Place removed');
});
};
ACT.aplacestatus=element=>{const place=APLACES.find(place=>place.id===element.dataset.id);
confirmAdmin('Change visibility',`${place.st==='Live'?'Hide':'Publish'} ${place.n}?`,()=>{place.st=place.st==='Live'?'Hidden':'Live';
saveAdminState();
rerender();
toast('Visibility updated');
});
};
