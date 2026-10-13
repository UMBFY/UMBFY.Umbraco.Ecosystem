/**
 * UMBFY motion runtime (SK-08.4.6 + parallax). Loaded in <head> only on pages with motion.
 *
 * - Marks <html> with .umbfy-motion-on before first paint, so animated components start in their
 *   "before" state without flashing; the CSS does the rest (opacity and transform only).
 * - Reveals a component (.umbfy-in) when it scrolls into view, or right away for "As the page opens".
 * - Staggered components number their items (--umbfy-i) so they appear one after another.
 * - Parallax sets --umbfy-parallax on depth-enabled blocks from scroll position (media/bg only in CSS).
 * - Does nothing when the visitor prefers reduced motion or the browser lacks IntersectionObserver:
 *   content then simply shows. Keyboard focus and printing reveal content immediately.
 * - Does nothing in automated browsers (navigator.webdriver): screenshot, audit and preview tools
 *   rarely scroll, and would otherwise capture sections that are still hidden. Tests that need the
 *   animation set window.umbfyMotionInAutomation = true before the page loads.
 */
(() => {
  const root = document.documentElement;
  if (!("IntersectionObserver" in window) || window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) return;
  if (navigator.webdriver && !window.umbfyMotionInAutomation) return;
  root.classList.add("umbfy-motion-on");

  const animated = '[class*="umbfy-cd--anim-"]:not(.umbfy-cd--anim-none)';
  const parallaxSel = '[class*="umbfy-cd--parallax-"]';
  const lists = ".umbfy-feature-grid__items, .umbfy-card-grid__items, .umbfy-testimonials__list, .umbfy-statistics__list, .umbfy-gallery__list, .umbfy-logo-cloud__list, .umbfy-icon-list, .umbfy-pricing__plans, .umbfy-faq__list, .umbfy-team__list, .umbfy-process__list";
  const reveal = (el) => el.classList.add("umbfy-in");
  const strength = (el) => el.classList.contains("umbfy-cd--parallax-strong") ? 28 : el.classList.contains("umbfy-cd--parallax-medium") ? 16 : 8;

  const start = () => {
    const elements = Array.from(document.querySelectorAll(animated));
    const depth = Array.from(document.querySelectorAll(parallaxSel));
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
        // Two frames: the "before" state is painted first, so the transition runs.
        requestAnimationFrame(() => requestAnimationFrame(() => reveal(el)));
      } else {
        observer.observe(el);
      }
    }

    // Never keep content hidden from keyboard users or on paper.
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
      for (const el of depth) {
        const r = el.getBoundingClientRect();
        const mid = r.top + r.height / 2;
        const p = ((mid - vh / 2) / vh) * strength(el);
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
