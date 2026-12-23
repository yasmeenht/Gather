/* Talking to the server from page scripts.
   - gatherPost(url, data): one small POST with the antiforgery token from <meta name="gather-antiforgery"> (see _Layout).
   - gatherPut(url, data): the same, as a PUT.
   - gatherCurrentUser: the signed-in user's name and initials from <meta name="gather-user">, or null when signed out. */
(() => {
    const meta = name => document.querySelector(`meta[name="${name}"]`);

    /** Thrown by gatherPost for every answer that is not 2xx. */
    class GatherApiError extends Error {
        constructor(status, message, errors = {}) {
            super(message);
            this.name = 'GatherApiError';
            this.status = status;
            /** Field name → list of messages, from a 400 validation answer. */
            this.errors = errors;
        }
    }

    async function readBody(response) {
        if (response.status === 204) return null;
        const type = response.headers.get('Content-Type') || '';
        if (type.includes('json')) return response.json().catch(() => null);
        const text = await response.text().catch(() => '');
        return text || null;
    }

    function loginUrl() {
        const here = location.pathname + location.search + location.hash;
        return '/pages/login/login.html?returnUrl=' + encodeURIComponent(here);
    }

    /**
     * POST data to url and return the parsed answer (JSON, text or null).
     * data may be FormData or URLSearchParams (sent as a form) or a plain object (sent as JSON).
     * 400 → GatherApiError with .errors; 401 → goes to the login page and returns to this page after;
     * 403 and 409 (someone else changed it) → GatherApiError with the server's detail. Other failures also throw GatherApiError.
     */
    function gatherPost(url, data = {}) {
        return gatherSend('POST', url, data);
    }

    /** PUT data to url: the same token, body and errors as gatherPost. */
    function gatherPut(url, data = {}) {
        return gatherSend('PUT', url, data);
    }

    function gatherUpload(url, formData) {
        return gatherSend('POST', url, formData);
    }

    function gatherDelete(url) {
        return gatherSend('DELETE', url);
    }

    async function gatherSend(method, url, data) {
        const token = meta('gather-antiforgery');
        const headers = { 'Accept': 'application/json', 'X-Requested-With': 'XMLHttpRequest' };
        if (token?.content) headers[token.dataset.header || 'RequestVerificationToken'] = token.content;

        let body;
        if (method === 'DELETE') {
            body = undefined;
        } else if (data instanceof FormData || data instanceof URLSearchParams) {
            body = data;
        } else {
            headers['Content-Type'] = 'application/json';
            body = JSON.stringify(data ?? {});
        }

        let response;
        try {
            response = await fetch(url, { method, headers, body, credentials: 'same-origin' });
        } catch {
            throw new GatherApiError(0, 'You seem to be offline. Check your connection and try again.');
        }

        const answer = await readBody(response);
        if (response.ok) return answer;

        if (response.status === 401) {
            location.assign(loginUrl());
            throw new GatherApiError(401, 'Please sign in again.');
        }
        if (response.status === 403) {
            throw new GatherApiError(403, answer?.detail || answer?.title || 'You don’t have permission to do that.');
        }
        if (response.status === 400) {
            const errors = answer && typeof answer === 'object' && answer.errors ? answer.errors : {};
            const first = Object.values(errors).flat()[0];
            const message = first || answer?.detail || (typeof answer === 'string' ? '' : answer?.title) ||
                'That didn’t go through. Refresh the page and try again.';
            throw new GatherApiError(400, message, errors);
        }
        if (response.status === 409) {
            throw new GatherApiError(409, answer?.detail || 'Someone else changed this. Reload and try again.');
        }
        if (response.status === 404) {
            throw new GatherApiError(404, 'We couldn’t find that. It may have been removed.');
        }
        if (response.status === 429) {
            // A usage limit: the server says which one; this text is only for an answer without a message.
            throw new GatherApiError(429, answer?.detail || 'You’ve done that a lot in a short time. Please wait a while, then try again.');
        }
        throw new GatherApiError(response.status, 'Something went wrong on our side. Please try again.');
    }

    const userMeta = meta('gather-user');
    const currentUser = userMeta ? Object.freeze({
        name: userMeta.content,
        firstName: userMeta.dataset.firstName || '',
        initials: userMeta.dataset.initials || '',
        avatar: userMeta.dataset.avatar || null
    }) : null;

    window.GatherApiError = GatherApiError;
    window.gatherPost = gatherPost;
    window.gatherPut = gatherPut;
    window.gatherUpload = gatherUpload;
    window.gatherDelete = gatherDelete;
    window.gatherCurrentUser = currentUser;

    let avatarFailed = false;
    function showNavbarAvatar() {
        if (avatarFailed || !currentUser?.avatar) return;
        document.querySelectorAll('.nav .bar a[href*="/profile/profile.html"] .av').forEach(element => {
            if (element.querySelector('img')) return;
            const image = document.createElement('img');
            image.src = currentUser.avatar;
            image.alt = '';
            // Back to the initials, and stay there: the observer below must not add the picture again.
            image.onerror = () => { avatarFailed = true; element.textContent = currentUser.initials; };
            Object.assign(image.style, {width:'100%', height:'100%', objectFit:'cover', borderRadius:'inherit'});
            element.replaceChildren(image);
        });
    }

    if (currentUser?.avatar && location.pathname !== '/pages/profile/profile.html') {
        document.addEventListener('DOMContentLoaded', () => {
            showNavbarAvatar();
            new MutationObserver(showNavbarAvatar).observe(document.body, {childList:true, subtree:true});
        });
    }
})();
