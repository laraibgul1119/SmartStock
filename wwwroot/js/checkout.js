// Live invoice maths for the cashier quick-sale panel.
// The cart panel is re-rendered after every add/remove, so the listeners are
// delegated from the document and re-run after the "smartstock:cart-updated" event.
document.addEventListener("DOMContentLoaded", function () {
    function money(value) {
        return value.toLocaleString(undefined, {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        });
    }

    function round2(value) {
        return Math.round((value + Number.EPSILON) * 100) / 100;
    }

    function recalculate() {
        const form = document.querySelector("[data-checkout-form]");
        if (!form) {
            return;
        }

        const subtotal = parseFloat(form.dataset.cartSubtotal) || 0;
        const discountInput = form.querySelector("[data-checkout-discount]");
        const taxInput = form.querySelector("[data-checkout-tax]");
        const paymentInput = form.querySelector("[data-checkout-payment]");
        const tenderedInput = form.querySelector("[data-checkout-tendered]");

        const discount = Math.min(Math.max(parseFloat(discountInput?.value) || 0, 0), subtotal);
        const taxPercent = Math.min(Math.max(parseFloat(taxInput?.value) || 0, 0), 100);
        const taxable = subtotal - discount;
        const tax = round2(taxable * taxPercent / 100);
        const total = round2(taxable + tax);

        const discountValue = form.querySelector("[data-checkout-discount-value]");
        const taxValue = form.querySelector("[data-checkout-tax-value]");
        const totalValue = form.querySelector("[data-checkout-total]");
        const changeValue = form.querySelector("[data-checkout-change]");
        const changeRow = form.querySelector(".checkout-line-change");

        if (discountValue) discountValue.textContent = money(discount);
        if (taxValue) taxValue.textContent = money(tax);
        if (totalValue) totalValue.textContent = money(total);

        const isCard = paymentInput?.value === "Card";
        if (tenderedInput) {
            tenderedInput.disabled = isCard;
            tenderedInput.placeholder = isCard ? "Paid by card" : total.toFixed(2);
            tenderedInput.max = "1000000000";
        }

        if (changeRow) {
            changeRow.hidden = isCard;
        }

        if (changeValue && !isCard) {
            const received = parseFloat(tenderedInput?.value);
            const change = Number.isFinite(received) ? round2(received - total) : 0;
            changeValue.textContent = change > 0 ? money(change) : "0.00";
            changeValue.classList.toggle("is-short", change < 0);
        }
    }

    document.addEventListener("input", function (event) {
        if (event.target.closest("[data-checkout-form]")) {
            recalculate();
        }
    });

    document.addEventListener("change", function (event) {
        if (event.target.closest("[data-checkout-form]")) {
            recalculate();
        }
    });

    document.addEventListener("smartstock:cart-updated", recalculate);
    recalculate();
});
