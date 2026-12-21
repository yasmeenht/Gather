/* USERS — page rendering and its action handlers. */
adminUsers=function(){const rows=USERS;
return admShell('users','Users',`${window.GatherAdminData.page('users')?.total ?? 0} accounts`,`<div class="row g16 w" style="margin-bottom:16px">${searchField('users','Search name or email')}${filterSelect('users','status','All statuses',['Active','Inactive','Suspended','Unverified'])}</div><div class="tbl"><table><thead><tr><th>User</th><th>Joined</th><th>Gathers</th><th>Subscription</th><th>Status</th><th></th></tr></thead><tbody>${rows.map(user=>`<tr><td><div class="row g16">${av({name:user.n,c:user.c},'sm')}<div><b>${esc(user.n)}</b><div class="xs mut">${esc(user.e)}</div></div></div></td><td>${user.j}</td><td>${user.g}</td><td>${user.subscription}</td><td><span class="chip sm ${user.s==='Active'?'mint':'coral'}">${user.s}</span></td><td>${adminButton('Details','auser',user.id)}</td></tr>`).join('')||emptyAdmin(6,'No matching accounts')}</tbody></table></div>${pagination(rows,'users')}`);
};
ACT.auser=async element=>{
let user;
try { user=await window.GatherAdminData.detail('users',element.dataset.id); }
catch(error) { toast(error.message); return; }
modal(`<div class="row sp"><h3>${esc(user.n)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="mut mt16">${esc(user.e)} · joined ${user.j}</p><div class="row g8 w mt16"><span class="chip lil">${user.subscription}</span><span class="chip mint">${user.s}</span></div><p class="mt16">Activity: ${user.g} rooms created. Private conversations and planning preferences are excluded.</p>${user.status_reason?'<p class="mut mt16">'+esc(user.status_reason)+'</p>':''}<div class="row g8 w mt24">${['Active','Inactive','Suspended'].filter(status=>status!==user.s).map(status=>adminButton(status==='Active'?'Activate':status==='Inactive'?'Deactivate':'Suspend','auserstatus',user.id,`data-status="${status}"`)).join('')}</div>`);
};
ACT.auserstatus=element=>{
const user=USERS.find(user=>user.id===Number(element.dataset.id)),status=element.dataset.status;
if(!user)return;
confirmAdmin('Change account status',`Set ${user.n}'s account to ${status}?`,
    reason=>window.GatherAdminData.moderate('users',user.id,'status',status,reason,'Account updated'),
    {reasonMinimum:status==='Active'?0:3});
};
