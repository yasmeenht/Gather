/* Users and rooms use live, server-paged data on their standalone admin pages. */
(() => {
    const pages = {};
    const supports = page => page === 'users' || page === 'rooms';
    const endpoint = page => '/admin/api/' + page;
    let request, debounce;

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
        const params = new URLSearchParams({q: filter.query, status: filter.status, page: filter.page, size: 8});
        if (filter.date) params.set('from', filter.date);
        if (!pages[page]) {
            if (page === 'users') USERS = [];
            else ROOMS = [];
        }
        try {
            const result = await read(endpoint(page) + '?' + params, controller.signal);
            if (controller.signal.aborted) return false;
            if (page === 'users') USERS = result.rows;
            else ROOMS = result.rows;
            pages[page] = result;
            filter.page = result.page;
            return true;
        } catch (error) {
            if (!controller.signal.aborted) toast(error.message);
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
        supports, load, refresh, moderate,
        page: name => pages[name],
        detail: (page, id) => read(endpoint(page) + '/' + encodeURIComponent(id))
    };
})();
