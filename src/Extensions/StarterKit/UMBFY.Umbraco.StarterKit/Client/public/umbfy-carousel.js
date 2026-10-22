/**
 * Previous / next buttons for UMBFY carousels (0.84). Progressive enhancement: without JavaScript the list still
 * scrolls sideways (swipe, trackpad, keyboard); this only reveals the buttons and keeps them in step with the scroll.
 * Markup: [data-umbfy-carousel] > ul (the scroller) + .umbfy-carousel__controls[hidden] > [data-umbfy-carousel-prev|next].
 */
(() => {
  const reduceMotion = window.matchMedia("(prefers-reduced-motion: reduce)");
  document.querySelectorAll("[data-umbfy-carousel]").forEach((root) => {
    const track = root.querySelector("ul, ol");
    const controls = root.querySelector(".umbfy-carousel__controls");
    const prev = root.querySelector("[data-umbfy-carousel-prev]");
    const next = root.querySelector("[data-umbfy-carousel-next]");
    if (!track || !controls || !prev || !next) return;

    // One page of items per press: the visible width, less a little so the last card stays in view as context.
    const step = () => Math.max(track.clientWidth * 0.9, 1);
    const go = (dir) => track.scrollBy({ left: dir * step(), behavior: reduceMotion.matches ? "auto" : "smooth" });

    const sync = () => {
      const rtl = getComputedStyle(track).direction === "rtl";
      const max = track.scrollWidth - track.clientWidth;
      const at = Math.abs(track.scrollLeft);
      const atStart = at <= 1;
      const atEnd = at >= max - 1;
      // In right-to-left pages scrollBy(+) moves towards the start, so the buttons swap roles.
      prev.disabled = rtl ? atEnd : atStart;
      next.disabled = rtl ? atStart : atEnd;
      controls.hidden = max <= 1; // everything fits: no buttons
    };

    prev.addEventListener("click", () => go(-1));
    next.addEventListener("click", () => go(1));
    track.addEventListener("scroll", sync, { passive: true });
    if ("ResizeObserver" in window) new ResizeObserver(sync).observe(track);
    sync();
  });
})();
