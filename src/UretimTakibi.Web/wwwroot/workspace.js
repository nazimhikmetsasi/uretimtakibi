
(() => {
    const menu = document.querySelector('#workspace-menu');
    const opener = document.querySelector('#open-menu');
    const desktop = window.matchMedia('(min-width: 768px)');

    opener.addEventListener('click', () => {
        menu.showModal();
        opener.setAttribute('aria-expanded', 'true');
        document.body.classList.add('menu-open');
    });
    menu.addEventListener('close', () => {
        opener.setAttribute('aria-expanded', 'false');
        document.body.classList.remove('menu-open');
        if (!desktop.matches) opener.focus();
    });
    menu.addEventListener('click', (event) => {
        if (event.target !== menu) return;
        const rect = menu.getBoundingClientRect();
        if (event.clientX > rect.right || event.clientX < rect.left) menu.close();
    });
    desktop.addEventListener('change', ({ matches }) => {
        if (matches && menu.open) menu.close();
    });

    document.querySelectorAll('main .overflow-x-auto').forEach((region) => {
        if (!region.querySelector('table')) return;
        region.setAttribute('tabindex', '0');
        region.setAttribute('role', 'region');
        region.setAttribute('aria-label', 'Yatay kaydırılabilir tablo');
    });
})();
