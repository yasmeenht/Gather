// Q10: describe-it search on the Town page. Signed-in people only; the server maps words to real tags and searches.
(() => {
    const section = document.getElementById('describeSearch');
    if (!section || !window.gatherCurrentUser || !window.gatherPost) return;
    section.hidden = false;
    const form = section.querySelector('[data-describe-form]');
    const status = section.querySelector('[data-describe-status]');
    const results = section.querySelector('[data-describe-results]');
    const text = (value) => document.createTextNode(String(value ?? ''));

    form.addEventListener('submit', async (event) => {
        event.preventDefault();
        const q = form.elements.q.value.trim();
        if (!q) { status.textContent = 'Write a few words first.'; return; }
        const button = form.querySelector('button[type=submit]');
        button.disabled = true;
        status.textContent = 'Searching…';
        try {
            const answer = await window.gatherPost('/api/ai/describe-search', { text: q });
            results.replaceChildren(...answer.results.map((place) => {
                const card = document.createElement('article');
                card.className = 'card';
                const title = document.createElement('h4');
                title.append(text(place.name));
                const meta = document.createElement('p');
                meta.className = 'sm mut';
                meta.append(text([place.area, place.matched.join(', ')].filter(Boolean).join(' · ')));
                const open = document.createElement('button');
                open.type = 'button';
                open.className = 'provider-open mt8';
                open.dataset.providerOpen = place.id;
                open.append(text('Photos & details ↗'));
                card.append(title, meta, open);
                return card;
            }));
            const how = answer.source === 'ai' ? 'AI picked the tags' : 'matched words to tags';
            status.textContent = answer.tags.length
                ? `${answer.results.length} ${answer.results.length === 1 ? 'place' : 'places'} for ${answer.tags.join(', ')} (${how}).`
                : 'No tags matched those words. Try words like “outdoor”, “vegan” or “quiet”.';
        } catch (error) {
            status.textContent = error.message || 'Search failed. Try again.';
        } finally {
            button.disabled = false;
        }
    });
})();
