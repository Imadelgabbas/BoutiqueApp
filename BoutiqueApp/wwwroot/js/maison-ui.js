(function () {
    'use strict';

    // Restore after the browser has finished its own navigation restoration and
    // the final layout is available. CSS smooth scrolling must not animate a
    // return from a POST action or race with the initial page position.
    const afterPageReady = (callback) => {
        const run = () => window.requestAnimationFrame(() => window.requestAnimationFrame(callback));
        if (document.readyState === 'complete') run();
        else window.addEventListener('pageshow', run, { once: true });
    };

    const dashboard = document.querySelector('[data-courier-dashboard]');
    const notificationsPage = document.querySelector('[data-notifications-page]');
    const accountToggle = document.querySelector('[data-courier-account-toggle="true"]');
    const accountMenu = document.querySelector('[data-courier-account-menu="true"]');

    const closeCourierAccountMenu = () => {
        if (!(accountToggle instanceof HTMLElement) || typeof bootstrap === 'undefined' || !bootstrap.Dropdown) {
            return;
        }

        const instance = bootstrap.Dropdown.getInstance(accountToggle);
        if (instance) {
            instance.hide();
        }
    };

    if (accountToggle instanceof HTMLElement && accountMenu instanceof HTMLElement) {
        document.addEventListener('click', (event) => {
            if (!(event.target instanceof Node)) {
                return;
            }

            if (!accountToggle.contains(event.target) && !accountMenu.contains(event.target)) {
                closeCourierAccountMenu();
            }
        });

        document.addEventListener('keydown', (event) => {
            if (event.key === 'Escape' && accountMenu.classList.contains('show')) {
                closeCourierAccountMenu();
                accountToggle.focus({ preventScroll: true });
            }
        });
    }


    if (notificationsPage instanceof HTMLElement) {
        const notificationPrefix = 'maison-cuir:notifications:';
        const notificationScrollKey = notificationPrefix + 'scroll-y';
        const notificationItemKey = notificationPrefix + 'item-id';
        const notificationFeedbackKey = notificationPrefix + 'feedback';

        notificationsPage.querySelectorAll('form[data-notification-action]').forEach((form) => {
            form.addEventListener('submit', (event) => {
                if (!(form instanceof HTMLFormElement) || !form.checkValidity()) {
                    return;
                }

                if (form.dataset.submitting === 'true') {
                    event.preventDefault();
                    return;
                }

                form.dataset.submitting = 'true';
                const item = form.closest('[data-notification-id]');
                const button = form.querySelector('button[type="submit"]');
                const action = form.dataset.notificationAction;

                sessionStorage.setItem(notificationScrollKey, String(window.scrollY));
                sessionStorage.setItem(
                    notificationFeedbackKey,
                    action === 'all' ? 'Toutes les notifications ont été marquées comme lues.' : 'Notification marquée comme lue.'
                );

                if (item instanceof HTMLElement && item.dataset.notificationId) {
                    sessionStorage.setItem(notificationItemKey, item.dataset.notificationId);
                } else {
                    sessionStorage.removeItem(notificationItemKey);
                }

                if (button instanceof HTMLButtonElement) {
                    button.disabled = true;
                    button.classList.add('is-loading');
                    button.setAttribute('aria-busy', 'true');
                    const icon = button.querySelector('i');
                    if (icon instanceof HTMLElement) {
                        icon.className = 'bi bi-arrow-repeat';
                    }
                }
            });
        });

        const savedNotificationScroll = Number.parseInt(sessionStorage.getItem(notificationScrollKey) || '', 10);
        const savedNotificationId = sessionStorage.getItem(notificationItemKey);
        const savedNotificationFeedback = sessionStorage.getItem(notificationFeedbackKey);
        const feedbackHost = notificationsPage.querySelector('.notifications-feedback-host');

        if (savedNotificationFeedback && feedbackHost instanceof HTMLElement) {
            const feedback = document.createElement('div');
            feedback.className = 'notifications-feedback';
            feedback.setAttribute('role', 'status');
            feedback.innerHTML = '<i class="bi bi-check-circle-fill" aria-hidden="true"></i><span></span>';
            const feedbackText = feedback.querySelector('span');
            if (feedbackText) {
                feedbackText.textContent = savedNotificationFeedback;
            }
            feedbackHost.append(feedback);
        }

        afterPageReady(() => {
            if (Number.isFinite(savedNotificationScroll)) {
                window.scrollTo({ top: Math.max(0, savedNotificationScroll), left: 0, behavior: 'instant' });
            } else if (savedNotificationId) {
                const escapedId = window.CSS && typeof window.CSS.escape === 'function'
                    ? window.CSS.escape(savedNotificationId)
                    : savedNotificationId.replace(/[^a-zA-Z0-9_-]/g, '');
                const item = notificationsPage.querySelector(`[data-notification-id="${escapedId}"]`);
                if (item instanceof HTMLElement) {
                    item.scrollIntoView({ block: 'center', behavior: 'instant' });
                }
            }

            sessionStorage.removeItem(notificationScrollKey);
            sessionStorage.removeItem(notificationItemKey);
            sessionStorage.removeItem(notificationFeedbackKey);
        });

        window.addEventListener('pageshow', () => {
            notificationsPage.querySelectorAll('form[data-submitting="true"]').forEach((form) => {
                delete form.dataset.submitting;
                const button = form.querySelector('button[type="submit"]');
                if (button instanceof HTMLButtonElement) {
                    button.disabled = false;
                    button.classList.remove('is-loading');
                    button.removeAttribute('aria-busy');
                }
            });
        });
    }

    // Keep the dashboard's exact position and list context through existing management pages and POST redirects.
    if (document.body.classList.contains('maison-cuir-admin-shell')) {
        const key = 'maison-cuir:admin-dashboard-context';
        const adminDashboard = document.querySelector('[data-admin-dashboard]');
        const listIdentity = (value) => {
            const url = new URL(value, window.location.origin);
            return [url.searchParams.get('queue') || 'all', url.searchParams.get('page') || '1', url.searchParams.get('q') || ''].join('|');
        };
        const readContext = () => {
            try {
                const saved = JSON.parse(sessionStorage.getItem(key) || 'null');
                if (!saved || Date.now() - saved.at > 30 * 60 * 1000 || !Number.isFinite(saved.y)) return null;
                const url = new URL(saved.url, window.location.origin);
                return url.origin === window.location.origin && url.pathname === '/Admin' ? saved : null;
            } catch { return null; }
        };
        if (adminDashboard) {
            adminDashboard.querySelectorAll('[data-admin-context-link]').forEach(link => link.addEventListener('click', () => {
                const destination = new URL(link.href, window.location.origin);
                const target = destination.searchParams.get('returnUrl') || '/Admin';
                const safe = new URL(target, window.location.origin);
                if (safe.origin !== window.location.origin || safe.pathname !== '/Admin') return;
                try { sessionStorage.setItem(key, JSON.stringify({ url: safe.pathname + safe.search + safe.hash, y: window.scrollY, at: Date.now() })); } catch { /* Optional enhancement. */ }
            }));
            const saved = readContext();
            if (saved && listIdentity(saved.url) === listIdentity(window.location.href)) {
                afterPageReady(() => {
                    window.scrollTo({ top: Math.max(0, saved.y), left: 0, behavior: 'instant' });
                    try { sessionStorage.removeItem(key); } catch { /* Optional enhancement. */ }
                });
            }
        } else if (/^\/(Commandes|Paiement)(\/|$)/i.test(window.location.pathname)) {
            const saved = readContext();
            if (saved && !Array.from(document.querySelectorAll('a')).some(link => link.textContent.includes('Retour au dashboard'))) {
                const back = document.createElement('a');
                back.className = 'mc-admin-text-link mc-admin-context-back';
                back.href = saved.url;
                back.textContent = '← Retour au dashboard';
                document.getElementById('main-content')?.prepend(back);
            }
        }
    }

    const isClientJourneyPage = document.body.matches(
        'body.page-produits, body.page-wishlist, body.page-panier, body.page-commandes:not(.maison-cuir-admin-shell)'
    );

    // Other workspaces share the same interaction primitives. Existing client,
    // courier and notification handlers keep ownership of their own forms.
    const isSharedWorkspace = !isClientJourneyPage
        && !(dashboard instanceof HTMLElement)
        && !(notificationsPage instanceof HTMLElement);
    if (isSharedWorkspace) {
        const contextKey = 'maison-cuir:workspace:action-context';
        const forms = Array.from(document.querySelectorAll('.main-shell form[method="post" i]'));
        const resetForm = (form) => {
            delete form.dataset.uiSubmitting;
            form.querySelectorAll('[data-ui-busy-button]').forEach((button) => {
                button.disabled = false;
                button.classList.remove('is-loading');
                button.removeAttribute('aria-busy');
                delete button.dataset.uiBusyButton;
            });
        };
        forms.forEach((form) => {
            form.addEventListener('submit', (event) => {
                if (event.defaultPrevented || !form.checkValidity()) return;
                if (form.dataset.uiSubmitting === 'true') {
                    event.preventDefault();
                    return;
                }
                // Let validation, confirmation and AJAX handlers finish first.
                queueMicrotask(() => {
                    if (event.defaultPrevented) return;
                    form.dataset.uiSubmitting = 'true';
                    try {
                        sessionStorage.setItem(contextKey, JSON.stringify({
                            path: window.location.pathname,
                            scroll: window.scrollY,
                            action: form.getAttribute('action') || ''
                        }));
                    } catch { /* Storage availability must never block an action. */ }
                    const button = event.submitter;
                    // Named submitters contribute a value to the request. Keep
                    // those enabled so presentation never changes the payload.
                    if (button instanceof HTMLButtonElement && !button.name) {
                        button.disabled = true;
                        button.dataset.uiBusyButton = 'true';
                        button.classList.add('is-loading');
                        button.setAttribute('aria-busy', 'true');
                    }
                });
            });
        });
        let actionContext;
        try {
            actionContext = JSON.parse(sessionStorage.getItem(contextKey) || 'null');
            sessionStorage.removeItem(contextKey);
        } catch { actionContext = null; }
        if (actionContext && actionContext.path === window.location.pathname) {
            const feedback = document.querySelector('.main-shell > .alert');
            const form = forms.find(item => (item.getAttribute('action') || '') === actionContext.action);
            if (form && feedback) {
                feedback.classList.add('mc-inline-feedback');
                form.insertAdjacentElement('beforebegin', feedback);
            }
            if (Number.isFinite(actionContext.scroll)) {
                afterPageReady(() => window.scrollTo({
                    top: Math.max(0, actionContext.scroll), left: 0, behavior: 'instant'
                }));
            }
        }
        window.addEventListener('pageshow', () => forms.forEach(resetForm));
    }

    document.querySelectorAll('.alert').forEach((alert) => {
        if (!alert.hasAttribute('role')) {
            alert.setAttribute('role', alert.classList.contains('alert-danger') ? 'alert' : 'status');
        }
    });
    document.querySelectorAll('.main-shell input:not([type="hidden"]), .main-shell select, .main-shell textarea').forEach((field, index) => {
        if (field.labels && field.labels.length) return;
        const group = field.closest('.mb-3, .form-group, .support-create-field, .checkout-field, .product-form-size-field');
        const label = group && group.querySelector('label:not([for])');
        if (!label || label.contains(field)) return;
        const controls = group.querySelectorAll('input:not([type="hidden"]), select, textarea');
        if (controls.length !== 1) return;
        if (!field.id) field.id = `mc-field-${index}`;
        label.htmlFor = field.id;
    });
    document.querySelectorAll('.main-shell .table-responsive').forEach((region, index) => {
        const table = region.querySelector('table');
        if (!table) return;
        const hint = document.createElement('p');
        hint.className = 'mc-table-hint';
        hint.id = `mc-table-hint-${index}`;
        hint.textContent = 'Faites défiler horizontalement pour voir toutes les colonnes.';
        const updateTable = () => {
            const overflows = region.scrollWidth > region.clientWidth + 1;
            hint.hidden = !overflows;
            if (overflows) {
                region.setAttribute('tabindex', '0');
                region.setAttribute('role', 'region');
                region.setAttribute('aria-label', 'Tableau défilant');
                region.setAttribute('aria-describedby', hint.id);
            } else {
                region.removeAttribute('tabindex');
                region.removeAttribute('role');
                region.removeAttribute('aria-label');
                region.removeAttribute('aria-describedby');
            }
        };
        region.insertAdjacentElement('afterend', hint);
        updateTable();
        if ('ResizeObserver' in window) new ResizeObserver(updateTable).observe(region);
    });
    document.querySelectorAll('[role="tablist"]').forEach((tablist) => {
        const tabs = Array.from(tablist.querySelectorAll('[role="tab"]'));
        const syncTabs = () => tabs.forEach(tab => {
            tab.tabIndex = tab.getAttribute('aria-selected') === 'true' ? 0 : -1;
        });
        syncTabs();
        tabs.forEach((tab, index) => {
            tab.addEventListener('click', () => queueMicrotask(syncTabs));
            tab.addEventListener('keydown', (event) => {
                if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key)) return;
                event.preventDefault();
                const next = event.key === 'Home' ? 0 : event.key === 'End' ? tabs.length - 1
                    : (index + (event.key === 'ArrowRight' ? 1 : -1) + tabs.length) % tabs.length;
                tabs[next].click();
                tabs[next].focus({ preventScroll: true });
            });
        });
    });

    if (isClientJourneyPage) {
        const clientPrefix = 'maison-cuir:client-journey:';
        const clientScrollKey = clientPrefix + 'scroll-y';
        const clientPathKey = clientPrefix + 'path';
        const shouldRestoreScroll = sessionStorage.getItem(clientPathKey) === window.location.pathname;
        const savedClientScroll = Number.parseInt(sessionStorage.getItem(clientScrollKey) || '', 10);
        const pageAlert = document.querySelector('.main-shell > .alert');
        const feedbackTarget = document.querySelector(
            '.product-details-info-panel, .cart-page, .checkout-page, .wishlist-page-shell, .mc-page, .cd-page, .products-shell'
        );

        if (pageAlert instanceof HTMLElement && feedbackTarget instanceof HTMLElement) {
            pageAlert.classList.add('client-inline-feedback');
            feedbackTarget.prepend(pageAlert);
        }

        document.querySelectorAll('form[method="post"]:not([data-wishlist-remove-form])').forEach((form) => {
            form.addEventListener('submit', (event) => {
                if (!(form instanceof HTMLFormElement) || !form.checkValidity()) {
                    return;
                }

                if (form.dataset.submitting === 'true') {
                    event.preventDefault();
                    return;
                }

                form.dataset.submitting = 'true';
                const button = form.querySelector('button[type="submit"]');

                if (document.body.matches('.page-panier.action-index, .page-wishlist.action-index')) {
                    sessionStorage.setItem(clientScrollKey, String(window.scrollY));
                    sessionStorage.setItem(clientPathKey, window.location.pathname);
                } else {
                    sessionStorage.removeItem(clientScrollKey);
                    sessionStorage.removeItem(clientPathKey);
                }

                if (button instanceof HTMLButtonElement) {
                    button.disabled = true;
                    button.classList.add('is-loading');
                    button.setAttribute('aria-busy', 'true');
                    const icon = button.querySelector('i');
                    if (icon instanceof HTMLElement) {
                        icon.className = 'bi bi-arrow-repeat';
                    }
                }
            });
        });

        if (shouldRestoreScroll && Number.isFinite(savedClientScroll)) {
            afterPageReady(() => {
                window.scrollTo({ top: Math.max(0, savedClientScroll), left: 0, behavior: 'instant' });
            });
        }

        sessionStorage.removeItem(clientScrollKey);
        sessionStorage.removeItem(clientPathKey);

        window.addEventListener('pageshow', () => {
            document.querySelectorAll('form[data-submitting="true"]').forEach((form) => {
                delete form.dataset.submitting;
                const button = form.querySelector('button[type="submit"]');
                if (button instanceof HTMLButtonElement) {
                    button.disabled = false;
                    button.classList.remove('is-loading');
                    button.removeAttribute('aria-busy');
                }
            });
        });
    }
    if (!(dashboard instanceof HTMLElement)) {
        return;
    }

    const storagePrefix = 'maison-cuir:courier-dashboard:';
    const scrollKey = storagePrefix + 'scroll-y';
    const orderKey = storagePrefix + 'order-id';

    const restoreActionContext = () => {
        const savedOrderId = sessionStorage.getItem(orderKey);
        const savedScroll = Number.parseInt(sessionStorage.getItem(scrollKey) || '', 10);
        const feedback = document.querySelector('.main-shell > .alert');

        if (savedOrderId && feedback instanceof HTMLElement) {
            const escapedId = window.CSS && typeof window.CSS.escape === 'function'
                ? window.CSS.escape(savedOrderId)
                : savedOrderId.replace(/[^a-zA-Z0-9_-]/g, '');
            const card = dashboard.querySelector(`[data-order-id="${escapedId}"]`);
            const actionArea = card instanceof HTMLElement
                ? card.querySelector('.courier-card-actions')
                : null;

            if (actionArea instanceof HTMLElement) {
                actionArea.prepend(feedback);
            }
        }

        afterPageReady(() => {
            if (Number.isFinite(savedScroll)) {
                window.scrollTo({ top: Math.max(0, savedScroll), left: 0, behavior: 'instant' });
            }
            sessionStorage.removeItem(scrollKey);
            sessionStorage.removeItem(orderKey);
        });
    };

    if ('scrollRestoration' in history) {
        history.scrollRestoration = 'manual';
    }

    dashboard.querySelectorAll('form[method="post"]').forEach((form) => {
        form.addEventListener('submit', (event) => {
            if (!(form instanceof HTMLFormElement) || !form.checkValidity()) {
                return;
            }

            if (form.dataset.submitting === 'true') {
                event.preventDefault();
                return;
            }

            form.dataset.submitting = 'true';
            const card = form.closest('[data-order-id]');
            const submitButton = form.querySelector('button[type="submit"]');

            sessionStorage.setItem(scrollKey, String(window.scrollY));
            if (card instanceof HTMLElement && card.dataset.orderId) {
                sessionStorage.setItem(orderKey, card.dataset.orderId);
            }

            if (submitButton instanceof HTMLButtonElement) {
                submitButton.disabled = true;
                submitButton.classList.add('is-loading');
                submitButton.setAttribute('aria-busy', 'true');
                const icon = submitButton.querySelector('i');
                if (icon instanceof HTMLElement) {
                    icon.className = 'bi bi-arrow-repeat';
                }
            }
        });
    });

    window.addEventListener('pageshow', () => {
        dashboard.querySelectorAll('form[data-submitting="true"]').forEach((form) => {
            delete form.dataset.submitting;
            const submitButton = form.querySelector('button[type="submit"]');
            if (submitButton instanceof HTMLButtonElement) {
                submitButton.disabled = false;
                submitButton.classList.remove('is-loading');
                submitButton.removeAttribute('aria-busy');
            }
        });
    });

    restoreActionContext();
})();
