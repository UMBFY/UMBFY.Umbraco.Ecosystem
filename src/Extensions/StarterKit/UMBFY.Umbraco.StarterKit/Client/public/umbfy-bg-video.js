/**
 * Block video backgrounds (0.105). A block whose Background is a video carries the class umbfy-has-bg-video and
 * the file in --umbfy-bg-video: url('...'). This adds a muted, looping, inline <video> behind the content and a
 * pause / play button (WCAG 2.2.2). The poster image is the block's ordinary background, so it shows without
 * JavaScript, before the video plays and, until the visitor presses play, when they ask for reduced motion.
 */
(() => {
  // The website's own translations (Translation › Umbfy.Forms); without them the English texts below are used.
  const texts = JSON.parse(document.getElementById("umbfy-texts")?.textContent || "{}");
  const reduceMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;

  const source = (block) => {
    const raw = getComputedStyle(block).getPropertyValue("--umbfy-bg-video").trim();
    const match = /^url\((['"]?)(.+)\1\)$/.exec(raw);
    if (!match) return null;
    try {
      const url = new URL(match[2], location.href);
      return url.protocol === "https:" || url.origin === location.origin ? url.href : null;
    } catch {
      return null;
    }
  };

  document.querySelectorAll(".umbfy-has-bg-video").forEach((block) => {
    const src = source(block);
    // A Card, Elevated, Tinted or Inverted hero shows its background on the floating panel, not on the band.
    const surface = block.matches(".umbfy-hero--panel-surface") ? block.querySelector(":scope > .umbfy-hero__inner") ?? block : block;
    if (!src || surface.querySelector(":scope > .umbfy-bg-video")) return;

    const video = document.createElement("video");
    video.className = "umbfy-bg-video";
    video.muted = true;
    video.loop = true;
    video.playsInline = true;
    video.setAttribute("muted", "");
    video.setAttribute("playsinline", "");
    video.setAttribute("aria-hidden", "true");
    video.preload = reduceMotion ? "none" : "metadata";
    video.src = src;
    // The poster stays visible until the first frame can be shown.
    video.hidden = true;
    video.addEventListener("playing", () => { video.hidden = false; }, { once: true });

    const toggle = document.createElement("button");
    toggle.type = "button";
    toggle.className = "umbfy-bg-video__toggle";
    const show = (playing) => {
      toggle.setAttribute("aria-label", playing ? (texts.pauseBackground ?? "Pause background video") : (texts.playBackground ?? "Play background video"));
      toggle.dataset.state = playing ? "playing" : "paused";
    };
    toggle.addEventListener("click", () => {
      if (video.paused) {
        video.play().catch(() => {});
      } else {
        video.pause();
      }
    });
    video.addEventListener("play", () => show(true));
    video.addEventListener("pause", () => show(false));
    show(false);

    // In a Hero Slider only the slide that shows plays. What the visitor paused stays paused.
    const slide = block.closest("[data-umbfy-hero-slider] .umbfy-hero-slider__slide");
    let resume = !reduceMotion;
    toggle.addEventListener("click", () => { resume = !video.paused; });
    block.addEventListener("umbfy:slide", (event) => {
      if (event.detail?.active) {
        if (resume) video.play().catch(() => {});
      } else {
        video.pause();
      }
    });

    surface.prepend(video);
    surface.append(toggle);
    if (!reduceMotion && (!slide || slide.hasAttribute("data-active"))) video.play().catch(() => {});
  });
})();
