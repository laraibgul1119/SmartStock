// Session-backed quick-sale cart.
// Every add/update/remove posts to the Cashier controller, which re-renders the
// CartSummary view component; this script swaps that markup into the page.
document.addEventListener("DOMContentLoaded", function () {
    const panelHost = document.querySelector("[data-cart-panel]");

    if (!panelHost) {
        return;
    }

    function getAntiforgeryToken() {
        const input = document.querySelector("[data-antiforgery] input[name='__RequestVerificationToken']");
        return input ? input.value : "";
    }

    function showError(message) {
        const panel = panelHost.querySelector(".panel") || panelHost;
        let box = panel.querySelector("[data-cart-error]");

        if (!box) {
            box = document.createElement("p");
            box.className = "cart-error";
            box.setAttribute("data-cart-error", "");
            panel.prepend(box);
        }

        box.textContent = message;
    }

    function flashPanel() {
        const panel = panelHost.querySelector(".panel");
        if (!panel) {
            return;
        }

        panel.classList.remove("cart-flash");
        // Force a reflow so the animation can replay on the next update.
        void panel.offsetWidth;
        panel.classList.add("cart-flash");
    }

    async function postForCart(url, formData, trigger) {
        if (trigger) {
            trigger.disabled = true;
        }

        try {
            const response = await fetch(url, {
                method: "POST",
                body: formData,
                credentials: "same-origin",
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });

            if (response.redirected) {
                window.location.reload();
                return;
            }

            if (!response.ok) {
                const text = await response.text();
                showError(text || "The cart could not be updated. Please try again.");
                return;
            }

            panelHost.innerHTML = await response.text();
            flashPanel();
            document.dispatchEvent(new CustomEvent("smartstock:cart-updated"));
        } catch {
            showError("The cart could not be updated. Check your connection and try again.");
        } finally {
            if (trigger) {
                trigger.disabled = false;
            }
        }
    }

    document.addEventListener("click", function (event) {
        const button = event.target.closest("[data-add-to-cart]");

        if (!button || button.disabled) {
            return;
        }

        event.preventDefault();

        const data = new FormData();
        data.append("productId", button.dataset.addToCart);
        data.append("quantity", "1");

        const token = getAntiforgeryToken();
        if (token) {
            data.append("__RequestVerificationToken", token);
        }

        postForCart(button.dataset.addUrl, data, button);
    });

    document.addEventListener("submit", function (event) {
        const form = event.target.closest("form[data-cart-form]");

        if (!form) {
            return;
        }

        event.preventDefault();
        postForCart(form.action, new FormData(form), form.querySelector("button[type='submit']"));
    });
});
