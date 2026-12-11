(function () {
    try {
        var stored = localStorage.getItem('lms-theme');
        var theme = stored || (window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light');
        document.documentElement.setAttribute('data-bs-theme', theme === 'dark' ? 'dark' : 'light');
    } catch (e) {
        document.documentElement.setAttribute('data-bs-theme', 'light');
    }
})();
