/* Helps with the Google Maps field (Views/Partners/_MapField.cshtml): the "Open Google Maps" link follows the address,
   and "Use current location" fills in the coordinates. The server checks the link again (Helpers/MapLocation.cs). */
(() => {
    'use strict';
    const search = query => 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(query);

    function coordinates(value) {
        const pair = /^(-?\d+(?:\.\d+)?),\s*(-?\d+(?:\.\d+)?)$/.exec(value);
        return pair && Math.abs(pair[1]) <= 90 && Math.abs(pair[2]) <= 180 ? Number(pair[1]) + ',' + Number(pair[2]) : null;
    }

    // The Maps link for the typed text, or '' when it is not one.
    function url(value) {
        const input = String(value || '').trim(), point = coordinates(input);
        if (point) return search(point);
        try {
            const link = new URL(input);
            if (link.protocol !== 'https:' || link.username || link.password || link.port) return '';
            const maps = link.hostname === 'maps.google.com' ||
                (['google.com', 'www.google.com'].includes(link.hostname) && /^\/maps(?:\/|$)/.test(link.pathname));
            const short = link.hostname === 'maps.app.goo.gl' || (link.hostname === 'goo.gl' && link.pathname.startsWith('/maps/'));
            return maps || short ? link.href : '';
        } catch { return ''; }
    }

    // [data-map-part] marks the street and the area; the city has [data-map-city] or is the select of the application.
    document.addEventListener('input', event => {
        if (!event.target.matches('[data-map-input],[data-map-part],[data-map-city],[name="Form.CityId"]')) return;
        const map = document.querySelector('[data-partner-map]');
        if (!map) return;
        const city = document.querySelector('[name="Form.CityId"]')?.selectedOptions[0];
        const address = [...document.querySelectorAll('[data-map-part]')].reverse().map(field => field.value.trim());
        address.push(city?.value ? city.text : document.querySelector('[data-map-city]')?.value.trim());
        map.href = url(document.querySelector('[data-map-input]').value) || search([...address, 'Jordan'].filter(Boolean).join(', '));
    });

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-partner-locate]');
        if (!button) return;
        const panel = button.closest('.partner-map'), status = panel.querySelector('[role="status"]');
        if (!navigator.geolocation) { status.textContent = 'Paste a Google Maps link to add your location.'; return; }
        button.disabled = true;
        status.textContent = 'Finding your location…';
        navigator.geolocation.getCurrentPosition(({ coords }) => {
            if (!panel.isConnected) return;
            const input = panel.querySelector('input');
            input.value = coords.latitude.toFixed(6) + ', ' + coords.longitude.toFixed(6);
            input.dispatchEvent(new Event('input', { bubbles: true }));
            input.dispatchEvent(new Event('change', { bubbles: true }));
            status.textContent = 'Location added. Open Google Maps to check the pin.';
            button.disabled = false;
        }, () => {
            status.textContent = 'Couldn’t get your location. You can paste a Maps link instead.';
            button.disabled = false;
        }, { timeout: 10000, enableHighAccuracy: true });
    });

    window.GatherPartnerLocation = { url };
})();
