// UMBFY Starter Kit 0.105: "Back to top" button. Progressive enhancement: without JavaScript the page is
// unchanged. The button appears once the visitor has scrolled more than half a screen, scrolls smoothly unless they
// prefer reduced motion, and moves keyboard focus to the top of the page so the next Tab starts there.
// The website's own translations (Translation › Umbfy.Forms); without them the English texts below are used.
const texts = JSON.parse(document.getElementById("umbfy-texts")?.textContent || "{}");
const THRESHOLD = () => window.innerHeight * 0.6;

function init() {
  if (document.querySelector(".umbfy-back-to-top")) return;
  const button = document.createElement("button");
  button.type = "button";
  button.className = "umbfy-back-to-top";
  button.setAttribute("aria-label", texts.backToTop ?? "Back to top");
  button.title = texts.backToTop ?? "Back to top";
  button.innerHTML =
    '<svg viewBox="0 0 24 24" width="20" height="20" aria-hidden="true" focusable="false"><path d="M12 5l-7 7m7-7l7 7M12 5v14" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round"/></svg>';
  document.body.appendChild(button);

  let shown = false;
  const update = () => {
    const next = window.scrollY > THRESHOLD();
    if (next !== shown) {
      shown = next;
      button.classList.toggle("is-visible", shown);
    }
  };

  button.addEventListener("click", () => {
    const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
    window.scrollTo({ top: 0, behavior: reduce ? "auto" : "smooth" });
    const target = document.getElementById("umbfy-main") ?? document.body;
    target.focus({ preventScroll: true });
  });

  window.addEventListener("scroll", update, { passive: true });
  update();
}

if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", init);
else init();
