/**
 * UMBFY Starter Kit forms (contact forms and newsletter signups) — progressive enhancement.
 * Without JavaScript the form posts normally and the page shows the result after a redirect.
 * With JavaScript: inline validation messages, no page reload, accessible status updates.
 *
 * Campaign attribution: utm_* / click ids from the landing URL are sent with each submission. They are
 * remembered across pages (sessionStorage) only once the visitor accepted analytics or marketing
 * cookies; without consent only the current page's URL is used.
 * A successful submission dispatches "umbfy:conversion" ({ type: "contact" | "newsletter" }), then opens the
 * form's Thank-you Page when it has one.
 * Messages come from the form's data-msg-* attributes (the site's translations, 0.90), else English.
 */
(() => {
  const ATTRIBUTION_KEYS = ["utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content", "gclid", "fbclid", "msclkid"];
  const STORAGE_KEY = "umbfy_attribution";

  const fromUrl = () => {
    const params = new URLSearchParams(location.search);
    const found = {};
    ATTRIBUTION_KEYS.forEach((key) => {
      const value = params.get(key);
      if (value) found[key] = value.slice(0, 500);
    });
    if (!Object.keys(found).length) return null;
    found.landing_page = location.pathname.slice(0, 500);
    try {
      if (document.referrer && new URL(document.referrer).host !== location.host) found.referrer = document.referrer.slice(0, 500);
    } catch { /* invalid referrer */ }
    return found;
  };

  const consented = () => {
    const state = window.umbfyConsent && window.umbfyConsent.get();
    return !!(state && (state.analytics || state.marketing));
  };

  const current = fromUrl();
  const remember = () => {
    if (!current || !consented()) return;
    try {
      // First touch wins for the session.
      if (!sessionStorage.getItem(STORAGE_KEY)) sessionStorage.setItem(STORAGE_KEY, JSON.stringify(current));
    } catch { /* storage blocked */ }
  };
  remember();
  window.addEventListener("umbfy:consent", remember);

  const attribution = () => {
    if (consented()) {
      try {
        const stored = JSON.parse(sessionStorage.getItem(STORAGE_KEY) || "null");
        if (stored) return stored;
      } catch { /* storage blocked */ }
    }
    return current || {};
  };

  const forms = document.querySelectorAll("form[data-umbfy-contact-form], form[data-umbfy-newsletter]");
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

  const DEFAULT_MESSAGES = {
    required: "This field is required.",
    email: "Please enter a valid email address.",
    long: "This is too long.",
    tick: "Please tick the box to continue.",
    choose: "Please choose a topic.",
    error: "Sorry, something went wrong. Please try again.",
    network: "Network error — please check your connection and try again.",
  };
  const msg = (form, key) => form.getAttribute("data-msg-" + key) || DEFAULT_MESSAGES[key];

  const validate = (form) => {
    let firstInvalid = null;
    form.querySelectorAll("input[required], textarea[required], select[required], input[type=email]").forEach((field) => {
      if (field.closest(".umbfy-hp")) return;
      let message = "";
      if (field.validity.valueMissing) {
        message = field.type === "checkbox" ? msg(form, "tick") : field.tagName === "SELECT" ? msg(form, "choose") : msg(form, "required");
      } else if (field.validity.typeMismatch) {
        message = msg(form, "email");
      } else if (field.validity.tooLong) {
        message = msg(form, "long");
      }
      setError(form, field.name, message);
      if (message && !firstInvalid) firstInvalid = field;
    });
    if (firstInvalid) firstInvalid.focus();
    return !firstInvalid;
  };

  forms.forEach((form) => {
    form.noValidate = true;
    const isNewsletter = form.hasAttribute("data-umbfy-newsletter");
    const base = isNewsletter ? "umbfy-newsletter__status" : "umbfy-contact-form__status";
    const status = form.parentElement.querySelector("." + base);
    const button = form.querySelector("button[type=submit]");

    const showStatus = (kind, text) => {
      if (!status) return;
      status.hidden = false;
      status.className = base + " " + base + "--" + kind;
      status.textContent = text;
    };

    form.addEventListener("submit", async (event) => {
      event.preventDefault();
      clearErrors(form);
      if (!validate(form)) return;
      if (button) { button.disabled = true; button.setAttribute("aria-busy", "true"); }
      const body = new FormData(form);
      Object.entries(attribution()).forEach(([key, value]) => body.set("_" + key, value));
      try {
        const response = await fetch(form.action, {
          method: "POST",
          body,
          headers: { Accept: "application/json" },
          credentials: "same-origin",
        });
        const data = await response.json().catch(() => ({}));
        if (response.ok && data.ok) {
          showStatus("success", data.message || form.dataset.success || "Thank you.");
          form.remove();
          if (status) status.focus?.();
          window.dispatchEvent(new CustomEvent("umbfy:conversion", { detail: { type: isNewsletter ? "newsletter" : "contact" } }));
          // Thank-you Page: only a local path or an http(s) address from the server.
          if (typeof data.redirect === "string" && /^(\/(?!\/)|https?:\/\/)/.test(data.redirect)) location.assign(data.redirect);
          return;
        }
        if (data.errors) {
          Object.entries(data.errors).forEach(([name, message]) => setError(form, name, message));
          const first = form.querySelector("[aria-invalid=true]");
          if (first) first.focus();
        } else {
          showStatus("error", data.message || msg(form, "error"));
        }
      } catch {
        showStatus("error", msg(form, "network"));
      } finally {
        if (button && form.isConnected) { button.disabled = false; button.removeAttribute("aria-busy"); }
      }
    });
  });
})();
