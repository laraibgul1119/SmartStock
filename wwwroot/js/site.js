// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Ask before running any form that opts in with data-confirm.
document.addEventListener("submit", function (event) {
    const form = event.target.closest("form[data-confirm]");
    if (!form) {
        return;
    }

    const message = form.dataset.confirm || "Are you sure?";
    if (!window.confirm(message)) {
        event.preventDefault();
    }
});

// Dismiss flash messages after a short pause so the page settles.
document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll(".flash-alert").forEach(function (alert) {
        window.setTimeout(function () {
            if (alert && window.bootstrap) {
                const instance = window.bootstrap.Alert.getOrCreateInstance(alert);
                instance.close();
            }
        }, 6000);
    });
});
