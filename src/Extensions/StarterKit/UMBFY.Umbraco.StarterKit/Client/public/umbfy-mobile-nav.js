/**
 * Accessible navigation for the UMBFY Starter Kit. No framework dependency.
 *
 * - Mobile drawer: Escape closes, focus returns to the toggle, body scroll lock.
 * - Submenus (disclosure pattern): buttons with aria-expanded. Escape closes the open submenu and
 *   returns focus to its button; clicking outside closes it; opening one closes its siblings.
 *   Desktop dropdowns also open on hover. In the drawer they behave as an accordion, and the branch
 *   holding the current page starts open.
 * - Transparent header: gets a solid background once the page is scrolled.
 *
 * Without JavaScript the CSS falls back to hover / focus-within dropdowns and an expanded drawer.
 */
(() => {
  const root = document.documentElement;
  root.classList.add("umbfy-js");

  /* ------------------------------------------------------------ submenus */
  const toggles = Array.from(document.querySelectorAll("[data-umbfy-submenu-toggle]"));
  const itemOf = (button) => button.closest(".umbfy-nav__item");
  const isOpen = (button) => button.getAttribute("aria-expanded") === "true";

  // A dropdown the pointer just opened by hovering stays open when its button is then clicked
  // (otherwise the click would immediately close what the visitor is reaching for).
  const hoverOpened = new WeakSet();

  const setOpen = (button, open) => {
    if (!open) hoverOpened.delete(button);
    button.setAttribute("aria-expanded", open ? "true" : "false");
    itemOf(button)?.classList.toggle("umbfy-nav__item--open", open);
  };

  const closeWithin = (scope, except) => {
    scope.querySelectorAll("[data-umbfy-submenu-toggle][aria-expanded='true']").forEach((b) => {
      if (b !== except) setOpen(b, false);
    });
  };

  const siblingsScope = (button) => itemOf(button)?.parentElement ?? document;
  const inDrawer = (el) => !!el.closest("[data-umbfy-mobile-nav]");

  toggles.forEach((button) => {
    // The drawer starts with the branch of the current page open.
    if (inDrawer(button)) {
      const item = itemOf(button);
      if (item?.classList.contains("umbfy-nav__item--ancestor") || item?.classList.contains("umbfy-nav__item--active")) {
        setOpen(button, true);
      }
    }

    button.addEventListener("click", (e) => {
      e.preventDefault();
      if (hoverOpened.has(button)) {
        hoverOpened.delete(button);
        return;
      }

      const open = !isOpen(button);
      if (open) closeWithin(siblingsScope(button), button);
      else closeWithin(itemOf(button) ?? button, null);
      setOpen(button, open);
    });
  });

  // Desktop: hover opens a dropdown, leaving closes it (with a short grace period).
  const hoverCapable = window.matchMedia?.("(hover: hover) and (pointer: fine)");
  document.querySelectorAll(".umbfy-header__inner > .umbfy-nav .umbfy-nav__item--has-children").forEach((item) => {
    const button = item.querySelector(":scope > [data-umbfy-submenu-toggle]");
    if (!button) return;
    let timer = 0;
    item.addEventListener("mouseenter", () => {
      if (!hoverCapable?.matches) return;
      window.clearTimeout(timer);
      closeWithin(item.parentElement ?? document, button);
      if (!isOpen(button)) {
        setOpen(button, true);
        hoverOpened.add(button);
      }
    });
    item.addEventListener("mouseleave", () => {
      if (!hoverCapable?.matches) return;
      timer = window.setTimeout(() => setOpen(button, false), 200);
    });
  });

  // Moving focus out of a desktop dropdown closes it.
  document.querySelectorAll(".umbfy-header__inner > .umbfy-nav .umbfy-nav__item--has-children").forEach((item) => {
    item.addEventListener("focusout", (e) => {
      if (e.relatedTarget instanceof Node && item.contains(e.relatedTarget)) return;
      const button = item.querySelector(":scope > [data-umbfy-submenu-toggle]");
      if (button && isOpen(button)) setOpen(button, false);
    });
  });

  // Clicking anywhere outside the desktop navigation closes its dropdowns.
  document.addEventListener("click", (e) => {
    document.querySelectorAll(".umbfy-header__inner > .umbfy-nav").forEach((nav) => {
      if (!(e.target instanceof Node) || !nav.contains(e.target)) closeWithin(nav, null);
    });
  });

  /* ------------------------------------------------------------ mobile drawer */
  const toggle = document.querySelector("[data-umbfy-nav-toggle]");
  const panelRoot = document.querySelector("[data-umbfy-mobile-nav]");
  const closeBtn = document.querySelector("[data-umbfy-nav-close]");
  let lastFocus = null;

  const drawerOpen = () => !!panelRoot && !panelRoot.hidden;

  const openDrawer = () => {
    lastFocus = document.activeElement;
    panelRoot.hidden = false;
    toggle.setAttribute("aria-expanded", "true");
    root.classList.add("umbfy-nav-open");
    const first = panelRoot.querySelector("a,button");
    if (first) first.focus();
  };

  const closeDrawer = () => {
    panelRoot.hidden = true;
    toggle.setAttribute("aria-expanded", "false");
    root.classList.remove("umbfy-nav-open");
    if (lastFocus && typeof lastFocus.focus === "function") lastFocus.focus();
  };

  if (toggle && panelRoot) {
    toggle.addEventListener("click", () => (drawerOpen() ? closeDrawer() : openDrawer()));
    closeBtn?.addEventListener("click", closeDrawer);
    panelRoot.addEventListener("click", (e) => {
      // The dimmed backdrop (outside the panel) and any followed link close the drawer.
      if (e.target === panelRoot) closeDrawer();
      else if (e.target instanceof Element && e.target.closest("a")) closeDrawer();
    });
    // Keep keyboard focus inside the open drawer (it is a modal dialog).
    panelRoot.addEventListener("keydown", (e) => {
      if (e.key !== "Tab") return;
      const focusable = Array.from(panelRoot.querySelectorAll("a[href],button:not([disabled])"))
        .filter((el) => el.offsetParent !== null);
      if (focusable.length === 0) return;
      const first = focusable[0];
      const last = focusable[focusable.length - 1];
      if (e.shiftKey && document.activeElement === first) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && document.activeElement === last) { e.preventDefault(); first.focus(); }
    });
  }

  /* ------------------------------------------------------------ Escape */
  document.addEventListener("keydown", (e) => {
    if (e.key !== "Escape") return;
    const active = document.activeElement;
    const item = active instanceof Element ? active.closest(".umbfy-nav__item--open") : null;
    // The innermost open submenu around the focus closes first.
    if (item) {
      const button = item.querySelector(":scope > [data-umbfy-submenu-toggle]");
      if (button && isOpen(button) && !inDrawer(button)) {
        e.preventDefault();
        setOpen(button, false);
        button.focus();
        return;
      }
    }

    if (drawerOpen()) {
      e.preventDefault();
      closeDrawer();
      return;
    }

    document.querySelectorAll(".umbfy-header__inner > .umbfy-nav").forEach((nav) => closeWithin(nav, null));
  });

  /* ------------------------------------------------------------ transparent header */
  const header = document.querySelector(".umbfy-header--transparent");
  if (header) {
    const update = () => header.classList.toggle("umbfy-header--scrolled", window.scrollY > 8);
    update();
    window.addEventListener("scroll", update, { passive: true });
  }
})();
