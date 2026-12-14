
(() => {
    const key = 'uretimtakibi-theme';
    const system = window.matchMedia('(prefers-color-scheme: dark)');
    const root = document.documentElement;
    let preference;
    try {
        preference = localStorage.getItem(key);
    } catch {
        // Use the device preference when storage is unavailable.
    }

    function applyTheme() {
        const dark = preference === 'dark' || (preference !== 'light' && system.matches);
        root.classList.toggle('dark', dark);
        root.style.colorScheme = dark ? 'dark' : 'light';
        document.querySelectorAll('[data-theme-toggle]').forEach((button) => {
            button.setAttribute('aria-pressed', String(dark));
            button.querySelector('[data-theme-icon]').textContent = dark ? 'light_mode' : 'dark_mode';
        });
        document.dispatchEvent(new Event('workspace-theme-changed'));
    }

    applyTheme();
    system.addEventListener('change', applyTheme);
    document.addEventListener('DOMContentLoaded', () => {
        applyTheme();
        document.querySelectorAll('[data-theme-toggle]').forEach((button) => {
            button.addEventListener('click', () => {
                preference = root.classList.contains('dark') ? 'light' : 'dark';
                try {
                    localStorage.setItem(key, preference);
                } catch {
                    // The selection still applies to this page.
                }
                applyTheme();
            });
        });
    });
})();
