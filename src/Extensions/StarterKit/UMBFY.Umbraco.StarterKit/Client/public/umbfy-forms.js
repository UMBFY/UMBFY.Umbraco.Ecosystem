/**
 * UMBFY Starter Kit contact forms — progressive enhancement.
 * Without JavaScript the form posts normally and the page shows the result after a redirect.
 * With JavaScript: inline validation messages, no page reload, accessible status updates.
 */
(() => {
  const forms = document.querySelectorAll("form[data-umbfy-contact-form]");
  if (!forms.length) return;

  const errorFor = (field) => field && document.getElementById(field.getAttribute("aria-describedby") || "");

  const setError = (form, name, message) => {
    const field = form.elements.namedItem(name);
    if (!(field instanceof HTMLElement)) return;
    const slot = errorFor(field);
    if (message) {
      field.setAttribute("aria-invalid", "true");
      if (slot) { slot.textContent = message; slot.hidden = false; }
    } else {
      field.removeAttribute("aria-invalid");
      if (slot) { slot.textContent = ""; slot.hidden = true; }
    }
  };

  const clearErrors = (form) => {
    form.querySelectorAll("[aria-invalid]").forEach((el) => el.removeAttribute("aria-invalid"));
    form.querySelectorAll(".umbfy-field__error").forEach((el) => { el.textContent = ""; el.hidden = true; });
  };

  const validate = (form) => {
    let firstInvalid = null;
    form.querySelectorAll("input[required], textarea[required], input[type=email]").forEach((field) => {
      if (field.closest(".umbfy-hp")) return;
      let message = "";
      if (field.validity.valueMissing) {
        message = field.type === "checkbox" ? "Please tick the box to continue." : "This field is required.";
      } else if (field.validity.typeMismatch) {
        message = "Please enter a valid email address.";
      } else if (field.validity.tooLong) {
        message = "This is too long.";
      }
      setError(form, field.name, message);
      if (message && !firstInvalid) firstInvalid = field;
    });
    if (firstInvalid) firstInvalid.focus();
    return !firstInvalid;
  };

  forms.forEach((form) => {
    form.noValidate = true;
    const status = form.parentElement.querySelector(".umbfy-contact-form__status");
    const button = form.querySelector("button[type=submit]");

    const showStatus = (kind, text) => {
      if (!status) return;
      status.hidden = false;
      status.className = "umbfy-contact-form__status umbfy-contact-form__status--" + kind;
      status.textContent = text;
    };

    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      clearErrors(form);
      if (!validate(form)) return;
      if (button) { button.disabled = true; button.setAttribute("aria-busy", "true"); }
      try {
        const response = await fetch(form.action, {
          method: "POST",
          body: new FormData(form),
          headers: { Accept: "application/json" },
          credentials: "same-origin",
        });
        const data = await response.json().catch(() => ({}));
        if (response.ok && data.ok) {
          showStatus("success", data.message || form.dataset.success || "Thank you.");
          form.remove();
          if (status) status.focus?.();
          return;
        }
        if (data.errors) {
          Object.entries(data.errors).forEach(([name, message]) => setError(form, name, message));
          const first = form.querySelector("[aria-invalid=true]");
          if (first) first.focus();
        } else {
          showStatus("error", data.message || "Sorry, something went wrong. Please try again.");
        }
      } catch {
        showStatus("error", "Network error — please check your connection and try again.");
      } finally {
        if (button && form.isConnected) { button.disabled = false; button.removeAttribute("aria-busy"); }
      }
    });
  });
})();
