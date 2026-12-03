// Live countdown for unpaid order payment deadlines ([data-payment-deadline-utc]).
(function () {
    "use strict";

    function formatRemaining(totalSeconds) {
        const clamped = Math.max(0, Math.floor(totalSeconds));
        const hours = Math.floor(clamped / 3600);
        const minutes = Math.floor((clamped % 3600) / 60);
        const seconds = clamped % 60;
        const mm = String(minutes).padStart(2, "0");
        const ss = String(seconds).padStart(2, "0");

        if (hours > 0) {
            return String(hours).padStart(2, "0") + ":" + mm + ":" + ss;
        }
        return mm + ":" + ss;
    }

    function disableActionElement(el) {
        if (!el) {
            return;
        }
        const tag = el.tagName ? el.tagName.toUpperCase() : "";
        if (tag === "BUTTON" || tag === "INPUT" || tag === "SELECT" || tag === "TEXTAREA") {
            el.disabled = true;
        } else {
            el.setAttribute("aria-disabled", "true");
            el.classList.add("disabled");
            el.tabIndex = -1;
            el.style.pointerEvents = "none";
            el.style.opacity = "0.5";
        }
    }

    function markContainerExpired(container) {
        container.classList.remove("alert-info", "alert-warning");
        container.classList.add("alert-danger");

        const selector = container.dataset.paymentActions;
        if (selector) {
            document.querySelectorAll(selector).forEach(disableActionElement);
        }
    }

    function initPaymentCountdowns() {
        const containers = Array.from(document.querySelectorAll("[data-payment-deadline-utc]"));
        if (containers.length === 0) {
            return;
        }

        const entries = containers
            .map(function (container) {
                const rawDeadline = container.dataset.paymentDeadlineUtc;
                const deadlineMs = rawDeadline ? Date.parse(rawDeadline) : NaN;
                const textEl = container.querySelector("[data-countdown-text]");
                if (!Number.isFinite(deadlineMs) || !textEl) {
                    return null;
                }
                return {
                    container: container,
                    deadlineMs: deadlineMs,
                    textEl: textEl,
                    expired: false
                };
            })
            .filter(Boolean);

        if (entries.length === 0) {
            return;
        }

        let intervalId = null;

        function tick() {
            const nowMs = Date.now();
            let hasActive = false;

            entries.forEach(function (entry) {
                const remainingSeconds = Math.floor((entry.deadlineMs - nowMs) / 1000);
                if (remainingSeconds <= 0) {
                    entry.textEl.textContent = "Đã hết hạn thanh toán";
                    if (!entry.expired) {
                        entry.expired = true;
                        markContainerExpired(entry.container);
                    }
                    return;
                }

                hasActive = true;
                entry.textEl.textContent = formatRemaining(remainingSeconds);
            });

            if (!hasActive && intervalId !== null) {
                window.clearInterval(intervalId);
                intervalId = null;
            }
        }

        tick();
        if (entries.some(function (entry) { return !entry.expired; })) {
            intervalId = window.setInterval(tick, 1000);
        }
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", initPaymentCountdowns);
    } else {
        initPaymentCountdowns();
    }
})();
