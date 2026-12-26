/* Shows a photo when it has loaded. A photo that fails is replaced by its data-fallback, or removed so the drawing behind it stays.
   One listener for the whole page, because the security header does not allow onload="" in the markup. */
(() => {
    const photo = event => event.target instanceof HTMLImageElement && event.target.hasAttribute('data-photo') ? event.target : null;
    document.addEventListener('load', event => photo(event)?.classList.add('ok'), true);
    document.addEventListener('error', event => {
        const image = photo(event), spare = image?.dataset.photo;
        if (!image) return;
        if (!spare) { image.remove(); return; }
        image.dataset.photo = '';
        image.src = spare;
    }, true);
})();
