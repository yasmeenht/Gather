/* SETTINGS: the site rules the backend really enforces (X06), plus partner prices.
   Branding and homepage text were removed from the form; their stored values stay untouched.
   Zoom and weekly digest are required features still waiting for their guide: shown, disabled, never sent. */
const storedPartnerPrices = document.getElementById('app').dataset;
siteSettings.partnerMonthly = Number(storedPartnerPrices.partnerMonthly);
siteSettings.partnerYearly = Number(storedPartnerPrices.partnerYearly);

// The fields PUT /admin/api/settings accepts (docs/history/X06-backend-handoff.md).
const SETTINGS_SWITCHES = ['maintenance', 'signups', 'galleries', 'reviewPlaces', 'photoReporting'];
const NO_LIMIT_CEILING = 32767; // Stored as "no custom limit": the API reads it back as null.

let savingPartnerSettings = false;

function settingsSwitch(key, label, description) {
    return `<div class="setrow"><div><b id="set-${key}">${label}</b><div class="sm mut">${description}</div></div><input type="checkbox" class="sw" name="${key}" ${siteSettings[key] ? 'checked' : ''} aria-labelledby="set-${key}" style="appearance:none;cursor:pointer"></div>`;
}

// A rule the platform always applies: shown, never switchable.
function settingsPolicy(label, description) {
    return `<div class="setrow"><div><b>${label}</b><div class="sm mut">${description}</div></div><span class="chip sm cob">Always on</span></div>`;
}

// A required feature that is not built yet: the stored value is shown but cannot be changed.
function settingsPending(key, label, description) {
    return `<div class="setrow"><div><b id="set-${key}">${label} <span class="chip sm lil">Not active yet</span></b><div class="sm mut">${description}</div></div><input type="checkbox" class="sw" ${siteSettings[key] ? 'checked' : ''} disabled aria-labelledby="set-${key}" style="appearance:none;opacity:.45"></div>`;
}

function priceInput(key, label) {
    return `<label class="field mt16"><span>${label}</span><input class="in" name="${key}" type="number" min="0.01" max="99999999.99" step="0.01" required value="${esc(String(siteSettings[key] ?? ''))}"></label>`;
}

function limitInput() {
    const value = siteSettings.maxParticipants ?? '';
    return `<label class="field mt16"><span>Maximum people in a Gather</span><input class="in" name="maxParticipants" type="number" min="2" max="${NO_LIMIT_CEILING - 1}" step="1" placeholder="No limit" value="${esc(String(value))}" aria-describedby="limit-help"></label>
        <p class="xs mut mt8" id="limit-help">The manager and joined guests count; pending invitations don’t. Leave empty for no limit. Lowering it never removes anyone.</p>`;
}

adminSettings = function () {
    const paused = siteSettings.maintenance
        ? '<div class="card" role="status" style="background:#fff4d6;margin-bottom:16px"><b>Maintenance mode is on.</b><p class="sm mt8">Only administrators can use Gather right now. Everyone else sees the maintenance page.</p></div>'
        : '';
    return admShell('settings', 'Settings', 'Site rules and partner prices.', `${paused}<form data-form="adminsettings"><div class="grid g2" style="align-items:start">
        <div class="card"><h3>Access</h3>
            ${settingsSwitch('maintenance', 'Maintenance mode', 'Pause Gather for everyone except administrators. Sign-in and password reset stay open.')}
            ${settingsSwitch('signups', 'Allow new sign-ups', 'People can create new accounts.')}
            ${limitInput()}
        </div>
        <div class="card"><h3>Features &amp; moderation</h3>
            ${settingsSwitch('galleries', 'Shared galleries', 'Groups can share photos from their Gathers.')}
            ${settingsSwitch('reviewPlaces', 'Review new places', 'New partner places wait for admin approval before they go live.')}
            ${settingsSwitch('photoReporting', 'Photo reporting', 'Members can report gallery photos.')}
        </div>
        <div class="card"><h3>Always-on rules</h3>
            ${settingsPolicy('Email verification', 'Every new account confirms its email before using Gather.')}
            ${settingsPolicy('Anonymous voting', 'Votes are secret. Only totals appear, after everyone has voted.')}
            <p class="xs mut mt16">Managers can add a meeting link from any provider to their Gather.</p>
        </div>
        <div class="card"><h3>Partner plans</h3>
            ${priceInput('partnerMonthly', 'Partner price per month (JD)')}
            ${priceInput('partnerYearly', 'Partner price per year (JD)')}
        </div>
        <div class="card"><h3>Coming next</h3>
            ${settingsPending('zoom', 'Zoom meetings', 'Planned. Until it arrives, managers can still add a meeting link from any provider.')}
            ${settingsPending('digest', 'Weekly digest to admins', 'Planned. No digest emails are sent yet.')}
        </div>
    </div><div class="row g8 mt24"><button class="btn blk">Save changes</button><button class="btn w" type="button" data-act="settingscancel">Cancel</button></div></form>`);
};

ACT.settingscancel = () => {
    rerender();
    toast('Unsaved changes discarded');
};

FORM.adminsettings = async form => {
    if (savingPartnerSettings) return;
    const data = new FormData(form);
    const settings = Object.fromEntries(SETTINGS_SWITCHES.map(key => [key, data.has(key)]));
    const limitText = String(data.get('maxParticipants') || '').trim();
    settings.maxParticipants = limitText === '' ? null : Number(limitText);
    const partnerMonthly = Number(data.get('partnerMonthly'));
    const partnerYearly = Number(data.get('partnerYearly'));

    if (settings.maxParticipants !== null &&
        (!Number.isInteger(settings.maxParticipants) || settings.maxParticipants < 2 || settings.maxParticipants >= NO_LIMIT_CEILING))
        return toast('Maximum people must be a whole number from 2, or empty for no limit');
    if (!(partnerMonthly > 0) || !(partnerYearly > 0)) return toast('Partner prices must be more than 0');
    if (settings.maintenance && !siteSettings.maintenance && window.gatherConfirm &&
        !await window.gatherConfirm({
            title: 'Turn on maintenance mode?',
            text: 'Everyone except administrators will see the maintenance page until you turn it off.',
            confirm: 'Turn on', keep: 'Keep Gather open'
        })) return;

    const pricesChanged = partnerMonthly !== siteSettings.partnerMonthly || partnerYearly !== siteSettings.partnerYearly;
    savingPartnerSettings = true;
    const submit = form.querySelector('button:not([type="button"])');
    submit.disabled = true;
    try {
        await gatherPut('/admin/api/settings', settings);
        // Show what the server saved, not what was sent.
        Object.assign(siteSettings, await (await fetch('/admin/api/settings', {headers: {Accept: 'application/json'}, cache: 'no-store'})).json());
        if (pricesChanged) {
            await gatherPost('/admin/api/settings/prices', {partnerMonthly, partnerYearly});
            Object.assign(siteSettings, {partnerMonthly, partnerYearly});
        }
        rerender();
        toast('Settings saved');
    } catch (error) {
        toast(error.message || 'Could not save the settings. Please try again.');
    } finally {
        savingPartnerSettings = false;
        submit.disabled = false;
    }
};
