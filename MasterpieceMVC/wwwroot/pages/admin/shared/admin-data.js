/* Load the server records before the standalone admin view renders. */
(() => {
    const pages = {};
    const supports = page => Object.hasOwn(adminFilters, page);
    const endpoint = page => '/admin/api/' + page;
    let request, debounce, dashboard, cities = [];
    // True when a page's own records did not arrive: the page then says so instead of showing an empty list.
    const failed = new Set();
    const rows = {users: data => { USERS = data; }, rooms: data => { ROOMS = data; },
        places: data => { APLACES = data; }, reports: data => { REPORTS = data; }};

    async function start(page) {
        const loadDashboard = read(endpoint('dashboard')).then(data => { dashboard = data; });
        const initial = [loadDashboard];
        if (supports(page)) initial.push(load(page));
        if (page === 'settings') initial.push(read(endpoint(page)).then(data => Object.assign(siteSettings, data)));
        if (page === 'places') initial.push(read(endpoint(page) + '/cities').then(data => { cities = data; }));
        const results = await Promise.allSettled(initial);
        if (page === 'settings' && results.at(-1).status === 'rejected') failed.add(page);
        for (const result of results) {
            if (result.status === 'rejected') toast(result.reason.message);
        }
    }


    async function read(url, signal) {
        const response = await fetch(url, {
            headers: {'Accept': 'application/json', 'X-Requested-With': 'XMLHttpRequest'},
            signal
        });
        if (response.status === 401) {
            location.assign('/pages/login/login.html?returnUrl=' + encodeURIComponent(location.pathname + location.search));
            throw new Error('Please sign in again.');
        }
        if (!response.ok) {
            const problem = await response.json().catch(() => null);
            throw new Error(problem?.detail || Object.values(problem?.errors || {}).flat()[0] ||
                'Could not load the admin data. Try again.');
        }
        return response.json();
    }

    async function load(page) {
        if (!supports(page)) return false;
        request?.abort();
        const controller = new AbortController();
        request = controller;
        const filter = adminFilters[page];
        const params = new URLSearchParams({q: filter.query || '', status: filter.status, page: filter.page, size: 8});
        if (filter.date) params.set('from', filter.date);
        if (!pages[page]) rows[page]([]);
        try {
            const result = await read(endpoint(page) + '?' + params, controller.signal);
            if (controller.signal.aborted) return false;
            rows[page](result.rows);
            pages[page] = result;
            filter.page = result.page;
            failed.delete(page);
            return true;
        } catch (error) {
            if (controller.signal.aborted) return false;
            if (!pages[page]) failed.add(page);
            toast(error.message);
            return false;
        }
    }

    function refresh(page, input) {
        clearTimeout(debounce);
        request?.abort();
        const update = async () => {
            if (!await load(page)) return;
            const focused = document.activeElement;
            const field = focused?.dataset.adminFilter;
            const position = field ? focused.selectionStart : null;
            rerender();
            if (!field || focused.dataset.key !== page) return;
            const replacement = document.querySelector('[data-key="' + page + '"][data-admin-filter="' + field + '"]');
            replacement?.focus({preventScroll:true});
            if (position != null) replacement?.setSelectionRange(position, position);
        };
        if (input?.dataset.adminFilter === 'query') {
            debounce = setTimeout(update, 250);
            return;
        }
        return update();
    }

    async function moderate(page, id, action, status, reason, success) {
        try {
            await gatherPost(endpoint(page) + '/' + id + '/' + action, {status: status.toLowerCase(), reason});
            toast(success);
            await refresh(page);
        } catch (error) {
            toast(error.message);
        }
    }

    window.GatherAdminData = {
        start, supports, load, refresh, moderate,
        failed: page => failed.has(page),
        markFailed: page => failed.add(page),
        dashboard: () => dashboard,
        cities: () => cities,
        async resolveReport(id, action) {
            try {
                await gatherPost(endpoint('reports') + '/' + id + '/resolve', {action});
                dashboard = await read(endpoint('dashboard'));
                await refresh('reports');
                toast('Report resolved');
            } catch (error) {
                toast(error.message);
            }
        },
        page: name => pages[name],
        detail: (page, id) => read(endpoint(page) + '/' + encodeURIComponent(id))
    };
})();
