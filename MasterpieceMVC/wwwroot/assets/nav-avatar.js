/* Shows the member's picture instead of the initials in the top bar. Without a picture, or when it fails, the initials stay. */
(() => {
    const user = document.querySelector('meta[name="gather-user"]');
    if (!user?.dataset.avatar || location.pathname === '/Profile') return;

    let avatarFailed = false;
    function showNavbarAvatar() {
        if (avatarFailed) return;
        document.querySelectorAll('.nav .bar a[href="/Profile"] .av').forEach(element => {
            if (element.querySelector('img')) return;
            const image = document.createElement('img');
            image.src = user.dataset.avatar;
            image.alt = '';
            // Back to the initials, and stay there: the observer below must not add the picture again.
            image.onerror = () => { avatarFailed = true; element.textContent = user.dataset.initials; };
            Object.assign(image.style, { width: '100%', height: '100%', objectFit: 'cover', borderRadius: 'inherit' });
            element.replaceChildren(image);
        });
    }

    document.addEventListener('DOMContentLoaded', () => {
        showNavbarAvatar();
        new MutationObserver(showNavbarAvatar).observe(document.body, { childList: true, subtree: true });
    });
})();
