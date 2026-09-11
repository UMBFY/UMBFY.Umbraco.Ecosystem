(() => {
  const shell = document.getElementById("app-shell");
  const toggle = document.getElementById("nav-toggle");
  const closeBtn = document.getElementById("sidebar-close");
  const backdrop = document.getElementById("sidebar-backdrop");

  if (!shell || !toggle) {
    return;
  }

  const setOpen = (open) => {
    shell.classList.toggle("nav-open", open);
    toggle.setAttribute("aria-expanded", open ? "true" : "false");
    if (backdrop) {
      backdrop.hidden = !open;
    }
  };

  toggle.addEventListener("click", () => setOpen(!shell.classList.contains("nav-open")));
  closeBtn?.addEventListener("click", () => setOpen(false));
  backdrop?.addEventListener("click", () => setOpen(false));
})();
