// Live stock alerts over SignalR.
// The connection is opened once per dashboard page; the server pushes a
// snapshot after every recorded sale (and on connect).
document.addEventListener("DOMContentLoaded", function () {
    const hubUrl = document.body.dataset.stockHubUrl;

    if (!hubUrl || !window.signalR) {
        return;
    }

    const connection = new signalR.HubConnectionBuilder()
        .withUrl(hubUrl)
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    function escapeHtml(value) {
        const element = document.createElement("div");
        element.textContent = value ?? "";
        return element.innerHTML;
    }

    function value(source, camel, pascal, fallback) {
        if (source[camel] !== undefined && source[camel] !== null) return source[camel];
        if (source[pascal] !== undefined && source[pascal] !== null) return source[pascal];
        return fallback;
    }

    function renderItems(container, items) {
        if (!items.length) {
            container.innerHTML =
                '<p class="stock-bell-empty">Every product is above its reorder level.</p>';
            return;
        }

        container.innerHTML = items.map(function (item) {
            const name = value(item, "name", "Name", "");
            const sku = value(item, "sku", "Sku", "");
            const stock = value(item, "stockQuantity", "StockQuantity", 0);
            const outOfStock = value(item, "isOutOfStock", "IsOutOfStock", false);

            const badge = outOfStock
                ? '<span class="badge-stamp badge-out">Out</span>'
                : '<span class="badge-stamp badge-low">Low</span>';

            return '<div class="stock-bell-item">' +
                '<span class="stock-bell-item-main">' +
                    '<span class="cell-strong">' + escapeHtml(name) + '</span>' +
                    '<span class="cell-sub">' + escapeHtml(sku) + ' · ' + stock + ' left</span>' +
                '</span>' + badge +
                '</div>';
        }).join("");
    }

    function applySummary(summary) {
        if (!summary) {
            return;
        }

        const total = value(summary, "totalAlerts", "TotalAlerts", 0);
        const low = value(summary, "lowStockCount", "LowStockCount", 0);
        const out = value(summary, "outOfStockCount", "OutOfStockCount", 0);
        const items = value(summary, "items", "Items", []);

        document.querySelectorAll("[data-stock-alert-count]").forEach(function (badge) {
            badge.textContent = total;
            badge.classList.toggle("is-zero", total === 0);
        });

        document.querySelectorAll("[data-stock-bell] .stock-bell-btn").forEach(function (button) {
            button.classList.toggle("has-alerts", total > 0);
        });

        document.querySelectorAll("[data-stock-alert-summary]").forEach(function (element) {
            element.textContent = low + " low · " + out + " out";
        });

        document.querySelectorAll("[data-stock-alert-items]").forEach(function (container) {
            renderItems(container, items);
        });

        // Let other page widgets (e.g. the admin low-stock panel) react too.
        window.dispatchEvent(new CustomEvent("smartstock:stock-updated", { detail: summary }));
    }

    connection.on("stockAlertsUpdated", applySummary);

    connection.onreconnected(function () {
        connection.invoke("GetSnapshot").then(applySummary).catch(function () { });
    });

    connection.start().catch(function () {
        // The dashboard still renders the server-side snapshot if the hub is unreachable.
    });
});
