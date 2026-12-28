/**
 * Statistics count-up for UMBFY Starter Kit (0.88). No framework dependency.
 * - Figures with [data-umbfy-count] count up from zero once they scroll into view, in the page language's format.
 * - The server's text is the final frame, so the figure always ends exactly as rendered (and as shown without script).
 * - Screen readers get the final figure only; the moving digits are hidden from them.
 * - Nothing moves under prefers-reduced-motion, or where IntersectionObserver is missing.
 */
(() => {
  const figures = document.querySelectorAll("[data-umbfy-count]");
  if (!figures.length || !("IntersectionObserver" in window)) return;
  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;

  const lang = document.documentElement.lang || undefined;
  const DURATION = 1600;
  const ease = (t) => 1 - Math.pow(1 - t, 3);

  const run = (el) => {
    const target = Number(el.getAttribute("data-umbfy-stat-value"));
    const decimals = Math.min(Math.max(Number(el.getAttribute("data-umbfy-decimals")) || 0, 0), 10);
    if (!Number.isFinite(target) || target <= 0) return;
    let format;
    try {
      format = new Intl.NumberFormat(lang, { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    } catch {
      format = new Intl.NumberFormat(undefined, { minimumFractionDigits: decimals, maximumFractionDigits: decimals });
    }
    const prefix = el.getAttribute("data-umbfy-prefix") || "";
    const suffix = el.getAttribute("data-umbfy-suffix") || "";
    const final = el.textContent;

    // The final text for assistive technology; the counting digits beside it are hidden from it.
    const spoken = document.createElement("span");
    spoken.className = "umbfy-visually-hidden";
    spoken.textContent = final;
    const shown = document.createElement("span");
    shown.setAttribute("aria-hidden", "true");
    el.replaceChildren(spoken, shown);

    const start = performance.now();
    const frame = (now) => {
      const t = Math.min((now - start) / DURATION, 1);
      if (t < 1) {
        shown.textContent = prefix + format.format(target * ease(t)) + suffix;
        requestAnimationFrame(frame);
      } else {
        el.textContent = final;
      }
    };
    shown.textContent = prefix + format.format(0) + suffix;
    requestAnimationFrame(frame);
  };

  const observer = new IntersectionObserver(
    (entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        observer.unobserve(entry.target);
        run(entry.target);
      }
    },
    { threshold: 0.5 },
  );
  figures.forEach((el) => observer.observe(el));
})();
