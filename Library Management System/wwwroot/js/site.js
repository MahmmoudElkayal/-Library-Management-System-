// Library Management System - CSP compliant client-side enhancements.
// No inline handlers and no HTML-string injection are used; all dynamic
// markup is created with document.createElement and textContent.
(function () {
    'use strict';

    var pendingConfirmForm = null;

    // ---------------------------------------------------------
    // Confirmation modal (forms marked with data-confirm)
    // ---------------------------------------------------------
    document.addEventListener('submit', function (event) {
        var form = event.target;
        if (!form || typeof form.matches !== 'function' || !form.matches('form[data-confirm]')) {
            return;
        }

        if (form.dataset.confirmed === 'true') {
            delete form.dataset.confirmed;
            return;
        }

        var modalEl = document.getElementById('confirmActionModal');
        if (!modalEl || !window.bootstrap || !bootstrap.Modal) {
            // Fallback when the modal markup or Bootstrap bundle is unavailable.
            if (!window.confirm(form.dataset.confirm || 'Are you sure?')) {
                event.preventDefault();
            }
            return;
        }

        event.preventDefault();

        var messageEl = document.getElementById('confirmActionModalMessage');
        if (messageEl) {
            messageEl.textContent = form.dataset.confirm || 'Are you sure?';
        }

        pendingConfirmForm = form;
        bootstrap.Modal.getOrCreateInstance(modalEl).show();
    });

    function wireConfirmModal() {
        var modalEl = document.getElementById('confirmActionModal');
        var confirmButton = document.getElementById('confirmActionModalConfirm');
        if (!confirmButton) {
            return;
        }

        if (modalEl) {
            modalEl.addEventListener('hidden.bs.modal', function () {
                pendingConfirmForm = null;
            });
        }

        confirmButton.addEventListener('click', function () {
            var form = pendingConfirmForm;
            pendingConfirmForm = null;

            if (modalEl && window.bootstrap && bootstrap.Modal) {
                bootstrap.Modal.getOrCreateInstance(modalEl).hide();
            }

            if (!form) {
                return;
            }

            form.dataset.confirmed = 'true';
            form.requestSubmit();
        });
    }

    // ---------------------------------------------------------
    // Auto-dismissing Bootstrap toasts
    // ---------------------------------------------------------
    function initToasts() {
        if (!window.bootstrap || !bootstrap.Toast) {
            return;
        }

        document.querySelectorAll('.toast-container .toast').forEach(function (el) {
            bootstrap.Toast.getOrCreateInstance(el).show();
        });
    }

    // ---------------------------------------------------------
    // Light / dark theme toggle
    // ---------------------------------------------------------
    function updateThemeToggles() {
        var isDark = document.documentElement.getAttribute('data-bs-theme') === 'dark';

        document.querySelectorAll('[data-theme-toggle]').forEach(function (button) {
            button.setAttribute('aria-pressed', isDark ? 'true' : 'false');
            button.setAttribute('title', isDark ? 'Switch to light theme' : 'Switch to dark theme');

            var icon = button.querySelector('[data-theme-icon]');
            if (icon) {
                icon.classList.toggle('bi-sun', isDark);
                icon.classList.toggle('bi-moon-stars', !isDark);
            }
        });
    }

    document.addEventListener('click', function (event) {
        var target = event.target;
        var button = target && typeof target.closest === 'function'
            ? target.closest('[data-theme-toggle]')
            : null;

        if (!button) {
            return;
        }

        var next = document.documentElement.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        document.documentElement.dataset.bsTheme = next;

        try {
            localStorage.setItem('lms-theme', next);
        } catch (e) {
            // Storage can be blocked (private mode); theme still applies for this page.
        }

        updateThemeToggles();
    });

    // ---------------------------------------------------------
    // Client-side image preview for file inputs
    // ---------------------------------------------------------
    document.addEventListener('change', function (event) {
        var input = event.target;
        if (!input || input.type !== 'file'
            || typeof input.matches !== 'function'
            || !input.matches('input[type="file"][data-image-preview]')) {
            return;
        }

        var selector = input.getAttribute('data-image-preview');
        if (!selector) {
            return;
        }

        var previewImg = document.querySelector(selector);
        if (!previewImg) {
            return;
        }

        function resetPreview() {
            previewImg.removeAttribute('src');
            var wrapper = previewImg.closest('[data-image-preview-wrapper]')
                || previewImg.parentElement;
            if (wrapper) {
                wrapper.classList.add('d-none');
            }
        }

        var file = input.files && input.files[0];
        if (!file || !file.type || !file.type.startsWith('image/')) {
            resetPreview();
            return;
        }

        var reader = new FileReader();
        reader.addEventListener('load', function () {
            previewImg.src = reader.result;

            var wrapper = previewImg.closest('[data-image-preview-wrapper]')
                || previewImg.closest('.d-none');
            if (wrapper) {
                wrapper.classList.remove('d-none');
            }
        });
        reader.readAsDataURL(file);
    });

    // ---------------------------------------------------------
    // Cascading Member -> Borrow record dropdown
    // ---------------------------------------------------------
    function createOption(value, text) {
        var option = document.createElement('option');
        option.value = value;
        option.textContent = text;
        return option;
    }

    function loadMemberBorrows(selectEl, preserveSelected) {
        var targetSelector = selectEl.getAttribute('data-borrows-target');
        var url = selectEl.getAttribute('data-borrows-url');
        if (!targetSelector || !url) {
            return;
        }

        var target = document.querySelector(targetSelector);
        if (!target) {
            return;
        }

        var memberId = selectEl.value;

        if (!memberId) {
            target.replaceChildren();
            target.appendChild(createOption('', '-- Select Member First --'));
            target.disabled = false;
            return;
        }

        target.disabled = true;

        fetch(url + '?memberId=' + encodeURIComponent(memberId), {
            headers: { 'Accept': 'application/json' }
        })
            .then(function (response) {
                if (!response.ok) {
                    throw new Error('HTTP ' + response.status);
                }
                return response.json();
            })
            .then(function (items) {
                target.replaceChildren();
                target.appendChild(createOption('', '-- Select Borrow Record --'));

                (items || []).forEach(function (item) {
                    var option = document.createElement('option');
                    option.value = item.value;
                    option.textContent = item.text;
                    target.appendChild(option);
                });

                if (preserveSelected && Array.from(target.options).some(function (o) { return o.value === preserveSelected; })) {
                    target.value = preserveSelected;
                } else {
                    target.value = '';
                }

                target.disabled = false;
            })
            .catch(function () {
                target.replaceChildren();
                target.appendChild(createOption('', '-- Unable to load borrow records --'));
                target.disabled = false;
            });
    }

    function initBorrowCascades() {
        document.querySelectorAll('select[data-borrows-target]').forEach(function (selectEl) {
            var targetSelector = selectEl.getAttribute('data-borrows-target');
            var target = targetSelector ? document.querySelector(targetSelector) : null;
            var initialSelection = target
                ? (target.dataset.selectedBorrowId || target.value || '')
                : '';

            selectEl.addEventListener('change', function () {
                loadMemberBorrows(selectEl, '');
            });

            if (selectEl.value) {
                loadMemberBorrows(selectEl, initialSelection);
            }
        });
    }

    // ---------------------------------------------------------
    // Bootstrapping
    // ---------------------------------------------------------
    document.addEventListener('DOMContentLoaded', function () {
        wireConfirmModal();
        initToasts();
        updateThemeToggles();
        initBorrowCascades();
    });
})();
