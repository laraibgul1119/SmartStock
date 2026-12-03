// Dynamic purchase lines: add/remove product rows, auto-fill cost, live totals.
document.addEventListener("DOMContentLoaded", function () {
    const form = document.querySelector("[data-purchase-form]");
    if (!form) {
        return;
    }

    const lines = form.querySelector("[data-purchase-lines]");
    const template = document.getElementById("purchaseLineTemplate");
    const totalOut = form.querySelector("[data-purchase-total]");

    function money(value) {
        return (Number.isFinite(value) ? value : 0).toLocaleString(undefined, {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    }

    function renumber() {
        const rows = Array.from(lines.querySelectorAll("[data-purchase-row]"));
        rows.forEach(function (row, index) {
            row.querySelectorAll("[name^='Items[']").forEach(function (input) {
                input.name = input.name.replace(/Items\[[^\]]*\]/, "Items[" + index + "]");
            });
        });
    }

    function selectedOption(row) {
        const select = row.querySelector("[data-product-select]");
        return select && select.selectedIndex >= 0 ? select.options[select.selectedIndex] : null;
    }

    function refreshStock(row) {
        const option = selectedOption(row);
        const stockOut = row.querySelector("[data-current-stock]");
        const unitOut = row.querySelector("[data-current-unit]");

        if (!option || !option.value) {
            if (stockOut) stockOut.textContent = "—";
            if (unitOut) unitOut.textContent = "";
            return;
        }

        if (stockOut) stockOut.textContent = option.dataset.stock ?? "—";
        if (unitOut) unitOut.textContent = option.dataset.unit ?? "";
    }

    function updateRow(row) {
        const qty = parseFloat(row.querySelector("[data-qty]")?.value) || 0;
        const cost = parseFloat(row.querySelector("[data-cost]")?.value) || 0;
        const lineTotal = row.querySelector("[data-line-total]");

        if (lineTotal) {
            lineTotal.textContent = money(qty * cost);
        }

        updateTotal();
    }

    function updateTotal() {
        let total = 0;

        lines.querySelectorAll("[data-purchase-row]").forEach(function (row) {
            const qty = parseFloat(row.querySelector("[data-qty]")?.value) || 0;
            const cost = parseFloat(row.querySelector("[data-cost]")?.value) || 0;
            total += qty * cost;
        });

        if (totalOut) {
            totalOut.textContent = money(total);
        }
    }

    function applyProduct(row) {
        const option = selectedOption(row);
        const costInput = row.querySelector("[data-cost]");

        refreshStock(row);

        if (option && option.value && costInput && option.dataset.cost) {
            costInput.value = Number(option.dataset.cost).toFixed(2);
        }

        updateRow(row);
    }

    form.addEventListener("change", function (event) {
        const row = event.target.closest("[data-purchase-row]");
        if (!row) {
            return;
        }

        if (event.target.matches("[data-product-select]")) {
            applyProduct(row);
        } else {
            updateRow(row);
        }
    });

    form.addEventListener("input", function (event) {
        const row = event.target.closest("[data-purchase-row]");
        if (row) {
            updateRow(row);
        }
    });

    form.addEventListener("click", function (event) {
        if (event.target.closest("[data-add-line]")) {
            if (!template) {
                return;
            }

            const fragment = template.content.cloneNode(true);
            lines.appendChild(fragment);
            renumber();
            const rows = lines.querySelectorAll("[data-purchase-row]");
            rows[rows.length - 1]?.querySelector("[data-product-select]")?.focus();
            updateTotal();
            return;
        }

        const removeButton = event.target.closest("[data-remove-line]");
        if (!removeButton) {
            return;
        }

        const row = removeButton.closest("[data-purchase-row]");
        const rows = lines.querySelectorAll("[data-purchase-row]");

        if (!row) {
            return;
        }

        if (rows.length === 1) {
            row.querySelectorAll("input").forEach(function (input) {
                input.value = input.matches("[data-qty]") ? "1" : "0.00";
            });
            const select = row.querySelector("[data-product-select]");
            if (select) select.value = "";
            refreshStock(row);
            updateRow(row);
            return;
        }

        row.remove();
        renumber();
        updateTotal();
    });

    renumber();
    lines.querySelectorAll("[data-purchase-row]").forEach(function (row) {
        refreshStock(row);
        updateRow(row);
    });
});
