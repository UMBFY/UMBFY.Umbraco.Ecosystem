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

  // Cookies the analytics and advertising tools leave on this website. A visitor who withdraws consent (or rejects
  // after an earlier yes) gets rid of them; only cookies readable by this page can be removed.
  const TOOL_COOKIES = {
    analytics: /^(_ga|_ga_.+|_gid|_gat.*|_pk_.+|_clck|_clsk|_hj.+)$/,
    marketing: /^(_fbp|_fbc|_gcl_.+|_gac_.+|_ttp|_tt_.+|li_fat_id)$/,
  };
  const forget = (state) => {
    const labels = location.hostname.split(".");
    const domains = ["", ...labels.map((_, i) => labels.slice(i).join(".")).filter((d) => d.includes("."))];
    for (const name of document.cookie.split("; ").map((c) => c.split("=")[0])) {
      const denied = Object.keys(TOOL_COOKIES).some((category) => !state[category] && TOOL_COOKIES[category].test(name));
      if (!denied) continue;
      for (const domain of domains) document.cookie = `${name}=; Max-Age=0; Path=/${domain ? `; Domain=${domain}` : ""}`;
    }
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

  // Marketing pixels (Website Settings › Marketing): ad tags need "marketing", behaviour analytics "analytics".
  const px = config.pixels || {};
  const pixelsStarted = new Set();
  const once = (name, allowed, start) => {
    if (!allowed || pixelsStarted.has(name)) return;
    pixelsStarted.add(name);
    start();
  };
  const pixels = (state) => {
    if (px.meta) once("meta", state.marketing, () => {
      if (!window.fbq) {
        const n = (window.fbq = function () { n.callMethod ? n.callMethod.apply(n, arguments) : n.queue.push(arguments); });
        window._fbq = window._fbq || n;
        n.push = n; n.loaded = true; n.version = "2.0"; n.queue = [];
      }
      window.fbq("init", px.meta);
      window.fbq("track", "PageView");
      inject("https://connect.facebook.net/en_US/fbevents.js");
    });
    if (px.googleAds) once("googleAds", state.marketing, () => {
      window.dataLayer = window.dataLayer || [];
      window.gtag = window.gtag || gtag;
      if (!googleStarted) {
        window.gtag("consent", "default", { analytics_storage: "denied", ad_storage: "denied", ad_user_data: "denied", ad_personalization: "denied" });
        window.gtag("consent", "update", { analytics_storage: state.analytics ? "granted" : "denied", ad_storage: "granted", ad_user_data: "granted", ad_personalization: "granted" });
        window.gtag("js", new Date());
      }
      window.gtag("config", px.googleAds);
      inject("https://www.googletagmanager.com/gtag/js?id=" + encodeURIComponent(px.googleAds));
    });
    if (px.linkedIn) once("linkedIn", state.marketing, () => {
      window._linkedin_partner_id = px.linkedIn;
      window._linkedin_data_partner_ids = window._linkedin_data_partner_ids || [];
      window._linkedin_data_partner_ids.push(px.linkedIn);
      inject("https://snap.licdn.com/li.lms-analytics/insight.min.js");
    });
    if (px.tikTok) once("tikTok", state.marketing, () => {
      const ttq = (window.ttq = window.ttq || []);
      ttq.methods = ["page", "track", "identify", "instances", "debug", "on", "off", "once", "ready", "alias", "group", "enableCookie", "disableCookie"];
      ttq.setAndDefer = (t, e) => { t[e] = function () { t.push([e].concat([].slice.call(arguments, 0))); }; };
      ttq.methods.forEach((m) => ttq.setAndDefer(ttq, m));
      ttq._i = ttq._i || {}; ttq._i[px.tikTok] = []; ttq._i[px.tikTok]._u = "https://analytics.tiktok.com/i18n/pixel/events.js";
      ttq._t = ttq._t || {}; ttq._t[px.tikTok] = Date.now();
      ttq._o = ttq._o || {}; ttq._o[px.tikTok] = {};
      inject("https://analytics.tiktok.com/i18n/pixel/events.js?sdkid=" + encodeURIComponent(px.tikTok) + "&lib=ttq");
      ttq.page();
    });
    if (px.clarity) once("clarity", state.analytics, () => {
      window.clarity = window.clarity || function () { (window.clarity.q = window.clarity.q || []).push(arguments); };
      inject("https://www.clarity.ms/tag/" + encodeURIComponent(px.clarity));
    });
    if (px.hotjar) once("hotjar", state.analytics, () => {
      window.hj = window.hj || function () { (window.hj.q = window.hj.q || []).push(arguments); };
      window._hjSettings = { hjid: Number(px.hotjar), hjsv: 6 };
      inject("https://static.hotjar.com/c/hotjar-" + encodeURIComponent(px.hotjar) + ".js?sv=6");
    });
  };

  // Form conversions (umbfy-forms.js): one "lead" event for whichever tools are loaded.
  window.addEventListener("umbfy:conversion", (event) => {
    const type = (event.detail && event.detail.type) || "form";
    if (typeof window.gtag === "function" && (googleStarted || pixelsStarted.has("googleAds"))) window.gtag("event", "generate_lead", { form_type: type });
    if (typeof window.fbq === "function" && pixelsStarted.has("meta")) window.fbq("track", "Lead", { content_name: type });
    if (window.ttq && pixelsStarted.has("tikTok")) window.ttq.track("SubmitForm", { content_name: type });
    if (typeof window.plausible === "function") window.plausible("Lead", { props: { form: type } });
  });

  // Button tracking (button › Tracking Settings): data-umbfy-event (event name) and data-umbfy-track (interaction id)
  // become one click event in whichever analytics tool is running; nothing is sent before consent.
  document.addEventListener("click", (event) => {
    const el = event.target instanceof Element ? event.target.closest("[data-umbfy-event], [data-umbfy-track]") : null;
    if (!el) return;
    const name = el.getAttribute("data-umbfy-event") || "cta_click";
    const id = el.getAttribute("data-umbfy-track") || "";
    const label = (el.textContent || "").trim().slice(0, 100);
    const url = el.getAttribute("href") || "";
    if (config.provider === "gtm" && googleStarted) {
      window.dataLayer.push({ event: name, umbfy_interaction_id: id, umbfy_label: label, umbfy_url: url });
    } else if (typeof window.gtag === "function" && googleStarted) {
      window.gtag("event", name, { interaction_id: id, link_text: label, link_url: url });
    }
    if (matomoStarted && window._paq) window._paq.push(["trackEvent", "UMBFY", name, id || label]);
    if (typeof window.plausible === "function") window.plausible(name, { props: { interaction: id || label } });
  });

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
    forget(state);
    switch (config.provider) {
      case "ga4":
      case "gtm": if (config.id) google(state); break;
      case "matomo": if (config.id && config.host) matomo(state); break;
    }
    pixels(state);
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
    if (withdrawn && (googleStarted || deferredActivated || pixelsStarted.size > 0)) {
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
      button.textContent = banner.getAttribute("data-umbfy-reopen") || "Cookie settings";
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
