/* gatherEmptyState({ ... }) → the HTML of one empty-state card (styles in empty-state.css).
   Full:    { note, title, text, action: { label, href } }  shows the four gather-type stickers.
   Compact: { compact: true, icon: 'calendar' | 'camera', tone: 'mint' | 'but' | 'cob' | 'coral', title, text } */
(() => {
    const paths = {
        restaurant: '<path d="M7 3v8M4.5 3v5a2.5 2.5 0 0 0 5 0V3M7 11v10M17 21V3c-2.5 1-4 4-4 8h4"/>',
        activity: '<circle cx="14.5" cy="5" r="2"/><path d="M7 21l3.5-7 3 2.5L15 21M8 11l3-3 3.5 1.5 2.5 4M10.5 14l-1-3.5"/>',
        tourism: '<path d="M3 10l9-6 9 6M5 10v9M9.5 10v9M14.5 10v9M19 10v9M3 20h18"/>',
        other: '<path d="M12 3l2.1 5.9L20 11l-5.9 2.1L12 19l-2.1-5.9L4 11l5.9-2.1z"/>',
        calendar: '<rect x="3.5" y="5" width="17" height="15" rx="3"/><path d="M3.5 10h17M8 3v4M16 3v4"/>',
        camera: '<path d="M4 8h3l2-3h6l2 3h3v11H4z"/><circle cx="12" cy="13" r="3.5"/>'
    };
    const svg = name => `<svg viewBox="0 0 24 24" aria-hidden="true">${paths[name] || paths.other}</svg>`;
    const esc = value => String(value ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

    window.gatherEmptyState = function (options) {
        const stickers = options.compact
            ? `<span class="emptyStateSticker ${esc(options.tone || 'mint')}">${svg(options.icon)}</span>`
            : [['cob', 'restaurant'], ['mint', 'activity'], ['but', 'tourism'], ['coral', 'other']]
                .map(([tone, name]) => `<span class="emptyStateSticker ${tone}">${svg(name)}</span>`).join('');
        const action = options.action
            ? `<a class="btn emptyStateAction" href="${esc(options.action.href)}">${esc(options.action.label)}</a>`
            : '';
        return `<div class="emptyState${options.compact ? ' compact' : ''}" role="status">
            <div class="emptyStateStickers" aria-hidden="true">${stickers}</div>
            <div>
                ${options.note ? `<p class="emptyStateNote">${esc(options.note)}</p>` : ''}
                <h3 class="emptyStateTitle">${esc(options.title)}</h3>
                ${options.text ? `<p class="emptyStateText">${esc(options.text)}</p>` : ''}
                ${action}
            </div>
        </div>`;
    };
})();
