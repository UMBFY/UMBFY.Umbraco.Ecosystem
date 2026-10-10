/**
 * UMBFY Starter Kit cookie consent and analytics.
 *
 * The server renders the same HTML for every visitor (so pages can be cached); this script reads the
 * visitor's decision from the "umbfy_consent" cookie and only then loads analytics.
 *
 * - Nothing that sets cookies loads before consent. Google uses Consent Mode v2 ("basic"): gtag/GTM
 *   are only requested after "Accept", with consent defaults set to denied first.
 * - Plausible is cookieless and loads without a banner.
 * - Your own scripts can wait for consent:
 *     <script type="text/plain" data-umbfy-consent="analytics" src="https://…"></script>
 *   or listen for the "umbfy:consent" event / call window.umbfyConsent.get().
 * - Any link to "#cookie-settings" (or element with data-umbfy-consent-open) reopens the banner.
 */
(() => {
  const configEl = document.getElementById("umbfy-consent-config");
  if (!configEl) return;
  let config;
  try { config = JSON.parse(configEl.textContent || "{}"); } catch { return; }

  const COOKIE = config.cookie || "umbfy_consent";
  const MAX_AGE = 60 * 60 * 24 * 180; // ~6 months, then ask again.
  const banner = document.getElementById("umbfy-consent");
  const choices = document.getElementById("umbfy-consent-choices");
  const loaded = new Set();
  let deferredActivated = false;

  const read = () => {
    const match = document.cookie.split("; ").find((c) => c.startsWith(COOKIE + "="));
    if (!match) return null;
    try {
      const value = JSON.parse(decodeURIComponent(match.slice(COOKIE.length + 1)));
      return value && value.v === config.v ? { analytics: !!value.analytics, marketing: !!value.marketing } : null;
    } catch { return null; }
  };

  const write = (state) => {
    const value = encodeURIComponent(JSON.stringify({ v: config.v, analytics: state.analytics, marketing: state.marketing, ts: Date.now() }));
    const secure = location.protocol === "https:" ? "; Secure" : "";
    document.cookie = `${COOKIE}=${value}; Max-Age=${MAX_AGE}; Path=/; SameSite=Lax${secure}`;
  };

  const inject = (src, attrs = {}) => {
    if (loaded.has(src)) return;
    loaded.add(src);
    const s = document.createElement("script");
    s.async = true;
    s.src = src;
    Object.entries(attrs).forEach(([k, v]) => s.setAttribute(k, v));
    document.head.appendChild(s);
  };

  const gtag = function () { window.dataLayer.push(arguments); };
  let googleStarted = false;
  const google = (state) => {
    window.dataLayer = window.dataLayer || [];
    window.gtag = window.gtag || gtag;
    const consent = {
      analytics_storage: state.analytics ? "granted" : "denied",
      ad_storage: state.marketing ? "granted" : "denied",
      ad_user_data: state.marketing ? "granted" : "denied",
      ad_personalization: state.marketing ? "granted" : "denied",
    };
    if (!googleStarted) {
      if (!state.analytics && !state.marketing) return; // Basic consent mode: no Google request at all.
      googleStarted = true;
      window.gtag("consent", "default", { analytics_storage: "denied", ad_storage: "denied", ad_user_data: "denied", ad_personalization: "denied" });
      window.gtag("consent", "update", consent);
      if (config.provider === "ga4") {
        window.gtag("js", new Date());
        window.gtag("config", config.id);
        inject("https://www.googletagmanager.com/gtag/js?id=" + encodeURIComponent(config.id));
      } else {
        window.dataLayer.push({ "gtm.start": Date.now(), event: "gtm.js" });
        inject("https://www.googletagmanager.com/gtm.js?id=" + encodeURIComponent(config.id));
      }
      return;
    }
    window.gtag("consent", "update", consent);
  };

  let matomoStarted = false;
  const matomo = (state) => {
    const paq = (window._paq = window._paq || []);
    if (!state.analytics) {
      if (matomoStarted) paq.push(["forgetConsentGiven"], ["optUserOut"]);
      return;
    }
    if (matomoStarted) { paq.push(["forgetUserOptOut"], ["setConsentGiven"]); return; }
    matomoStarted = true;
    paq.push(["trackPageView"], ["enableLinkTracking"], ["setTrackerUrl", config.host + "matomo.php"], ["setSiteId", config.id]);
    inject(config.host + "matomo.js");
  };

  const plausible = () => inject(config.host + "js/script.js", { "data-domain": config.id, defer: "" });

  // Scripts the site added as <script type="text/plain" data-umbfy-consent="analytics|marketing">.
  const activateDeferred = (state) => {
    document.querySelectorAll('script[type="text/plain"][data-umbfy-consent]').forEach((el) => {
      const category = el.getAttribute("data-umbfy-consent");
      if (!state[category]) return;
      const s = document.createElement("script");
      [...el.attributes].forEach((a) => { if (a.name !== "type" && a.name !== "data-umbfy-consent") s.setAttribute(a.name, a.value); });
      if (!el.src) s.textContent = el.textContent;
      el.replaceWith(s);
      deferredActivated = true;
    });
  };

  const apply = (state) => {
    switch (config.provider) {
      case "ga4":
      case "gtm": if (config.id) google(state); break;
      case "matomo": if (config.id && config.host) matomo(state); break;
    }
    activateDeferred(state);
    window.dispatchEvent(new CustomEvent("umbfy:consent", { detail: { ...state } }));
  };

  // Cookieless analytics needs no consent.
  if (config.provider === "plausible" && config.id && config.host) plausible();

  const setExpanded = (open) => {
    if (!choices) return;
    choices.hidden = !open;
    banner.querySelector('[data-umbfy-consent="customise"]')?.setAttribute("aria-expanded", String(open));
    banner.querySelector('[data-umbfy-consent="customise"]')?.toggleAttribute("hidden", open);
    banner.querySelector('[data-umbfy-consent="save"]')?.toggleAttribute("hidden", !open);
  };

  let returnFocus = null;
  const show = (focus) => {
    if (!banner) return;
    const current = read() || { analytics: false, marketing: false };
    if (choices) {
      choices.elements.namedItem("analytics").checked = current.analytics;
      choices.elements.namedItem("marketing").checked = current.marketing;
    }
    setExpanded(false);
    banner.hidden = false;
    document.documentElement.classList.add("umbfy-consent-open");
    if (focus) {
      returnFocus = document.activeElement;
      banner.querySelector("button")?.focus();
    }
  };

  const hide = () => {
    if (!banner) return;
    banner.hidden = true;
    document.documentElement.classList.remove("umbfy-consent-open");
    if (returnFocus instanceof HTMLElement) returnFocus.focus();
    returnFocus = null;
  };

  const decide = (state) => {
    const previous = read();
    write(state);
    hide();
    // Withdrawing consent after Google or Matomo already loaded: reload so nothing keeps running.
    const withdrawn = previous && ((previous.analytics && !state.analytics) || (previous.marketing && !state.marketing));
    if (withdrawn && (googleStarted || deferredActivated)) {
      location.reload();
      return;
    }
    apply(state);
  };

  if (banner) {
    banner.addEventListener("click", (event) => {
      const action = event.target instanceof Element && event.target.closest("[data-umbfy-consent]")?.getAttribute("data-umbfy-consent");
      switch (action) {
        case "accept": decide({ analytics: true, marketing: true }); break;
        case "reject": decide({ analytics: false, marketing: false }); break;
        case "customise": setExpanded(true); choices?.querySelector('input[name="analytics"]')?.focus(); break;
        case "save":
          decide({
            analytics: !!choices?.elements.namedItem("analytics").checked,
            marketing: !!choices?.elements.namedItem("marketing").checked,
          });
          break;
      }
    });
    choices?.addEventListener("submit", (e) => e.preventDefault());
    banner.addEventListener("keydown", (e) => {
      // Escape closes a reopened banner; a first-visit banner needs an explicit decision.
      if (e.key === "Escape" && read()) hide();
    });

    // Reopen from anywhere: links to #cookie-settings or [data-umbfy-consent-open].
    document.addEventListener("click", (event) => {
      const trigger = event.target instanceof Element &&
        event.target.closest('a[href$="#cookie-settings"], [data-umbfy-consent-open]');
      if (!trigger) return;
      event.preventDefault();
      show(true);
    });

    // "Cookie settings" in the footer, so visitors can always change their mind.
    const footer = document.querySelector(".umbfy-footer__copyright") || document.querySelector("footer");
    if (footer && !document.querySelector("[data-umbfy-consent-open]")) {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "umbfy-consent__reopen";
      button.setAttribute("data-umbfy-consent-open", "");
      button.textContent = "Cookie settings";
      footer.append(" ", button);
    }
  }

  window.umbfyConsent = {
    get: () => read() || { analytics: false, marketing: false, decided: false },
    open: () => show(true),
  };

  const state = read();
  if (state) apply(state);
  else if (config.banner) show(false);
})();
