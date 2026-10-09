/**
 * Minimal accessible mobile navigation controller for UMBFY Starter Kit (SK-06).
 * No framework dependency. Escape closes, focus returns to toggle, body scroll lock.
 */
(() => {
  const toggle = document.querySelector("[data-umbfy-nav-toggle]");
  const panelRoot = document.querySelector("[data-umbfy-mobile-nav]");
  const closeBtn = document.querySelector("[data-umbfy-nav-close]");
  if (!toggle || !panelRoot) return;

  let lastFocus = null;

  const open = () => {
    lastFocus = document.activeElement;
    panelRoot.hidden = false;
    toggle.setAttribute("aria-expanded", "true");
    document.documentElement.classList.add("umbfy-nav-open");
    const first = panelRoot.querySelector("a,button");
    if (first) first.focus();
  };

  const close = () => {
    panelRoot.hidden = true;
    toggle.setAttribute("aria-expanded", "false");
    document.documentElement.classList.remove("umbfy-nav-open");
    if (lastFocus && typeof lastFocus.focus === "function") lastFocus.focus();
  };

  toggle.addEventListener("click", () => {
    if (panelRoot.hidden) open();
    else close();
  });
  closeBtn?.addEventListener("click", close);
  // Clicking the dimmed backdrop (outside the panel) closes the drawer.
  panelRoot.addEventListener("click", (e) => {
    if (e.target === panelRoot) close();
  });
  // Following a link inside the drawer closes it (same-page anchors otherwise leave it open).
  panelRoot.addEventListener("click", (e) => {
    if (e.target instanceof Element && e.target.closest("a")) close();
  });
  document.addEventListener("keydown", (e) => {
    if (e.key === "Escape" && !panelRoot.hidden) {
      e.preventDefault();
      close();
    }
  });
})();
