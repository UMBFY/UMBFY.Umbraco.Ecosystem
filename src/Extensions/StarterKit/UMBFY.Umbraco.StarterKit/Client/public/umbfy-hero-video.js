/**
 * Hero video (background or inline autoplay): HTML5 <video>, YouTube (enablejsapi) and Vimeo (api=1).
 *
 * - A YouTube / Vimeo player is shown only while it is playing; before that (and when paused or ended) the
 *   poster underneath shows, so visitors never see the provider's play button, title or "more videos" screen.
 * - Pause / play (WCAG 2.2.2) and unmute after a visitor gesture.
 * - Visitors who ask their device for reduced motion get the still poster; they can still press play.
 * - On a website that asks for cookie consent the player waits: nothing is requested from YouTube or Vimeo until the
 *   visitor allows "Marketing" or presses play.
 * - In a Hero Slider only the slide that shows plays; the others wait, and go on where they were.
 * Without JavaScript the player shows as the browser loads it.
 */
(() => {
  // The website's own translations (Translation › Umbfy.Forms); without them the English texts below are used.
  const texts = JSON.parse(document.getElementById("umbfy-texts")?.textContent || "{}");
  const reduceMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches ?? false;
  const YOUTUBE = ["https://www.youtube-nocookie.com", "https://www.youtube.com"];
  const VIMEO = "https://player.vimeo.com";

  document.querySelectorAll('[data-umbfy-component="hero"]').forEach((hero) => {
    const sound = hero.querySelector("[data-umbfy-hero-sound]");
    const pause = hero.querySelector("[data-umbfy-hero-pause]");
    const video = hero.querySelector(".umbfy-hero__video video, .umbfy-hero__media > video");
    const iframe = hero.querySelector("iframe[data-umbfy-hero-player]");
    if (!video && !iframe) {
      if (sound) sound.hidden = true;
      if (pause) pause.hidden = true;
      return;
    }

    const waitingSrc = iframe?.getAttribute("data-umbfy-consent-src") ?? "";
    const src = waitingSrc || (iframe?.getAttribute("src") ?? "");
    let loaded = !waitingSrc;
    const provider = src.includes("youtube") ? "youtube" : src.includes("vimeo") ? "vimeo" : null;
    let unmuted = false;
    let paused = reduceMotion || !loaded;
    // A slide of a Hero Slider that does not show: held, without touching what the visitor chose.
    const slide = hero.closest("[data-umbfy-hero-slider] .umbfy-hero-slider__slide");
    let held = !!slide && !slide.hasAttribute("data-active");

    // ------------------------------------------------------------ provider commands
    const send = (message, origins) => {
      if (!loaded || !iframe?.contentWindow) return;
      for (const origin of origins) iframe.contentWindow.postMessage(JSON.stringify(message), origin);
    };
    // The IFrame API's own message format: the player applies `args` with Function.apply, so it must be an array
    // (args: "" made pause / unmute fail silently while autoplay still worked).
    const youtube = (func, args = []) => send({ event: "command", func, args, id: 1, channel: "widget" }, YOUTUBE);
    // Start time from the editor's link (?t=76 → start=76): the player loops back to 0:00 on its own.
    const startAt = Number(new URL(src || "about:blank", location.href).searchParams.get("start")) || 0;
    const vimeo = (method, value) => send(value === undefined ? { method } : { method, value }, [VIMEO]);

    // ------------------------------------------------------------ player state → reveal
    const setPlaying = (playing) => {
      // A reduced-motion visitor keeps the poster even if the provider started before our pause arrived.
      if (iframe) hero.classList.toggle("umbfy-hero--video-playing", playing && !paused && !held);
    };
    let connect = () => {};
    if (iframe && provider) {
      hero.classList.add("umbfy-hero--video-waiting");
      let heard = false;
      window.addEventListener("message", (event) => {
        if (event.source !== iframe.contentWindow) return;
        heard = true;
        let data = event.data;
        if (typeof data === "string") {
          try { data = JSON.parse(data); } catch { return; }
        }
        if (!data || typeof data !== "object") return;
        if (provider === "youtube" && YOUTUBE.includes(event.origin)) {
          // onReady → apply the wanted state; playerState: 1 playing, 2 paused, 0 ended, 3 buffering.
          if (data.event === "onReady") applyPlayback();
          const state = data.event === "onStateChange" ? data.info : data.info?.playerState;
          if (state === 1) setPlaying(true);
          else if (state === 0 && startAt > 0 && !paused && !held) {
            // Loop from the chosen start time, not from 0:00.
            youtube("seekTo", [startAt, true]);
            youtube("playVideo");
          } else if (state === 0 || state === 2) setPlaying(false);
        } else if (provider === "vimeo" && event.origin === VIMEO) {
          if (data.event === "ready") {
            for (const name of ["play", "playing", "pause", "ended"]) vimeo("addEventListener", name);
            applyPlayback();
          } else if (data.event === "play" || data.event === "playing") setPlaying(true);
          else if (data.event === "pause" || data.event === "ended") setPlaying(false);
        }
      });
      const listen = () => {
        if (provider === "youtube") send({ event: "listening", id: 1, channel: "widget" }, YOUTUBE);
        else vimeo("ping");
      };
      // The player starts listening some time after its page loads: knock until it answers (like the IFrame API).
      connect = () => {
        let tries = 0;
        const knock = window.setInterval(() => {
          if (heard || ++tries > 40) window.clearInterval(knock);
          else listen();
        }, 250);
        iframe.addEventListener("load", listen);
        listen();
      };
      if (loaded) connect();
    }

    // ------------------------------------------------------------ pause / play
    const applyPlayback = () => {
      const still = paused || held;
      if (!loaded && !still) {
        loaded = true;
        iframe.src = waitingSrc;
        connect();
      }
      if (video instanceof HTMLVideoElement) {
        if (still) video.pause();
        else void video.play().catch(() => {});
      }
      if (provider === "youtube") youtube(still ? "pauseVideo" : "playVideo");
      if (provider === "vimeo") vimeo(still ? "pause" : "play");
      if (pause) {
        const text = paused ? (texts.playVideo ?? "Play video") : (texts.pauseVideo ?? "Pause video");
        pause.setAttribute("aria-pressed", paused ? "true" : "false");
        pause.setAttribute("aria-label", text);
        pause.setAttribute("title", text);
        const label = pause.querySelector("[data-umbfy-hero-pause-label]");
        if (label) label.textContent = paused ? (texts.play ?? "Play") : (texts.pause ?? "Pause");
        pause.classList.toggle("umbfy-hero__pause--paused", paused);
      }
    };

    // ------------------------------------------------------------ sound
    const applySound = () => {
      if (video instanceof HTMLVideoElement) {
        video.muted = !unmuted;
        if (unmuted) video.volume = 1;
      }
      if (provider === "youtube") youtube(unmuted ? "unMute" : "mute");
      if (provider === "vimeo") {
        vimeo("setVolume", unmuted ? 1 : 0);
        vimeo("setMuted", !unmuted);
      }
      if (sound) {
        const text = unmuted ? (texts.muteVideo ?? "Mute video") : (texts.unmuteVideo ?? "Unmute video");
        sound.setAttribute("aria-pressed", unmuted ? "true" : "false");
        sound.setAttribute("aria-label", text);
        sound.setAttribute("title", text);
        const label = sound.querySelector("[data-umbfy-hero-sound-label]");
        if (label) label.textContent = unmuted ? (texts.mute ?? "Mute") : (texts.unmute ?? "Unmute");
        sound.classList.toggle("umbfy-hero__sound--on", unmuted);
      }
    };

    window.addEventListener("umbfy:consent", (event) => {
      // Consent starts the video as it would have started without the question; reduced motion still waits for play.
      if (loaded || reduceMotion || !event.detail?.marketing) return;
      paused = false;
      applyPlayback();
    });
    hero.addEventListener("umbfy:slide", (event) => {
      held = !event.detail?.active;
      applyPlayback();
    });
    pause?.addEventListener("click", () => {
      paused = !paused;
      applyPlayback();
    });
    sound?.addEventListener("click", () => {
      unmuted = !unmuted;
      // Turning sound on also starts a paused video: that is what the visitor asked for.
      if (unmuted && paused) paused = false;
      applySound();
      applyPlayback();
    });

    if (video instanceof HTMLVideoElement && reduceMotion) video.removeAttribute("autoplay");
    applyPlayback();
    applySound();
  });
})();
