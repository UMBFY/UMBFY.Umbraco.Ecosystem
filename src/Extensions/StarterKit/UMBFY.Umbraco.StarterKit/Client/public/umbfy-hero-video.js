/**
 * Hero background / inline video: unmute toggle after a visitor gesture.
 * Supports HTML5 &lt;video&gt;, YouTube (enablejsapi), and Vimeo (api=1).
 */
(() => {
  const roots = document.querySelectorAll("[data-umbfy-component=\"hero\"]");
  roots.forEach((hero) => {
    const button = hero.querySelector("[data-umbfy-hero-sound]");
    if (!(button instanceof HTMLButtonElement)) return;

    const label = button.querySelector("[data-umbfy-hero-sound-label]");
    const video = hero.querySelector(".umbfy-hero__video video, .umbfy-hero__media > video");
    const iframe = hero.querySelector(".umbfy-hero__video iframe, .umbfy-hero__embed iframe");
    if (!video && !iframe) {
      button.hidden = true;
      return;
    }

    let unmuted = false;

    const setUi = () => {
      const text = unmuted ? "Mute video" : "Unmute video";
      button.setAttribute("aria-pressed", unmuted ? "true" : "false");
      button.setAttribute("aria-label", text);
      button.setAttribute("title", text);
      if (label) label.textContent = unmuted ? "Mute" : "Unmute";
      button.classList.toggle("umbfy-hero__sound--on", unmuted);
    };

    const postYouTube = (func) => {
      if (!(iframe instanceof HTMLIFrameElement) || !iframe.contentWindow) return;
      iframe.contentWindow.postMessage(
        JSON.stringify({ event: "command", func, args: "" }),
        "https://www.youtube-nocookie.com"
      );
      iframe.contentWindow.postMessage(
        JSON.stringify({ event: "command", func, args: "" }),
        "https://www.youtube.com"
      );
    };

    const postVimeo = (method, value) => {
      if (!(iframe instanceof HTMLIFrameElement) || !iframe.contentWindow) return;
      const payload = value === undefined ? { method } : { method, value };
      iframe.contentWindow.postMessage(JSON.stringify(payload), "https://player.vimeo.com");
    };

    const apply = () => {
      if (video instanceof HTMLVideoElement) {
        video.muted = !unmuted;
        if (unmuted) {
          video.volume = 1;
          void video.play().catch(() => {});
        }
      }

      if (iframe instanceof HTMLIFrameElement) {
        const src = iframe.getAttribute("src") || "";
        if (src.includes("youtube") || src.includes("youtu.be")) {
          postYouTube(unmuted ? "unMute" : "mute");
          if (unmuted) postYouTube("playVideo");
        } else if (src.includes("vimeo")) {
          postVimeo("setVolume", unmuted ? 1 : 0);
          if (unmuted) {
            postVimeo("setMuted", false);
            postVimeo("play");
          } else {
            postVimeo("setMuted", true);
          }
        }
      }

      setUi();
    };

    button.addEventListener("click", () => {
      unmuted = !unmuted;
      apply();
    });

    setUi();
  });
})();
