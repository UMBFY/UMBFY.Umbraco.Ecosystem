/**
 * UMBFY motion runtime (SK-08.4.6). Loaded in <head> only on pages with an animated component.
 *
 * - Marks <html> with .umbfy-motion-on before first paint, so animated components start in their
 *   "before" state without flashing; the CSS does the rest (opacity and transform only).
 * - Reveals a component (.umbfy-in) when it scrolls into view, or right away for "As the page opens".
 * - Staggered components number their items (--umbfy-i) so they appear one after another.
 * - Does nothing when the visitor prefers reduced motion or the browser lacks IntersectionObserver:
 *   content then simply shows. Keyboard focus and printing reveal content immediately.
 */
(() => {
  const root = document.documentElement;
  if (!("IntersectionObserver" in window) || window.matchMedia?.("(prefers-reduced-motion: reduce)").matches) return;
  root.classList.add("umbfy-motion-on");

  const animated = '[class*="umbfy-cd--anim-"]:not(.umbfy-cd--anim-none)';
  const lists = ".umbfy-feature-grid__items, .umbfy-card-grid__items, .umbfy-testimonials__list, .umbfy-statistics__list, .umbfy-gallery__list, .umbfy-logo-cloud__list, .umbfy-icon-list, .umbfy-pricing__plans, .umbfy-faq__list";
  const reveal = (el) => el.classList.add("umbfy-in");

  const start = () => {
    const elements = Array.from(document.querySelectorAll(animated));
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
  };

  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, { once: true });
  else start();
})();
