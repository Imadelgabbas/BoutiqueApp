(function () {
    const toggleSelector = '[data-password-visibility-toggle]';

    const setPasswordVisibility = (input, button, isVisible) => {
        input.type = isVisible ? 'text' : 'password';
        button.setAttribute('aria-pressed', isVisible ? 'true' : 'false');
        button.setAttribute('aria-label', isVisible ? 'Masquer le mot de passe' : 'Afficher le mot de passe');
        button.title = isVisible ? 'Masquer le mot de passe' : 'Afficher le mot de passe';

        const icon = button.querySelector('i');
        if (icon) {
            icon.classList.toggle('bi-eye', !isVisible);
            icon.classList.toggle('bi-eye-slash', isVisible);
        }
    };

    const findPasswordInput = (button) => {
        const controlledId = button.getAttribute('aria-controls');
        if (controlledId) {
            const controlledInput = document.getElementById(controlledId);
            if (controlledInput instanceof HTMLInputElement) {
                return controlledInput;
            }
        }

        const field = button.closest('.mc-password-field');
        return field ? field.querySelector('input') : null;
    };

    const initializePasswordToggles = () => {
        document.querySelectorAll(toggleSelector).forEach((button) => {
            const input = findPasswordInput(button);
            if (!(button instanceof HTMLButtonElement) || !(input instanceof HTMLInputElement)) {
                return;
            }

            setPasswordVisibility(input, button, input.type === 'text');
        });
    };

    document.addEventListener('click', (event) => {
        const target = event.target instanceof Element
            ? event.target.closest(toggleSelector)
            : null;

        if (!(target instanceof HTMLButtonElement)) {
            return;
        }

        const input = findPasswordInput(target);
        if (!(input instanceof HTMLInputElement)) {
            return;
        }

        const selectionStart = input.selectionStart;
        const selectionEnd = input.selectionEnd;
        const shouldShowPassword = input.type === 'password';

        setPasswordVisibility(input, target, shouldShowPassword);
        input.focus({ preventScroll: true });

        if (selectionStart !== null && selectionEnd !== null) {
            input.setSelectionRange(selectionStart, selectionEnd);
        }
    });

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', initializePasswordToggles);
    } else {
        initializePasswordToggles();
    }
})();
