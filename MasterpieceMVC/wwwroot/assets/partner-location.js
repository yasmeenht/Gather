/* Applications store a Google Maps link. A coordinate pair becomes a Maps pin. */
(() => {
    'use strict';

    function search(query) {
        return 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(query);
    }

    function coordinates(value) {
        let input = String(value || '').trim();
        if (input.startsWith('https:')) {
            try {
                const link = new URL(input);
                const pin = /!3d(-?\d+(?:\.\d+)?)!4d(-?\d+(?:\.\d+)?)/.exec(link.pathname);
                input = pin ? pin[1] + ',' + pin[2] :
                    link.searchParams.get('query') || link.searchParams.get('q') || '';
            } catch { return null; }
        }
        const pair = /^(-?\d+(?:\.\d+)?),\s*(-?\d+(?:\.\d+)?)$/.exec(input);
        if (pair && Math.abs(Number(pair[1])) <= 90 && Math.abs(Number(pair[2])) <= 180) {
            return {latitude: Number(pair[1]), longitude: Number(pair[2])};
        }
        return null;
    }

    function url(value) {
        const input = String(value || '').trim();
        const point = coordinates(input);
        if (!input.startsWith('https:') && point) return search(point.latitude + ',' + point.longitude);
        try {
            const link = new URL(input);
            if (link.protocol !== 'https:' || link.username || link.password || link.port) return '';
            const googleMaps = ['google.com', 'www.google.com', 'maps.google.com'].includes(link.hostname) &&
                (link.hostname === 'maps.google.com' || /^\/maps(?:\/|$)/.test(link.pathname));
            const shortLink = link.hostname === 'maps.app.goo.gl' ||
                (link.hostname === 'goo.gl' && link.pathname.startsWith('/maps/'));
            return googleMaps || shortLink ? link.href : '';
        } catch {
            return '';
        }
    }

    function field(draft, errors = [], profile = false) {
        const {esc} = HubVisuals;
        const address = [draft.streetAddress, draft.area, draft.city, 'Jordan'].filter(Boolean).join(', ');
        const invalid = errors.includes('mapLocation');
        return `<fieldset class="partner-map" ${profile ? 'data-profile-map' : ''}><legend>Google Maps location</legend>
            <label class="field"><span>Google Maps link or pin coordinates</span>
                <input class="in" ${profile ? 'data-map-edit' : 'data-field="mapLocation" required'} value="${esc(draft.mapLocation)}" placeholder="Paste a Maps share link or enter latitude, longitude" aria-invalid="${invalid}" aria-describedby="partner-map-help"></label>
            <div class="partner-map-actions"><a class="btn ghost small" data-partner-map href="${esc(url(draft.mapLocation) || search(address))}" target="_blank" rel="noopener">Open Google Maps ↗</a>
                <button class="btn ghost small" type="button" data-partner-locate>Use current location</button></div>
            <p id="partner-map-help" role="status">${profile ? 'Use a pin for the exact entrance or meeting location.' : invalid ? 'Enter a valid Google Maps link or coordinates to continue.' : 'Required. Open Maps to find your place, then paste its share link here.'}</p></fieldset>`;
    }

    document.addEventListener('input', event => {
        const input = event.target;
        if (!input.matches('[data-map-edit]') && !['mapLocation', 'streetAddress', 'area', 'city'].includes(input.dataset.field || input.dataset.pf)) return;
        const form = input.closest('.h-form,.h-panel');
        const map = form?.querySelector('[data-partner-map]');
        if (!map) return;
        const address = ['streetAddress', 'area', 'city'].map(key => form.querySelector(`[data-field="${key}"],[data-pf="${key}"]`)?.value.trim());
        const location = form.querySelector('[data-field="mapLocation"],[data-map-edit]').value;
        map.href = url(location) || search([...address, 'Jordan'].filter(Boolean).join(', '));
    });

    document.addEventListener('change', event => {
        const input = event.target;
        const profile = window.HubStore?.state.workspace?.profile;
        if (!profile) return;
        if (input.matches('[data-map-edit]')) {
            const link = url(input.value);
            input.setAttribute('aria-invalid', String(!link));
            input.closest('[data-profile-map]').querySelector('[role="status"]').textContent =
                link ? 'Map location saved.' : 'Enter a valid Maps link or coordinates. The last saved location is kept.';
            if (!link) return;
            profile.mapLocation = link;
            profile.mapCoordinates = coordinates(link);
            input.value = link;
        } else if (!input.matches('.h-ws [data-pf]')) return;
        window.PartnersStore?.save();
    });

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-partner-locate]');
        if (!button) return;
        const panel = button.closest('.partner-map');
        const status = panel.querySelector('[role="status"]');
        if (!navigator.geolocation) {
            status.textContent = 'Paste a Google Maps link to add your location.';
            return;
        }
        button.disabled = true;
        status.textContent = 'Finding your location…';
        navigator.geolocation.getCurrentPosition(({coords}) => {
            if (!panel.isConnected) return;
            const input = panel.querySelector('input');
            input.value = coords.latitude.toFixed(6) + ', ' + coords.longitude.toFixed(6);
            input.dispatchEvent(new Event('input', {bubbles: true}));
            if (input.matches('[data-map-edit]')) input.dispatchEvent(new Event('change', {bubbles: true}));
            status.textContent = 'Location added. Open Google Maps to check the pin.';
            button.disabled = false;
        }, () => {
            status.textContent = 'Couldn’t get your location. You can paste a Maps link instead.';
            button.disabled = false;
        }, {timeout: 10000, enableHighAccuracy: true});
    });

    window.GatherPartnerLocation = {field, url, coordinates};
})();
