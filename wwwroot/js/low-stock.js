document.addEventListener("DOMContentLoaded", () => {
    const container = document.querySelector("[data-low-stock-list]");

    if (!container) {
        return;
    }

    const endpoint = container.dataset.lowStockEndpoint;

    if (!endpoint) {
        return;
    }

    function render(products) {
        if (products.length === 0) {
            container.innerHTML =
                "<p class=\"text-success\">No low-stock products found.</p>";

            return;
        }

        const list = document.createElement("ul");
        list.className = "list-group";

        products.forEach(product => {
            const item = document.createElement("li");
            item.className =
                "list-group-item d-flex justify-content-between align-items-center";

            const status = product.isOutOfStock
                ? "Out of stock"
                : `${product.stockQuantity} remaining`;

            item.innerHTML = `
                <span>
                    <strong>${escapeHtml(product.name)}</strong>
                    <small class="d-block text-muted">
                        SKU: ${escapeHtml(product.sku)}
                    </small>
                </span>
                <span class="badge ${product.isOutOfStock ? "bg-danger" : "bg-warning text-dark"}">
                    ${status}
                </span>`;

            list.appendChild(item);
        });

        container.replaceChildren(list);
    }

    function load() {
        fetch(endpoint, {
            method: "GET",
            headers: {
                "Accept": "application/json"
            },
            credentials: "same-origin"
        })
            .then(response => {
                if (!response.ok) {
                    throw new Error("Unable to load stock information.");
                }

                return response.json();
            })
            .then(render)
            .catch(() => {
                container.innerHTML =
                    "<p class=\"text-danger\">Stock information could not be loaded.</p>";
            });
    }

    container.innerHTML = "<p class=\"text-muted\">Loading stock information...</p>";
    load();

    // Refresh in place whenever the SignalR hub broadcasts new stock levels.
    window.addEventListener("smartstock:stock-updated", load);
});

function escapeHtml(value) {
    const element = document.createElement("div");
    element.textContent = value ?? "";
    return element.innerHTML;
}
