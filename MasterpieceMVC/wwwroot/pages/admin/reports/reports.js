/* REPORTS — page rendering and its action handlers. */
adminReports=function(){const rows=REPORTS.filter(report=>!adminFilters.reports.status||report.st===adminFilters.reports.status);
return admShell('reports','Reports',`${REPORTS.filter(report=>report.st==='Open').length} open · photos and room reports`,`<div class="row g16 w" style="margin-bottom:16px">${filterSelect('reports','status','All statuses',['Open','Dismissed','Removed'])}</div><div class="col" style="gap:14px">${pageRows(rows,'reports').map(report=>`<div class="card t row sp w g16" style="${report.st!=='Open'?'opacity:.6':''}"><div class="row g16">${report.photo?`<div style="width:90px;height:90px;border-radius:14px;overflow:hidden;position:relative">${pim(report.photo,{w:200})}</div>`:`<span class="chip sm coral">Room</span>`}<div><b>${esc(report.w)}</b><div class="sm mut">${esc(report.why)} · ${report.date}</div><span class="chip sm ${report.st==='Open'?'but':'mint'}">${report.st}</span></div></div>${adminButton('Review','areport',report.id)}</div>`).join('')||'<div class="card"><h3>No reports to review</h3><p class="mut mt8">Reports submitted from Gather galleries or rooms will appear here.</p></div>'}</div>${pagination(rows,'reports')}`);
};
ACT.areport=element=>{const report=REPORTS.find(report=>report.id===Number(element.dataset.id));
modal(`<div class="row sp"><h3>Review ${report.t.toLowerCase()} report</h3><button class="chip" data-act="close">${icon('x')}</button></div>${report.photo?`<div style="height:280px;position:relative;overflow:hidden;border-radius:18px;margin-top:16px">${pim(report.photo,{w:600})}</div>`:''}<p class="mt16"><b>${esc(report.w)}</b><br>${esc(report.why)}<br>${report.date} · ${report.st}</p>${report.st==='Open'?`<div class="row g8 mt24">${adminButton('Dismiss report','amoderate',report.id,'data-status="Dismissed"')}${adminButton(report.t==='Photo'?'Remove photo':'Suspend room','amoderate',report.id,'data-status="Removed"')}</div>`:''}`);
};
ACT.amoderate=element=>{const report=REPORTS.find(report=>report.id===Number(element.dataset.id)),status=element.dataset.status;
confirmAdmin('Resolve report',status==='Dismissed'?'Dismiss this report and keep the content?':'Remove this reported photo or suspend the reported room?',()=>{report.st=status;
if(status==='Removed'){if(report.t==='Photo'){const gallery=arch(report.galleryId),picture=gallery.photos.find(photo=>photo.id===report.photoId);
if(picture)picture.removed=true;
}else{const room=ROOMS.find(room=>room.id===report.roomId);
if(room)room.adminStatus='Suspended';
}REPORTS.filter(item=>item.st==='Open'&&item.t===report.t&&(report.t==='Photo'?item.photoId===report.photoId&&item.galleryId===report.galleryId:item.roomId===report.roomId)).forEach(item=>item.st='Removed');
}saveAdminState();
rerender();
toast('Report '+status.toLowerCase());
});
};

