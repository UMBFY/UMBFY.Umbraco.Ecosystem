/** UMBFY motion (SK-08.4.6 + parallax). In <head> when a page uses motion.
 * Sets .umbfy-motion-on, reveals .umbfy-in on scroll/load, staggers --umbfy-i, parallax --umbfy-parallax.
 * No-op for reduced-motion, missing IntersectionObserver, or webdriver (unless umbfyMotionInAutomation).
 * Keyboard focus and print reveal immediately. */
(() => {
  const root = document.documentElement;
  if (!("IntersectionObserver" in window) || window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) return;
  if (navigator.webdriver && !window.umbfyMotionInAutomation) return;
  root.classList.add("umbfy-motion-on");

  const animated = '[class*="umbfy-cd--anim-"]:not(.umbfy-cd--anim-none)';
  const parallaxSel = '[class*="umbfy-cd--parallax-"]';
  const lists = ".umbfy-feature-grid__items,.umbfy-card-grid__items,.umbfy-testimonials__list,.umbfy-statistics__list,.umbfy-gallery__list,.umbfy-logo-cloud__list,.umbfy-icon-list,.umbfy-pricing__plans,.umbfy-faq__list,.umbfy-team__list,.umbfy-process__list,.umbfy-schedule__list,.umbfy-case-study__list,.umbfy-countdown__units";
  const reveal = (el) => el.classList.add("umbfy-in");
  // Depth comes from --umbfy-parallax-strength, declared per class in umbfy-site.css, so the stylesheet is the
  // one place the numbers live and a theme can override them. Read once per element, never inside the scroll tick.
  const strength = (el) => {
    const declared = Number.parseFloat(getComputedStyle(el).getPropertyValue("--umbfy-parallax-strength"));
    return Number.isFinite(declared) ? Math.min(Math.max(declared, 0), 64) : 8;
  };

  const start = () => {
    const elements = Array.from(document.querySelectorAll(animated));
    const depth = Array.from(document.querySelectorAll(parallaxSel), (el) => ({ el, s: strength(el) }));
    const observer = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        reveal(entry.target);
        observer.unobserve(entry.target);
      }
    }, { rootMargin: "0px 0px -8% 0px", threshold: 0 });

    for (const el of elements) {
      if (el.classList.contains("umbfy-cd--anim-stagger")) {
        el.querySelectorAll(lists).forEach((list) =>
          Array.from(list.children).forEach((item, i) => item.style.setProperty("--umbfy-i", String(Math.min(i, 12)))));
      }

      if (el.classList.contains("umbfy-cd--trigger-load")) {
        requestAnimationFrame(() => requestAnimationFrame(() => reveal(el)));
      } else {
        observer.observe(el);
      }
    }

    document.addEventListener("focusin", (e) => {
      const el = e.target instanceof Element ? e.target.closest(animated) : null;
      if (el) reveal(el);
    });
    window.addEventListener("beforeprint", () => elements.forEach(reveal));

    if (!depth.length) return;
    let ticking = false;
    const tick = () => {
      ticking = false;
      const vh = window.innerHeight || 1;
      for (const { el, s } of depth) {
        const r = el.getBoundingClientRect();
        const mid = r.top + r.height / 2;
        const p = ((mid - vh / 2) / vh) * s;
        el.style.setProperty("--umbfy-parallax", p.toFixed(2));
      }
    };
    const onScroll = () => {
      if (ticking) return;
      ticking = true;
      requestAnimationFrame(tick);
    };
    window.addEventListener("scroll", onScroll, { passive: true });
    window.addEventListener("resize", onScroll, { passive: true });
    tick();
  };

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, { once: true });
  else start();
})();
