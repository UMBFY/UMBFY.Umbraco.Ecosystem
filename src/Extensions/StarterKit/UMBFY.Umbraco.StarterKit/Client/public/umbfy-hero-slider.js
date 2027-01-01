/**
 * Hero Slider. Progressive enhancement: without JavaScript the slides scroll sideways (swipe, trackpad, keyboard);
 * this reveals the controls, keeps them in step with the scroll, and adds the optional automatic change.
 *
 * - Slides that do not show are inert (no focus, not read out) and their videos pause ("umbfy:slide" event).
 * - Automatic change waits while the visitor points at, focuses or swipes the slider and while the tab is hidden; the
 *   pause button stops it for good (WCAG 2.2.2). Visitors who ask for reduced motion never get it.
 * - A link to something inside a slide (#offer) shows that slide.
 * Markup: [data-umbfy-hero-slider] > .umbfy-hero-slider__track > .umbfy-hero-slider__slide + __controls[hidden].
 */
(() => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

  document.querySelectorAll("[data-umbfy-hero-slider]").forEach((root) => {
    const track = root.querySelector(".umbfy-hero-slider__track");
    const controls = root.querySelector(".umbfy-hero-slider__controls");
    const slides = Array.from(track?.children ?? []);
    if (!controls || slides.length < 2 || root.hasAttribute("data-ready")) return;

    const fade = root.dataset.umbfyVariant === "fade";
    const delay = Number(root.dataset.autoplay) || 0;
    const dots = Array.from(controls.querySelectorAll("[data-umbfy-slider-dot]"));
    const pause = controls.querySelector("[data-umbfy-slider-pause]");
    const holds = new Set();
    let index = 0;
    let timer = 0;
    let stopped = !delay || reduceMotion.matches;

    const show = (next) => {
      index = next;
      slides.forEach((slide, i) => {
        const active = i === next;
        slide.toggleAttribute("data-active", active);
        slide.inert = !active;
        slide.querySelectorAll(".umbfy-component--hero").forEach((hero) =>
          hero.dispatchEvent(new CustomEvent("umbfy:slide", { detail: { active } })));
      });
      dots.forEach((dot, i) => dot.setAttribute("aria-current", i === next ? "true" : "false"));
    };
    const offset = (i) => slides[i].offsetLeft - slides[0].offsetLeft;
    const schedule = () => {
      window.clearTimeout(timer);
      // A slide that changes by itself is not announced; one the visitor asked for is.
      track.setAttribute("aria-live", stopped ? "polite" : "off");
      if (!stopped && holds.size === 0) timer = window.setTimeout(() => go(index + 1), delay);
    };
    const go = (to) => {
      const next = (to + slides.length) % slides.length;
      show(next);
      if (!fade) track.scrollTo({ left: offset(next), behavior: reduceMotion.matches ? "instant" : "smooth" });
      schedule();
    };
    const hold = (why, on) => {
      if (on) holds.add(why);
      else holds.delete(why);
      schedule();
    };

    controls.querySelector("[data-umbfy-slider-prev]")?.addEventListener("click", () => go(index - 1));
    controls.querySelector("[data-umbfy-slider-next]")?.addEventListener("click", () => go(index + 1));
    dots.forEach((dot, i) => dot.addEventListener("click", () => go(i)));
    pause?.addEventListener("click", () => {
      stopped = !stopped;
      pause.toggleAttribute("data-stopped", stopped);
      pause.setAttribute("aria-label", stopped ? pause.dataset.labelPlay : pause.dataset.labelPause);
      schedule();
    });

    if (!fade) {
      // Follow a swipe once it settles. While it moves, the automatic change waits.
      let settle = 0;
      track.addEventListener("scroll", () => {
        window.clearTimeout(settle);
        window.clearTimeout(timer);
        settle = window.setTimeout(() => {
          const at = Math.round(Math.abs(track.scrollLeft) / Math.max(track.clientWidth, 1));
          if (at !== index && slides[at]) show(at);
          schedule();
        }, 140);
      }, { passive: true });
      // A resize changes every slide's place: stay on the same one.
      new ResizeObserver(() => track.scrollTo({ left: offset(index), behavior: "instant" })).observe(track);
    }

    root.addEventListener("pointerenter", (event) => { if (event.pointerType !== "touch") hold("pointer", true); });
    root.addEventListener("pointerleave", () => hold("pointer", false));
    root.addEventListener("focusin", (event) => { if (event.target.matches(":focus-visible")) hold("focus", true); });
    root.addEventListener("focusout", (event) => { if (!root.contains(event.relatedTarget)) hold("focus", false); });
    document.addEventListener("visibilitychange", () => hold("tab", document.hidden));

    const fromHash = () => {
      const id = decodeURIComponent(location.hash.slice(1));
      const target = id ? document.getElementById(id) : null;
      const at = target ? slides.findIndex((slide) => slide.contains(target)) : -1;
      if (at >= 0 && at !== index) go(at);
    };
    window.addEventListener("hashchange", fromHash);

    if (pause) pause.hidden = stopped;
    controls.hidden = false;
    root.setAttribute("data-ready", "");
    show(0);
    schedule();
    fromHash();
  });
})();
