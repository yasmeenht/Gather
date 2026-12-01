/* ROOMS — page rendering and its action handlers. */
adminRooms=function(){const filter=adminFilters.rooms;
const rows=ROOMS.filter(room=>(!filter.query||(room.name+' '+hostOf(room).name).toLowerCase().includes(filter.query.toLowerCase()))&&(!filter.status||(filter.status==='Flagged'?REPORTS.some(report=>report.roomId===room.id&&report.st==='Open'):room.adminStatus===filter.status))&&(!filter.date||room.createdDate>=filter.date));
return admShell('rooms','Rooms',`${ROOMS.length} rooms · metadata only`,`<div class="row g16 w" style="margin-bottom:16px">${searchField('rooms','Search room or creator')}${filterSelect('rooms','status','All statuses',['Active','Suspended','Flagged'])}<label class="sm">Created on or after <input class="in" type="date" data-admin-filter="date" data-key="rooms" value="${filter.date}"></label></div><div class="tbl"><table><thead><tr><th>Room</th><th>Creator</th><th>Created</th><th>Members</th><th>Status</th><th></th></tr></thead><tbody>${pageRows(rows,'rooms').map(room=>`<tr><td><b>${esc(room.name)}</b><div class="xs mut">${typeOf(room).short}</div></td><td>${esc(hostOf(room).name)}</td><td>${room.createdDate}</td><td>${room.members.length}</td><td><span class="chip sm ${room.adminStatus==='Active'?'mint':'coral'}">${room.adminStatus}</span></td><td>${adminButton('View','aroom',room.id)}</td></tr>`).join('')||emptyAdmin(6,'No matching rooms')}</tbody></table></div>${pagination(rows,'rooms')}`);
};
ACT.aroom=element=>{const room=ROOMS.find(room=>room.id===element.dataset.id);
const status=room.adminStatus==='Active'?'Suspended':'Active';
modal(`<div class="row sp"><h3>${esc(room.name)}</h3><button class="chip" data-act="close">${icon('x')}</button></div><p class="mt16">Creator: ${esc(hostOf(room).name)}<br>Created: ${room.createdDate}<br>Participants: ${room.members.length}<br>Status: ${room.adminStatus}</p><p class="sm mut mt16">Only platform metadata is available. Private messages, preferences, and planning details are excluded.</p>${adminButton(status==='Active'?'Restore room':'Suspend room','aroomstatus',room.id,`data-status="${status}"`)}`);
};
ACT.aroomstatus=element=>{const room=ROOMS.find(room=>room.id===element.dataset.id),status=element.dataset.status;
confirmAdmin('Moderate room',`Set ${room.name} to ${status}?`,()=>{room.adminStatus=status;
saveAdminState();
rerender();
toast('Room updated');
});
};
