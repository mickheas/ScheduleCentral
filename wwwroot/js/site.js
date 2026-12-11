// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Simple custom accordion logic for elements marked with data-sc-accordion
(function () {
    function initScAccordions() {
        var accordions = document.querySelectorAll('[data-sc-accordion="true"]');
        if (!accordions.length) return;

        accordions.forEach(function (accordion) {
            var single = accordion.getAttribute('data-sc-accordion-single') === 'true';

            accordion.querySelectorAll('[data-sc-accordion-toggle]').forEach(function (btn) {
                btn.addEventListener('click', function () {
                    var targetSelector = btn.getAttribute('data-sc-target');
                    if (!targetSelector) return;

                    var target = accordion.querySelector(targetSelector) || document.querySelector(targetSelector);
                    if (!target) return;

                    var isOpen = target.classList.contains('sc-open');

                    if (single) {
                        accordion.querySelectorAll('.sc-accordion-panel.sc-open').forEach(function (pane) {
                            if (pane === target) return;
                            pane.classList.remove('sc-open');
                            var headerBtn = accordion.querySelector('[data-sc-target="#' + pane.id + '"]');
                            if (headerBtn) {
                                headerBtn.classList.add('collapsed');
                            }
                        });
                    }

                    if (isOpen) {
                        target.classList.remove('sc-open');
                        btn.classList.add('collapsed');
                    } else {
                        target.classList.add('sc-open');
                        btn.classList.remove('collapsed');
                    }
                });
            });
        });
    }

    function checkMobileWarning() {
        var isMobileUA = /Android|webOS|iPhone|iPad|iPod|BlackBerry|IEMobile|Opera Mini/i.test(navigator.userAgent);
        var isSmallScreen = window.screen.width < 992 || window.innerWidth < 992;
        var wasDismissed = sessionStorage.getItem('dismissedMobileWarning');

        if ((isMobileUA || isSmallScreen) && !wasDismissed) {
            var overlay = document.getElementById('mobile-desktop-warning');
            if (overlay) {
                overlay.style.display = 'flex';
            }
        }
    }

    function initThemeAndSidebar() {
        var htmlElement = document.documentElement;
        var themeToggleBtn = document.getElementById('themeToggle');
        var themeIcon = document.getElementById('themeIcon');

        var mql = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;
        var getStoredTheme = function () { return localStorage.getItem('theme'); };
        var setStoredTheme = function (theme) { localStorage.setItem('theme', theme); };
        var getSystemTheme = function () { return mql && mql.matches ? 'dark' : 'light'; };

        var applyTheme = function (theme) {
            htmlElement.setAttribute('data-bs-theme', theme);
            if (themeIcon) {
                if (theme === 'dark') {
                    themeIcon.classList.remove('bi-moon');
                    themeIcon.classList.add('bi-sun-fill');
                } else {
                    themeIcon.classList.remove('bi-sun-fill');
                    themeIcon.classList.add('bi-moon');
                }
            }
        };

        applyTheme(getStoredTheme() || getSystemTheme());

        if (mql) {
            var onSystemThemeChange = function () {
                if (!getStoredTheme()) {
                    applyTheme(getSystemTheme());
                }
            };
            if (mql.addEventListener) {
                mql.addEventListener('change', onSystemThemeChange);
            } else if (mql.addListener) {
                mql.addListener(onSystemThemeChange);
            }
        }

        if (themeToggleBtn) {
            themeToggleBtn.addEventListener('click', function () {
                var currentTheme = htmlElement.getAttribute('data-bs-theme');
                var newTheme = currentTheme === 'light' ? 'dark' : 'light';
                setStoredTheme(newTheme);
                applyTheme(newTheme);
            });
        }

        var toggleBtn = document.getElementById('sidebarToggle');
        var sidebar = document.getElementById('sidebar');

        if (toggleBtn && sidebar) {
            if (localStorage.getItem('sidebarExpanded') === 'true') {
                sidebar.classList.add('expanded');
            }

            toggleBtn.addEventListener('click', function () {
                sidebar.classList.toggle('expanded');
                localStorage.setItem('sidebarExpanded', sidebar.classList.contains('expanded'));
            });
        }
    }

    document.addEventListener('click', function (e) {
        if (e.target && e.target.id === 'btnDismissMobileWarning') {
            var overlay = document.getElementById('mobile-desktop-warning');
            if (overlay) overlay.style.display = 'none';
            sessionStorage.setItem('dismissedMobileWarning', 'true');
        }
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', function () {
            initScAccordions();
            checkMobileWarning();
            initThemeAndSidebar();
        });
    } else {
        initScAccordions();
        checkMobileWarning();
        initThemeAndSidebar();
    }
})();
