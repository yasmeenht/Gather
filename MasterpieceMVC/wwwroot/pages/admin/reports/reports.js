
/* REPORTS — server-paged records in the existing review workflow. */
adminReports = () => {
    const open = GatherAdminData.dashboard()?.openReports ?? 0;
    return admShell('reports','Reports',open+' open reports across Gather and partner listings.',
        `<div class="admin-toolbar">${filterSelect('reports','status','All statuses',['Open','Dismissed','Removed'])}</div><div class="admin-report-list">${REPORTS.map(report=>
            `<article class="card admin-report-row"><div class="admin-report-symbol" ${report.photo?'style="position:relative;overflow:hidden"':''}>${report.photo?pim(report.photo,{style:'position:absolute;inset:0'}):icon(report.t==='Listing'?'pin':'flag')}</div><div class="admin-report-copy"><div class="row g8 w"><span class="chip sm ${report.st==='Open'?'but':report.st==='Removed'?'coral':'lil'}">${report.st}</span><span class="admin-source">${report.t}</span></div><h3>${esc(report.w)}</h3><p class="sm mut">${esc(report.why)}</p><p class="xs mut mt8">${report.date}</p></div>${adminButton('Review','areport',report.id)}</article>`).join('') ||
            '<div class="card admin-empty"><h3>All clear</h3><p>No reports match this status.</p></div>'}</div>${pagination(REPORTS,'reports')}`);
};
ACT.areport=element=>{const report=REPORTS.find(report=>report.id===Number(element.dataset.id));
if(report&&report.st==='Open')fetch('/admin/api/reports/'+report.id+'/triage',{headers:{Accept:'application/json','X-Requested-With':'XMLHttpRequest'}}).then(r=>r.ok?r.json():null).catch(()=>null).then(t=>{const el=document.getElementById('reportTriage');if(!el||!t||!t.severity)return;el.innerHTML=`<span class="chip sm lil">AI suggestion</span> ${esc(t.severity)} priority · ${esc(t.summary)} <span class="xs mut">You decide.</span>`;el.hidden=false;});
modal(`<div class="row sp"><h3>Review ${report.t.toLowerCase()} report</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div>${report.photo?`<div class="admin-report-photo" style="height:280px;position:relative;overflow:hidden;border-radius:18px;margin-top:16px">${pim(report.photo,{w:600})}<p class="admin-report-photo-missing">Photo unavailable</p></div>`:''}<p class="mt16"><b>${esc(report.w)}</b><br>${esc(report.why)}<br>${report.date} · ${report.st}</p>${report.st==='Open'?'<p class="sm mt8" id="reportTriage" role="status" hidden></p>':''}${report.st==='Open'?`<div class="row g8 mt24">${adminButton('Dismiss report','amoderate',report.id,'data-status="Dismissed"')}${adminButton(report.t==='Photo'?'Remove photo':report.t==='Room'?'Suspend room':'Hide listing','amoderate',report.id,'data-status="Removed"')}</div>`:''}`);
// X07: a reported photo that is gone (removed or never uploaded) shows a label instead of a blank box.
document.querySelector('.admin-report-photo img')?.addEventListener('error', event => event.target.closest('.admin-report-photo').classList.add('missing'));
};

ACT.amoderate=element=>{
    const report=REPORTS.find(report=>report.id===Number(element.dataset.id));
    if(!report)return;
    const action=element.dataset.status==='Dismissed'?'dismiss':'remove';
    confirmAdmin('Resolve report',action==='dismiss'?'Dismiss this report and keep the content?':'Remove the reported content?',
        ()=>GatherAdminData.resolveReport(report.id,action));
};
