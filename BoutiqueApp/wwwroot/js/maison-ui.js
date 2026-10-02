(function () {
    'use strict';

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

        window.requestAnimationFrame(() => {
            if (Number.isFinite(savedNotificationScroll)) {
                window.scrollTo({ top: Math.max(0, savedNotificationScroll), left: 0, behavior: 'auto' });
            } else if (savedNotificationId) {
                const escapedId = window.CSS && typeof window.CSS.escape === 'function'
                    ? window.CSS.escape(savedNotificationId)
                    : savedNotificationId.replace(/[^a-zA-Z0-9_-]/g, '');
                const item = notificationsPage.querySelector(`[data-notification-id="${escapedId}"]`);
                if (item instanceof HTMLElement) {
                    item.scrollIntoView({ block: 'center', behavior: 'auto' });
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

    const isClientJourneyPage = document.body.matches(
        'body.page-produits, body.page-wishlist, body.page-panier, body.page-commandes:not(.maison-cuir-admin-shell)'
    );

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
            window.requestAnimationFrame(() => {
                window.scrollTo({ top: Math.max(0, savedClientScroll), left: 0, behavior: 'auto' });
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

        window.requestAnimationFrame(() => {
            if (Number.isFinite(savedScroll)) {
                window.scrollTo({ top: Math.max(0, savedScroll), left: 0, behavior: 'auto' });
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
