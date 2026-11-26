// Navbar behaviour (D-78). Menus are <details> elements, so they open and close
// without JavaScript; this file only adds the extras.

// Burger button (small screens): show or hide the links and the login area
document.querySelectorAll('[data-burger]').forEach(function (button) {
    button.addEventListener('click', function () {
        var header = button.closest('.site-header');
        var open = header.classList.toggle('nav-open');
        button.setAttribute('aria-expanded', open ? 'true' : 'false');
        // The labels come from the page, in its language (D-91)
        button.setAttribute('aria-label', open ? button.dataset.labelClose : button.dataset.labelOpen);
    });
});

// The ✕ button inside the Manage menu
document.querySelectorAll('[data-close-menu]').forEach(function (button) {
    button.addEventListener('click', function () {
        button.closest('details').removeAttribute('open');
    });
});

// Close open menus on Escape or on a click outside them
function closeMenus(except) {
    document.querySelectorAll('.site-header details[open]').forEach(function (menu) {
        if (menu !== except) menu.removeAttribute('open');
    });
}
document.addEventListener('click', function (e) {
    closeMenus(e.target.closest('.site-header details'));
});
document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape') closeMenus(null);
});

// Filter forms (Transactions): apply a filter as soon as it changes, and leave empty
// filters out of the address, so it reads /Transactions?Type=Expense instead of ?From=&To=&…&Type=Expense
document.querySelectorAll('form[data-autosubmit]').forEach(function (form) {
    form.addEventListener('change', function () {
        form.querySelectorAll('input, select').forEach(function (field) {
            if (field.value === '' && (field.type !== 'radio' || field.checked)) field.disabled = true;
        });
        form.submit();
    });
});
// Coming back with the browser's Back button can restore the page with those fields still disabled
window.addEventListener('pageshow', function () {
    document.querySelectorAll('form[data-autosubmit] :disabled').forEach(function (field) {
        field.disabled = false;
    });
});
