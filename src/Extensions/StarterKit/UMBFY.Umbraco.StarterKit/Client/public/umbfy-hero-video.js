/**
 * Hero video (background or inline autoplay): HTML5 <video>, YouTube (enablejsapi) and Vimeo (api=1).
 *
 * - A YouTube / Vimeo player is shown only while it is playing; before that (and when paused or ended) the
 *   poster underneath shows, so visitors never see the provider's play button, title or "more videos" screen.
 * - Pause / play (WCAG 2.2.2) and unmute after a visitor gesture.
 * - Visitors who ask their device for reduced motion get the still poster; they can still press play.
 * Without JavaScript the player shows as the browser loads it.
 */
(() => {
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

    const src = iframe?.getAttribute("src") ?? "";
    const provider = src.includes("youtube") ? "youtube" : src.includes("vimeo") ? "vimeo" : null;
    let unmuted = false;
    let paused = reduceMotion;

    // ------------------------------------------------------------ provider commands
    const send = (message, origins) => {
      if (!iframe?.contentWindow) return;
      for (const origin of origins) iframe.contentWindow.postMessage(JSON.stringify(message), origin);
    };
    const youtube = (func) => send({ event: "command", func, args: "" }, YOUTUBE);
    const vimeo = (method, value) => send(value === undefined ? { method } : { method, value }, [VIMEO]);

    // ------------------------------------------------------------ player state → reveal
    const setPlaying = (playing) => {
      // A reduced-motion visitor keeps the poster even if the provider started before our pause arrived.
      if (iframe) hero.classList.toggle("umbfy-hero--video-playing", playing && !paused);
    };
    if (iframe && provider) {
      hero.classList.add("umbfy-hero--video-waiting");
      window.addEventListener("message", (event) => {
        if (event.source !== iframe.contentWindow) return;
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
          else if (state === 0 || state === 2) setPlaying(false);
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
      iframe.addEventListener("load", listen);
      listen();
    }

    // ------------------------------------------------------------ pause / play
    const applyPlayback = () => {
      if (video instanceof HTMLVideoElement) {
        if (paused) video.pause();
        else void video.play().catch(() => {});
      }
      if (provider === "youtube") youtube(paused ? "pauseVideo" : "playVideo");
      if (provider === "vimeo") vimeo(paused ? "pause" : "play");
      if (pause) {
        const text = paused ? "Play video" : "Pause video";
        pause.setAttribute("aria-pressed", paused ? "true" : "false");
        pause.setAttribute("aria-label", text);
        pause.setAttribute("title", text);
        const label = pause.querySelector("[data-umbfy-hero-pause-label]");
        if (label) label.textContent = paused ? "Play" : "Pause";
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
        const text = unmuted ? "Mute video" : "Unmute video";
        sound.setAttribute("aria-pressed", unmuted ? "true" : "false");
        sound.setAttribute("aria-label", text);
        sound.setAttribute("title", text);
        const label = sound.querySelector("[data-umbfy-hero-sound-label]");
        if (label) label.textContent = unmuted ? "Mute" : "Unmute";
        sound.classList.toggle("umbfy-hero__sound--on", unmuted);
      }
    };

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
