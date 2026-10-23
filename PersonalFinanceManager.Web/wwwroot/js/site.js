// Navbar behaviour (D-78). Menus are <details> elements, so they open and close
// without JavaScript; this file only adds the extras.

// Burger button (small screens): show or hide the links and the login area
document.querySelectorAll('[data-burger]').forEach(function (button) {
    button.addEventListener('click', function () {
        var header = button.closest('.site-header');
        var open = header.classList.toggle('nav-open');
        button.setAttribute('aria-expanded', open ? 'true' : 'false');
        button.setAttribute('aria-label', open ? 'Close menu' : 'Open menu');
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
