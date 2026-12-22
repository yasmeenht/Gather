// menu.js
/* The restaurant's menu: categories, items and their photos. Every change is saved through hub-api.js. */
(() => {
    'use strict';
    const { esc } = HubVisuals, W = HubWS, WS = HubWorkspace, S = HubStore;
    const findItem = (ws, target) => ws.menu.items.find(item => item.id === target.dataset.id);

    // The item's own photo, or an illustration when it has none. The listing preview uses it too.
    WS.menuThumb = item => `<div class="dish-thumb" aria-label="${item.url ? 'Menu item photo' : 'Illustrated menu placeholder'}">${
        WS.photoTile(item.url ? { ...item.art, url: item.url } : item.art || { kind: 'bowl', palette: 'sunset' })}</div>`;

    function categoryForm(ws, category) {
        HubUI.openForm({
            title: category ? 'Rename category' : 'Add menu category',
            submitLabel: category ? 'Save name' : 'Add category',
            values: category || {},
            fields: [{ key: 'name', label: 'Category name', required: true, ph: 'e.g. Starters' }],
            onSave: async ({ name }) => {
                if (!category) return HubApi.change(ws, 'menu/categories/add', { name }, 'Menu category added.');
                if (await HubApi.change(ws, 'menu/categories/' + category.id + '/rename', { name }, 'Category renamed.', false)) HubApi.loadMenu(ws);
            }
        });
    }

    function itemForm(ws, item) {
        if (!ws.menu.categories.length) return categoryForm(ws);
        HubUI.openForm({
            title: item ? 'Edit menu item' : 'Add a menu item',
            submitLabel: item ? 'Save changes' : 'Add to menu',
            compact: true,
            values: { ...item, category: item?.cat || '', url: item?.url || '' },
            fields: [
                { key: 'name', label: 'Item name', required: true, ph: 'e.g. Grilled chicken with rice' },
                { key: 'category', label: 'Menu category', type: 'select', required: true,
                    options: [['', 'Choose a category'], ...ws.menu.categories.map(category => [category.id, category.name])] },
                { key: 'price', label: 'Price in JOD', type: 'number', min: 0.25, step: 0.01, required: true },
                { key: 'desc', label: 'Ingredients or serving details (optional)', type: 'textarea' },
                { key: 'popular', label: 'Chef’s pick', type: 'checkbox' },
                { key: 'soldOut', label: 'Sold out', type: 'checkbox' },
                { key: 'url', label: 'Item photo (optional)', type: 'file' }
            ],
            onSave: values => HubApi.menuItem(ws, item, values)
        });
    }

    function itemRow(ws, item) {
        // A dish the owner hid can be shown again. One hidden by Gather gets a note with the reason instead.
        const chips = (item.hidden && item.canShow ? '<span class="chip sm coral">Hidden</span>' : '') +
            (item.soldOut ? '<span class="chip sm">Sold out</span>' : '');
        const visibility = item.canShow ? `<button data-ws="item-show" data-id="${item.id}">Show</button>`
            : item.hidden ? '' : `<button data-ws="item-delete" data-id="${item.id}">Hide</button>`;
        return `<article class="h-panel menu-row">${WS.menuThumb(item)}<div class="menu-item-copy"><h3>${esc(item.name)}</h3>
            <small>${esc(ws.menu.categories.find(category => category.id === item.cat)?.name || '')}</small><p class="mut">${esc(item.desc)}</p>
            <div class="h-tags">${(item.tags || []).map(tag => `<span class="chip sm">${esc(tag)}</span>`).join('')}</div>${WS.itemNote(item)}</div>
            <b>${W.jd(item.price)}</b><div class="h-mini">${chips}<button data-ws="item-edit" data-id="${item.id}">Edit</button>${visibility}</div></article>`;
    }

    WS.sections.menu = (ws, s) => {
        const query = (s.menuQuery || '').toLowerCase();
        const category = ws.menu.categories.find(row => row.id === s.menuCat);
        const shown = ws.menu.items.filter(item => (!category || item.cat === category.id) &&
            (item.name + ' ' + item.desc).toLowerCase().includes(query));
        const head = WS.sectionHead('your menu', 'Menu', 'Create categories first, then choose one for each item.',
            `<div class="menu-actions"><button class="btn ghost" data-ws="category-add">+ Add category</button>
             <button class="btn" data-ws="item-add">+ Add menu item</button></div>`);
        const filters = `<label class="field"><span>Find an item in your menu</span><input class="in" data-menu-find value="${esc(s.menuQuery || '')}" placeholder="Search by item name or ingredient"></label>
            <label class="field"><span>Menu category</span><select class="in" data-menu-category><option value="all">All categories</option>${ws.menu.categories.map(row =>
                `<option value="${esc(row.id)}" ${category === row ? 'selected' : ''}>${esc(row.name)}</option>`).join('')}</select></label>
            ${category ? '<div class="h-mini menu-category-tools"><button data-ws="cat-rename">Rename this category</button><button data-ws="cat-delete">Delete this category</button></div>' : ''}`;
        if (!ws.menu.items.length && !ws.menu.categories.length) return head + `<div class="h-panel empty-menu"><h2>Start with one item people can order</h2>
            <p class="mut">For example, add “Grilled chicken with rice”, choose “Grills” as its section, and enter the price. Photos and extra tags are optional.</p>
            <button class="btn" data-ws="item-add">Add your first menu item</button></div>`;
        const empty = ws.menu.items.length ? 'No items match. Try a different name or ingredient.' : 'No items yet. Add your first menu item.';
        return head + filters + `<div class="menu-rows">${shown.map(item => itemRow(ws, item)).join('') || `<p>${empty}</p>`}</div>`;
    };

    WS.actions['category-add'] = (target, ws) => categoryForm(ws);
    WS.actions['cat-rename'] = (target, ws, s) => categoryForm(ws, ws.menu.categories.find(row => row.id === s.menuCat));
    WS.actions['cat-delete'] = async (target, ws, s) => {
        if (ws.menu.items.some(item => item.cat === s.menuCat)) return HubShell.toast('Move the items in this category to another one first.');
        if (await HubApi.change(ws, 'menu/categories/' + s.menuCat + '/delete', {}, 'Category deleted.', false)) {
            s.menuCat = 'all';
            HubApi.loadMenu(ws);
        }
    };
    WS.actions['item-add'] = (target, ws) => itemForm(ws);
    WS.actions['item-edit'] = (target, ws) => itemForm(ws, findItem(ws, target));
    WS.actions['item-delete'] = (target, ws) => {
        const item = findItem(ws, target);
        HubUI.confirm({ title: `Hide ${item.name}?`, message: 'It will be hidden from your public menu. You can show it again later.', yesLabel: 'Hide dish',
            onYes: () => HubApi.change(ws, 'menu/items/' + item.id + '/hide', {}, 'Dish hidden.') });
    };
    WS.actions['item-show'] = (target, ws) => HubApi.change(ws, 'menu/items/' + target.dataset.id + '/show', {}, 'Dish shown.');

    document.addEventListener('input', event => {
        if (!event.target.matches('[data-menu-find]') || !S.state.workspace) return;
        const caret = event.target.selectionStart;
        S.state.menuQuery = event.target.value;
        WS.refresh();
        const field = document.querySelector('[data-menu-find]');
        field?.focus();
        field?.setSelectionRange(caret, caret);
    });
})();
