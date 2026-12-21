/* ROOMS — page rendering and its action handlers. */
adminRooms=function(){const filter=adminFilters.rooms;
const rows=ROOMS;
return admShell('rooms','Rooms',`${window.GatherAdminData.page('rooms')?.total ?? 0} rooms · metadata only`,`<div class="row g16 w" style="margin-bottom:16px">${searchField('rooms','Search room or creator')}${filterSelect('rooms','status','All statuses',['Active','Suspended','Flagged'])}<label class="sm">Created on or after <input class="in" type="date" data-admin-filter="date" data-key="rooms" value="${filter.date}"></label></div><div class="tbl"><table><thead><tr><th>Room</th><th>Creator</th><th>Created</th><th>Members</th><th>Status</th><th></th></tr></thead><tbody>${rows.map(room=>`<tr><td><b>${esc(room.name)}</b><div class="xs mut">${typeOf(room).short}</div></td><td>${esc(hostOf(room).name)}</td><td>${room.createdDate}</td><td>${room.members.length}</td><td><span class="chip sm ${room.adminStatus==='Active'?'mint':'coral'}">${room.adminStatus}</span></td><td>${adminButton('View','aroom',room.id)}</td></tr>`).join('')||emptyAdmin(6,'No matching rooms')}</tbody></table></div>${pagination(rows,'rooms')}`);
};
ACT.aroom=element=>{const room=ROOMS.find(room=>room.id===Number(element.dataset.id));
if(!room)return;
const status=room.adminStatus==='Active'?'Suspended':'Active';
modal(`<div class="row sp"><h3>${esc(room.name)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="mt16">Creator: ${esc(hostOf(room).name)}<br>Created: ${room.createdDate}<br>Participants: ${room.members.length}<br>Status: ${room.adminStatus}</p><p class="sm mut mt16">Only platform metadata is available. Private messages, preferences, and planning details are excluded.</p>${adminButton(status==='Active'?'Restore room':'Suspend room','aroomstatus',room.id,`data-status="${status}"`)}`);
};
ACT.aroomstatus=element=>{
const room=ROOMS.find(room=>room.id===Number(element.dataset.id)),status=element.dataset.status;
if(!room)return;
confirmAdmin('Moderate room',`Set ${room.name} to ${status}?`,
    reason=>window.GatherAdminData.moderate('rooms',room.id,'moderation',status,reason,'Room updated'),
    {reasonMinimum:status==='Suspended'?1:0});
};
