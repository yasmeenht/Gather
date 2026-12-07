/* One admin shell and one set of partner records for every management screen. */
(() => {
    'use strict';
    const typeNames = {restaurant:'Restaurants', activity:'Activities & places', guide:'Tour guides', events:'Event managers'};
    let partnerTab = new URLSearchParams(location.search).get('tab') || 'applications';
    let partnerQuery = '';
    let partnerStatus = '';
    let partnerType = '';
    let partnerPage = 1;
    const allowedTabs = ['applications','directory','listings','subscriptions'];
    if (!allowedTabs.includes(partnerTab)) partnerTab = 'applications';

    const applicationsUrl = '/admin/api/partner-applications';
    let applications = [];
    let subscriptionRows = [];

    async function refreshSubscriptions() {
        const response = await fetch('/admin/api/subscriptions', { headers: { Accept: 'application/json', 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw new Error('Could not load subscriptions.');
        subscriptionRows = await response.json();
        rerender();
    }

    document.addEventListener('DOMContentLoaded', () => refreshSubscriptions().catch(error => toast(error.message)));
    function partnerState() { return GatherProviders.readSnapshot(); }

    async function fetchApplicationData(url) {
        const response = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (!response.ok) throw Error('Could not load the partner application.');
        return response.json();
    }

    async function refreshApplications() {
        applications = (await fetchApplicationData(applicationsUrl)).map(row => ({ ...row, id: String(row.id) }));
        rerender();
    }
    if (document.body.dataset.adminPage === 'partners')
        document.addEventListener('DOMContentLoaded', () => refreshApplications().catch(error => toast(error.message)));

    function savePartners(snapshot) {
        snapshot.savedAt = new Date().toISOString();
        GatherPreviewState.setItem(GatherProviders.STORAGE_KEY, JSON.stringify(snapshot));
        window.dispatchEvent(new Event('gather:providers-changed'));
    }
    function statusChip(status) {
        const color = /approved|active|live|confirmed|resolved|published/i.test(status) ? 'mint' :
            /pending|open|review/i.test(status) ? 'but' : /suspended|hidden|rejected|removed/i.test(status) ? 'coral' : 'lil';
        return `<span class="chip sm ${color}">${esc(status)}</span>`;
    }
    function button(label, action, id, extra='') { return adminButton(label, action, id, extra); }
    function partnerListings(snapshot) {
        const result = [];
        for (const request of snapshot.requests) {
            const workspace = snapshot.workspaces[request.id];
            if (!workspace) continue;
            const collections = [];
            if (workspace.menu) collections.push(['menu', workspace.menu.items || []]);
            if (workspace.activities) collections.push(['activities', workspace.activities]);
            if (workspace.offers) collections.push(['offers', workspace.offers]);
            if (request.typeId === 'guide') collections.push(['places', workspace.service?.places || []]);
            if (request.typeId === 'events' && workspace.service) collections.push(['service', [{...workspace.service,id:'service',name:workspace.profile.name}]]);
            for (const [collection, items] of collections) for (const item of items) {
                const live = request.status === 'approved' && workspace.published && GatherProviders.hasSubscription(request.id, workspace) && item.mod?.status !== 'hidden' &&
                    item.active !== false && item.status !== 'paused' && !item.soldOut;
                result.push({id:item.id, owner:request.id, business:workspace.profile.name, type:request.typeId,
                    title:item.name || item.title || 'Listing', collection, item, live});
            }
        }
        return result;
    }
    function listingItem(snapshot, owner, id) {
        const listing = partnerListings(snapshot).find(item => item.owner === owner && item.id === id);
        if (!listing) return null;
        return listing.collection === 'service' ? snapshot.workspaces[owner].service : listing.item;
    }
    function counts() {
        const snapshot = partnerState();
        return {pending:snapshot.requests.filter(item=>item.status==='pending').length,
            subscriptions:subscriptionRows.filter(item=>item.status==='pending').length,
            reports:REPORTS.filter(item=>item.st==='Open').length + (snapshot.reports || []).filter(item=>item.status==='open').length};
    }

    /* ---------- Shared navigation and page frame ---------- */
    admShell = function(tab, title, subtitle, inner, action='') {
        const totals = counts();
        inner = inner.replace(/data-count="([0-9]+)"/g, 'data-admin-value="$1"').replace(/(data-admin-value="([0-9]+)"[^>]*>)0(<\/b>)/g, '$1$2$3');
        return `<div class="adm"><aside id="admin-sidebar" aria-label="Administration"><a class="brand admin-brand" href="#/admin"><span class="mark" aria-hidden="true"><i></i><i></i><i></i></span><span class="admin-brand-name">Gather</span><span class="admin-label">ADMIN</span></a>
            <p class="admin-nav-label">Workspace</p><nav aria-label="Admin navigation">${ADMIN_NAV.map(([key,label,symbol]) =>
                `<a href="#/admin${key?'/'+key:''}" class="${tab===key?'on':''}" ${tab===key?'aria-current="page"':''}>${icon(symbol)}<span>${label}</span>${key==='partners' && totals.pending+totals.subscriptions ? '<i class="admin-nav-count">'+(totals.pending+totals.subscriptions)+'</i>' : key==='reports' && totals.reports ? '<i class="admin-nav-count">'+totals.reports+'</i>' : ''}</a>`).join('')}</nav>
            <div class="admin-sidebar-bottom"><span class="admin-preview-label"><i></i> Preview workspace</span><a href="#/dashboard">${icon('back')}<span>Exit admin</span></a><a href="#/login" data-act="adminlogout">${icon('lock')}<span>Log out</span></a></div></aside>
            <main><header class="admin-page-header"><div><div class="admin-eyebrow">GATHER / ADMINISTRATION</div><h1>${esc(title)}</h1><p class="mut mt8">${esc(subtitle)}</p></div><div class="row g8"><button class="admin-menu-toggle" data-act="adminmenu" aria-label="Toggle admin navigation" aria-expanded="false" aria-controls="admin-sidebar">${icon('grid')}</button>${action}</div></header>${inner}</main></div>`;
    };
    ACT.adminmenu = () => {
        const shell = document.querySelector('.adm');
        shell.classList.toggle('sidebar-open');
        const toggle = shell.querySelector('.admin-menu-toggle');
        toggle.setAttribute('aria-expanded', String(shell.classList.contains('sidebar-open')));
    };
    const adminView = V.admin;
    V.admin = tab => tab === 'partners' && demoSession.role === 'admin' ? adminPartners() : adminView(tab);

    /* ---------- Applications, directory, listings and subscriptions ---------- */
    function adminPartners() {
        const snapshot = partnerState();
        const summary = readPartnerSummary();
        const tabs = [['applications','Applications'],['directory','Directory'],['listings','Listings'],['subscriptions','Subscriptions']];
        const options = values => '<option value="">All statuses</option>' + values.map(value=>`<option ${partnerStatus===value?'selected':''}>${esc(value)}</option>`).join('');
        let rows;
        if (partnerTab === 'listings') rows = partnerListings(snapshot).map(item=>({...item,status:item.item.mod?.status==='hidden'?'Hidden':item.live?'Live':'Not public'}));
        else if (partnerTab === 'subscriptions') rows = subscriptionRows;
        else rows = (partnerTab === 'applications' ? applications :
            snapshot.requests.filter(item => ['approved','suspended'].includes(item.status)))
            .map(item=>({...item,business:snapshot.workspaces[item.id]?.profile.name || item.business,type:item.typeId}));
        rows = rows.filter(item=>(!partnerQuery || (item.business+' '+(item.title||'')+' '+(item.email||'')).toLowerCase().includes(partnerQuery.toLowerCase())) &&
            (!partnerStatus || item.status===partnerStatus) && (!partnerType || item.type===partnerType));
        const total = rows.length;
        const pages = Math.max(1,Math.ceil(total/8));partnerPage=Math.max(1,Math.min(partnerPage,pages));
        const shown = rows.slice((partnerPage-1)*8,partnerPage*8);
        const statuses = partnerTab==='listings'?['Live','Hidden','Not public']:partnerTab==='subscriptions'?['pending','active','scheduled','expired','rejected']:['pending','approved','rejected','suspended'];
        const tools = `<div class="admin-toolbar"><input class="in" data-partner-query value="${esc(partnerQuery)}" aria-label="Search partners and listings" placeholder="Search partners or listings…"><select class="in" data-partner-filter="status" aria-label="Partner status">${options(statuses)}</select><select class="in" data-partner-filter="type" aria-label="Partner category"><option value="">All categories</option>${Object.entries(typeNames).map(([key,label])=>`<option value="${key}" ${partnerType===key?'selected':''}>${label}</option>`).join('')}</select></div>`;
        const table = `<div class="tbl"><table><thead><tr><th>${partnerTab==='listings'?'Listing':'Partner'}</th><th>Category</th><th>Status</th><th>Actions</th></tr></thead><tbody>${shown.map(item=>{
            let actions;
            if (partnerTab==='listings') actions=button(item.status==='Hidden'?'Restore':'Hide','adminlisting',item.id,`data-owner="${esc(item.owner)}" data-mode="${item.status==='Hidden'?'restore':'hide'}"`);
            else if (partnerTab==='subscriptions') actions=button('Review','adminsubscription',item.id,`data-owner="${esc(item.owner)}"`);
            else actions=button('Review','adminpartner',item.id);
            return `<tr><td><b>${esc(item.title || item.business)}</b><div class="xs mut">${esc(partnerTab==='listings' ? item.business : partnerTab==='subscriptions' ? subscriptionSummary(item) : item.email || item.city)}</div></td><td>${esc(typeNames[item.type] || 'Partner')}</td><td>${statusChip(item.status)}</td><td>${actions}</td></tr>`;
        }).join('') || '<tr><td colspan="4"><div class="admin-empty"><h3>No matching results</h3><p>Try a different status or search.</p><button class="btn s w" data-act="partnerclear">Clear filters</button></div></td></tr>'}</tbody></table></div>`;
        const waiting = subscriptionRows.filter(item=>item.status==='pending').length;
        const metrics = `<div class="grid g4 admin-metrics">${kpi('Applications waiting',applications.filter(row => row.status === 'pending').length,'to review')}${kpi('Approved partners',applications.filter(row => row.status === 'approved').length,'registered partners')}${kpi('Live on Gather',applications.filter(row => row.published).length,'published by providers')}${kpi('Subscriptions waiting',waiting,'to activate')}</div>`;
        return admShell('partners','Partners','Applications, public listings and subscriptions in one workspace.', metrics +
            `<a class="admin-partner-return" href="../../partners/partners.html">← Partner application and setup</a><div class="admin-tabs" aria-label="Partner sections">${tabs.map(([key,label])=>`<button data-act="partnertab" data-tab="${key}" aria-pressed="${partnerTab===key}">${label}</button>`).join('')}</div>` + tools + table +
            `<div class="row sp mt16"><span class="sm mut">${total} results · page ${partnerPage} of ${pages}</span><div class="row g8"><button class="btn s w" data-act="partnerpage" data-dir="-1" ${partnerPage===1?'disabled':''}>Previous</button><button class="btn s w" data-act="partnerpage" data-dir="1" ${partnerPage===pages?'disabled':''}>Next</button></div></div>`);
    }
    ACT.partnertab = element => {partnerTab=element.dataset.tab;partnerStatus='';partnerPage=1;history.replaceState(null,'','?tab='+partnerTab);rerender();};
    ACT.partnerpage = element => {partnerPage+=Number(element.dataset.dir);rerender();};
    ACT.partnerclear = () => {partnerQuery='';partnerStatus='';partnerType='';partnerPage=1;rerender();};
    document.addEventListener('input', event => {
        if (!event.target.matches('[data-partner-query]')) return;
        partnerQuery=event.target.value;partnerPage=1;const position=event.target.selectionStart;
        rerender();const replacement=document.querySelector('[data-partner-query]');replacement.focus();replacement.setSelectionRange(position,position);
    });
    document.addEventListener('change', event => {
        if (!event.target.matches('[data-partner-filter]')) return;
        if(event.target.dataset.partnerFilter==='status')partnerStatus=event.target.value;else partnerType=event.target.value;
        partnerPage=1;rerender();
    });
    async function partnerDetails(id) {
        const snapshot=partnerState();
        const real = /^\d+$/.test(id);
        let request;
        try {
            request = real ? await fetchApplicationData(applicationsUrl + '/' + id) :
                snapshot.requests.find(item => item.id === id);
        } catch (error) { toast(error.message); return; }
        if(!request)return toast('This partner no longer exists.');
        const workspace=snapshot.workspaces[id];
        const detailRows = Object.entries(request.details || {}).map(([key,value])=>`<div><dt>${esc(key)}</dt><dd>${esc([].concat(value).join(', '))}</dd></div>`).join('');
        const mapLink = window.GatherPartnerLocation?.url(request.mapLocation);
        const address = [request.streetAddress, request.area, request.city].filter(Boolean).join(', ');
        const proofRows = Object.entries(request.proof || {}).map(([key,value])=>`<div><dt>${esc(key)}</dt><dd>${window.GatherPartnerDocuments?.review(value) ?? esc(value)}</dd></div>`).join('');
        const action = (label,status,reason=false)=>button(label,'partnerdecision',id,`data-status="${status}" ${reason?'data-reason="true"':''}`);
        const actions = request.status==='pending'?action('Approve','approved')+action('Reject','rejected',true): real ? '' :
            request.status==='approved'?action('Suspend','suspended',true):request.status==='suspended'?action('Reinstate','approved'):action('Reopen application','pending');
        modal(`<div class="admin-partner-review"><div class="row sp g16"><div><span class="admin-eyebrow">${esc(typeNames[request.typeId])}</span><h2>${esc(workspace?.profile.name || request.business)}</h2></div><button class="chip" data-act="close" aria-label="Close partner review">${icon('x')}</button></div><div class="row g8 mt16">${statusChip(request.status)}${workspace?.published?statusChip('Published'):''}</div>
            <dl class="admin-detail-list"><div><dt>Owner</dt><dd>${esc(request.owner)}</dd></div><div><dt>Email</dt><dd>${esc(request.email)}</dd></div><div><dt>Phone</dt><dd>${esc(request.phone)}</dd></div><div><dt>Location</dt><dd>${esc(address)}${mapLink ? ' · <a href="' + esc(mapLink) + '" target="_blank" rel="noopener">Open Google Maps</a>' : ''}</dd></div>${detailRows}</dl>
            ${proofRows?'<details class="admin-proof"><summary>Verification details</summary><dl class="admin-detail-list">'+proofRows+'</dl></details>':''}
            ${request.reason?'<p class="admin-reason">'+esc(request.reason)+'</p>':''}<div class="row g8 w mt24">${actions}${workspace?button('Send notice','partnernotice',id):''}</div></div>`);
    }
    ACT.adminpartner = element => partnerDetails(element.dataset.id);
    function reasonForm(title, message, onSave) {
        modal(`<div class="row sp"><h3>${esc(title)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><p class="sm mut mt16">${esc(message)}</p><form data-form="adminreason" class="mt24"><label class="field"><span>Reason / message</span><textarea class="in" name="reason" rows="3" minlength="3" maxlength="300" required></textarea></label><div class="row g8 mt24"><button class="btn blk" type="submit">Save decision</button><button class="btn w" type="button" data-act="close">Cancel</button></div></form>`);
        S.adminReasonAction=onSave;
    }
    FORM.adminreason = form => {const reason=new FormData(form).get('reason').trim();if(!reason)return;const action=S.adminReasonAction;S.adminReasonAction=null;closeModal();action?.(reason);};
    ACT.partnerdecision = element => {
        const id=element.dataset.id,status=element.dataset.status;
        if (/^\d+$/.test(id)) {
            const decide = async reason => {
                try {
                    await window.gatherPost(applicationsUrl + '/' + id + '/' + (status === 'approved' ? 'approve' : 'reject'), { reason });
                    closeModal();
                    await refreshApplications();
                    toast(status === 'approved' ? 'Partner approved' : 'Application rejected');
                } catch (error) { toast(error.message); }
            };
            if (status === 'rejected')
                return reasonForm('Reject application','The partner will see this reason. Use 3 to 300 characters.',decide);
            return confirmAdmin('Approve partner','Approve this application and open the owner workspace?',() => decide(''));
        }
        const apply = reason => {
            const snapshot=partnerState(),request=snapshot.requests.find(item=>item.id===id);
            if(!request)return;
            request.status=status;request.reason=reason || '';request.fresh=false;
            const workspace=snapshot.workspaces[id];
            if(status==='suspended' && workspace){workspace.published=false;(workspace.notices ||= []).push({id:'notice-'+Date.now(),text:'Listing suspended: '+reason,read:false});}
            savePartners(snapshot);closeModal();rerender();toast('Partner '+status);
        };
        if(element.dataset.reason)return reasonForm(status==='rejected'?'Reject application':'Suspend partner','The partner will see this reason.',apply);
        confirmAdmin('Update partner',status==='approved'?'Approve this partner? Publishing remains the provider’s choice.':'Reopen this application for review?',()=>apply(''));
    };
    ACT.partnernotice = element => reasonForm('Send partner notice','This notice appears inside the partner’s workspace.',text=>{
        const snapshot=partnerState();const workspace=snapshot.workspaces[element.dataset.id];if(!workspace)return;
        (workspace.notices ||= []).push({id:'notice-'+Date.now(),text,read:false});savePartners(snapshot);rerender();toast('Notice added to partner workspace');
    });
    ACT.adminlisting = element => {
        const apply = reason => {const snapshot=partnerState();const item=listingItem(snapshot,element.dataset.owner,element.dataset.id);if(!item)return toast('Listing no longer exists.');
            item.mod={status:element.dataset.mode==='hide'?'hidden':'visible',reason:reason || '',review:false};savePartners(snapshot);closeModal();rerender();toast('Listing visibility updated');};
        if(element.dataset.mode==='hide')return reasonForm('Hide listing','Explain why this listing should not appear publicly.',apply);
        confirmAdmin('Restore listing','Restore this listing? A suspended or unpublished partner stays unavailable.',()=>apply(''));
    };
    function subscriptionSummary(item) {
        const plan = GatherProviders.subscriptions.plans()[item.plan]?.name || item.plan;
        return plan + ' · ' + (item.price ? item.price + ' JD' : 'free') + (item.endsOn ? ' · until ' + item.endsOn : '');
    }
    ACT.adminsubscription = element => {
        const item=subscriptionRows.find(row=>row.id===Number(element.dataset.id) && row.owner===Number(element.dataset.owner));if(!item)return;
        const extra=`data-owner="${esc(item.owner)}"`;
        const plan=GatherProviders.subscriptions.plans()[item.plan]?.name || item.plan;
        modal(`<div class="row sp"><h3>${esc(item.business)}</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><div class="row g8 mt16">${statusChip(item.status)}</div>
            <dl class="admin-detail-list"><div><dt>Plan</dt><dd>${esc(plan)}</dd></div><div><dt>Price</dt><dd>${item.price ? item.price+' JD' : 'Free'}</dd></div><div><dt>Payment reference</dt><dd>${esc(item.reference || 'Not needed')}</dd></div><div><dt>Requested</dt><dd>${esc(item.requestedOn)}</dd></div>${item.startsOn ? '<div><dt>Period</dt><dd>'+esc(item.startsOn)+' to '+esc(item.endsOn)+'</dd></div>' : ''}</dl>
            ${item.reason?'<p class="admin-reason">'+esc(item.reason)+'</p>':''}<div class="row g8 w mt24">${item.status==='pending'?button('Activate','subscriptiondecision',item.id,extra+' data-accept="true"')+button('Reject','subscriptiondecision',item.id,extra):''}</div>`);
    };
    ACT.subscriptiondecision = element => {
        const accepted=Boolean(element.dataset.accept),{id}=element.dataset;
        const apply = async reason => {
            const action = accepted ? 'activate' : 'reject';
            try {
                await gatherPost('/admin/api/subscriptions/' + id + '/' + action, accepted ? {} : { reason });
            } catch (error) {
                toast(error.status === 501 ? 'Subscription activation is not implemented yet.' : error.message);
                if (error.status === 409) {
                    closeModal();
                    await refreshSubscriptions().catch(refreshError => toast(refreshError.message));
                }
                return;
            }
            closeModal();
            toast(accepted ? 'Subscription activated' : 'Request rejected');
            await refreshSubscriptions().catch(error => toast(error.message));
        };
        if(!accepted)return reasonForm('Reject subscription','The partner will see this reason.',apply);
        confirmAdmin('Activate subscription','Activate only after you have checked the payment reference. The free month needs no payment.',()=>apply(''));
    };

    /* ---------- Shared reports queue ---------- */
    function allReports() {
        const partners=partnerState();
        return [...REPORTS.map(report=>({...report,origin:'Gather'})),...(partners.reports || []).map(report=>
            ({id:'partner:'+report.id,partnerId:report.id,origin:'Partner',w:report.title,
                why:report.reason+(report.note?' · '+report.note:''),by:report.reporter,date:report.created || '',
                st:report.status==='open'?'Open':report.status==='dismissed'?'Dismissed':'Removed',wsId:report.wsId,itemId:report.itemId}))];
    }
    adminReports = () => {
        const all=allReports(),filter=adminFilters.reports;
        const rows=all.filter(report=>!filter.status || report.st===filter.status);
        return admShell('reports','Reports',all.filter(report=>report.st==='Open').length+' open reports across Gather and partner listings.',
            `<div class="admin-toolbar">${filterSelect('reports','status','All statuses',['Open','Dismissed','Removed'])}</div><div class="admin-report-list">${pageRows(rows,'reports').map(report=>
                `<article class="card admin-report-row"><div class="admin-report-symbol">${icon(report.origin==='Partner'?'pin':'flag')}</div><div class="admin-report-copy"><div class="row g8 w">${statusChip(report.st)}<span class="admin-source">${report.origin}</span></div><h3>${esc(report.w)}</h3><p class="sm mut">${esc(report.why)}</p><p class="xs mut mt8">${esc(report.date)}</p></div>${button('Review',report.origin==='Partner'?'adminpartnerreport':'areport',report.origin==='Partner'?report.partnerId:report.id)}</article>`).join('') ||
                '<div class="card admin-empty"><h3>All clear</h3><p>No reports match this status.</p></div>'}</div>${pagination(rows,'reports')}`);
    };
    ACT.adminpartnerreport = element => {
        const snapshot=partnerState(),report=snapshot.reports.find(item=>item.id===element.dataset.id);if(!report)return;
        modal(`<div class="row sp"><h3>Review partner report</h3><button class="chip" data-act="close" aria-label="Close">${icon('x')}</button></div><h2 class="mt24">${esc(report.title)}</h2><p class="mut mt16">${esc(report.reason)}</p><p class="sm mt16">${esc(report.note || '')}</p>${report.status==='open'?'<div class="row g8 mt24">'+button('Dismiss','partnerreportdecision',report.id,'data-status="dismissed"')+button('Hide listing & resolve','partnerreportdecision',report.id,'data-status="resolved"')+'</div>':statusChip(report.status)}`);
    };
    ACT.partnerreportdecision = element => confirmAdmin('Resolve partner report',element.dataset.status==='dismissed'?'Dismiss and keep this listing?':'Hide the reported listing and resolve this report?',()=>{
        const snapshot=partnerState(),report=snapshot.reports.find(item=>item.id===element.dataset.id);if(!report)return;
        if(element.dataset.status==='resolved'){
            const item=listingItem(snapshot,report.wsId,report.itemId);if(!item)return toast('Listing no longer exists. Dismiss this report instead.');
            item.mod={status:'hidden',reason:report.reason,review:false};
        }
        report.status=element.dataset.status;savePartners(snapshot);rerender();toast('Report updated');
    });

    /* ---------- Counts come from the records displayed in this workspace ---------- */
    adminDash = () => {
        const pending=counts(),snapshot=partnerState(),live=readPartnerSummary()?.live || 0;
        return admShell('','Dashboard','The current preview, with the actions that need your attention.',
            `<div class="grid g4 admin-metrics">${kpi('Registered users',USERS.length,'preview accounts')}${kpi('Planning rooms',ROOMS.filter(item=>item.adminStatus==='Active' && item.stage!=='done').length,'active rooms')}${kpi('Live partners',live,'public listings')}${kpi('Open reports',pending.reports,'awaiting review')}</div>
            <div class="admin-overview-grid mt24"><section class="card"><div class="row sp"><h2>Needs attention</h2><span class="chip but">Review queue</span></div><a class="admin-queue-link" href="#/admin/partners"><span>${icon('users')}Partner applications</span><b>${pending.pending}</b>${icon('arrow')}</a><a class="admin-queue-link" href="#/admin/reports"><span>${icon('flag')}Open reports</span><b>${pending.reports}</b>${icon('arrow')}</a><a class="admin-queue-link" href="../partners/partners.html?tab=subscriptions"><span>${icon('wallet')}Subscriptions to activate</span><b>${pending.subscriptions}</b>${icon('arrow')}</a></section>
            <section class="card admin-overview-note"><span class="admin-eyebrow">ONE CONNECTED WORKSPACE</span><h2>A clearer view of Gather.</h2><p>Partner approvals, public listings and reports share the same records. Changes stay with this preview as you move between admin pages.</p><a class="btn s" href="#/admin/stats">View statistics ${icon('arrow')}</a></section></div>
            <section class="card mt24"><div class="row sp"><h2>Recent rooms</h2><a class="link sm" href="#/admin/rooms">Manage rooms →</a></div><div class="admin-recent-list">${ROOMS.slice(0,5).map(item=>'<div><span>'+esc(item.name)+'</span>'+statusChip(item.adminStatus || 'Active')+'</div>').join('')}</div></section>`);
    };
    adminStats = () => {
        const snapshot=partnerState(),groups=[['restaurant','Food & drink'],['activity','Activities'],['tourism','Trips'],['other','Events']];
        const total=ROOMS.length || 1;
        return admShell('stats','Statistics','Counts from the current preview records.',
            `<div class="grid g4 admin-metrics">${kpi('Users',USERS.length,'registered accounts')}${kpi('Rooms',ROOMS.length,'total rooms')}${kpi('Plans locked',ROOMS.filter(item=>['final','done'].includes(item.stage)).length,'final or completed')}${kpi('Published partners',readPartnerSummary()?.live || 0,'live on Gather')}</div>
            <div class="admin-overview-grid mt24"><section class="card"><h2>What people plan</h2><div class="admin-data-bars">${groups.map(([type,label])=>{const count=ROOMS.filter(item=>item.type===type).length;return '<div><div class="row sp"><span>'+label+'</span><b>'+count+'</b></div><div class="vb mt8"><i style="width:'+Math.round(count/total*100)+'%;background:var(--cob)"></i></div></div>'}).join('')}</div></section><section class="card"><h2>Account status</h2><div class="admin-recent-list">${['Active','Inactive','Suspended','Unverified'].map(status=>'<div>'+statusChip(status)+'<b>'+USERS.filter(user=>user.s===status).length+'</b></div>').join('')}</div></section></div>${partnerStatisticsCard()}`);
    };
    // Record titles and visible navigation stay correct after every local action.
    const hydratePage = hydrate;
    hydrate = function(...args) {
        hydratePage(...args);
        document.title = (document.querySelector('.admin-page-header h1')?.textContent || 'Admin') + ' | Gather Admin';
        document.querySelectorAll('.scrim .modal').forEach(dialog=>{dialog.setAttribute('aria-modal','true');dialog.setAttribute('aria-label','Admin review');});
    };
    window.GatherAdminWorkspace = {partnerListings, allReports};
})();

/* Shared dialogs return keyboard users to the control they opened. */
(() => {
    const openDialog = modal;
    const closeDialog = closeModal;
    let dialogReturnFocus = null;
    modal = function(html) {
        const focusTarget = document.activeElement;
        const scrim = openDialog(html);
        dialogReturnFocus = focusTarget;
        const dialog = scrim.querySelector('.modal');
        dialog.setAttribute('aria-modal','true');
        dialog.setAttribute('aria-label',dialog.querySelector('h2,h3')?.textContent || 'Admin review');
        requestAnimationFrame(()=>{if(scrim.isConnected)dialog.querySelector('button,input,select,textarea,a[href]')?.focus();});
        return scrim;
    };
    closeModal = function() {
        closeDialog();
        if(dialogReturnFocus?.isConnected)dialogReturnFocus.focus({preventScroll:true});
        dialogReturnFocus=null;
    };
    document.addEventListener('keydown',event=>{
        if(event.key!=='Tab')return;
        const dialog=document.querySelector('.scrim .modal');if(!dialog)return;
        const items=[...dialog.querySelectorAll('button,input,textarea,select,a[href]')].filter(item=>!item.disabled&&item.getClientRects().length);
        if(!items.length)return;
        const first=items[0],last=items.at(-1);
        if(event.shiftKey&&(document.activeElement===first||!dialog.contains(document.activeElement))){event.preventDefault();last.focus();}
        else if(!event.shiftKey&&(document.activeElement===last||!dialog.contains(document.activeElement))){event.preventDefault();first.focus();}
    });
    const clearFilters = ACT.aclear;
    ACT.aclear = () => {clearFilters();saveAdminState();};
})();
