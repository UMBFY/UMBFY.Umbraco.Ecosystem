/**
 * Accessible navigation for the UMBFY Starter Kit. No framework dependency.
 *
 * - Mobile drawer: Escape closes, focus returns to the toggle, body scroll lock.
 * - Submenus (disclosure pattern): buttons with aria-expanded. Escape closes the open submenu and
 *   returns focus to its button; clicking outside closes it; opening one closes its siblings.
 *   Desktop dropdowns also open on hover. In the drawer they behave as an accordion, and the branch
 *   holding the current page starts open.
 * - Transparent header: gets a solid background once the page is scrolled.
 * - Mega menus (SK-08.4.4): featured images load on first open.
 * - Header Design (SK-08.4.3): scroll state for any header that reacts to scrolling, hide-on-scroll
 *   (sticky headers hide while scrolling down and return when scrolling up), and the phone menu as a
 *   modal drawer / full screen, or a non-modal panel under the header ("dropdown").
 * - Tight desktop header (0.105): when the brand, menu and buttons do not fit on one row (a long menu in a narrow
 *   container), the header gets --tight, which narrows the menu gap; if that is still not enough it gets --collapsed:
 *   the menu moves behind the menu button, exactly as on a tablet. Items never break mid-label. With the logo in the
 *   middle, the menu's split point first moves entry by entry until the logo covers no entry or button.
 * - Bottom dock (0.95): its Menu entry is a second toggle for the same phone menu; focus returns to whichever
 *   toggle opened it. A dock set to hide on scroll slides away while scrolling down.
 *
 * Without JavaScript the CSS falls back to hover / focus-within dropdowns and an expanded drawer.
 */
(() => {
  // The website's own translations (Translation › Umbfy.Forms); without them the English texts below are used.
  const texts = JSON.parse(document.getElementById("umbfy-texts")?.textContent || "{}");
  const root = document.documentElement;
  root.classList.add("umbfy-js");

  /* ------------------------------------------------------------ submenus */
  const toggles = Array.from(document.querySelectorAll("[data-umbfy-submenu-toggle]"));
  const itemOf = (button) => button.closest(".umbfy-nav__item");
  const isOpen = (button) => button.getAttribute("aria-expanded") === "true";

  // A dropdown the pointer just opened by hovering stays open when its button is then clicked
  // (otherwise the click would immediately close what the visitor is reaching for).
  const hoverOpened = new WeakSet();

  // Featured mega menu images are only requested the first time their menu opens (SK-08.4.4).
  const loadImages = (scope) => {
    scope?.querySelectorAll("img[data-umbfy-src]").forEach((img) => {
      if (img.offsetParent === null) return; // hidden here (e.g. in the phone menu)
      if (img.dataset.umbfySrcset) img.srcset = img.dataset.umbfySrcset;
      img.src = img.dataset.umbfySrc;
      img.removeAttribute("data-umbfy-src");
      img.removeAttribute("data-umbfy-srcset");
    });
  };

  const setOpen = (button, open) => {
    if (!open) hoverOpened.delete(button);
    button.setAttribute("aria-expanded", open ? "true" : "false");
    itemOf(button)?.classList.toggle("umbfy-nav__item--open", open);
    if (open) loadImages(itemOf(button));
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
  document.querySelectorAll(":is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav .umbfy-nav__item--has-children").forEach((item) => {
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
  document.querySelectorAll(":is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav .umbfy-nav__item--has-children").forEach((item) => {
    item.addEventListener("focusout", (e) => {
      if (e.relatedTarget instanceof Node && item.contains(e.relatedTarget)) return;
      const button = item.querySelector(":scope > [data-umbfy-submenu-toggle]");
      if (button && isOpen(button)) setOpen(button, false);
    });
  });

  // Clicking anywhere outside the desktop navigation closes its dropdowns.
  document.addEventListener("click", (e) => {
    document.querySelectorAll(":is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav").forEach((nav) => {
      if (!(e.target instanceof Node) || !nav.contains(e.target)) closeWithin(nav, null);
    });
  });

  /* ------------------------------------------------------------ mobile drawer */
  // The header's menu button, and the bottom dock's Menu entry when there is one.
  const navToggles = Array.from(document.querySelectorAll("[data-umbfy-nav-toggle]"));
  const toggle = navToggles[0];
  const panelRoot = document.querySelector("[data-umbfy-mobile-nav]");
  const closeBtn = document.querySelector("[data-umbfy-nav-close]");
  // "Dropdown" phone menus push below the header instead of covering the page: not a modal.
  const modal = panelRoot?.querySelector("[aria-modal='true']") != null;
  let lastFocus = null;

  const drawerOpen = () => !!panelRoot && !panelRoot.hidden;

  const setToggle = (open) => {
    navToggles.forEach((button) => {
      button.setAttribute("aria-expanded", open ? "true" : "false");
      // Only the header button carries "Open menu"; the dock's entry keeps its visible "Menu" label.
      const label = button.querySelector(":scope > .umbfy-visually-hidden:not(.umbfy-dock__label)");
      if (label) label.textContent = open ? (texts.menuClose ?? "Close menu") : (texts.menuOpen ?? "Open menu");
    });
  };

  const openDrawer = () => {
    lastFocus = document.activeElement;
    panelRoot.hidden = false;
    setToggle(true);
    // Opened from the dock while the header is scrolled away: bring the header (and its panel) back.
    panelRoot.closest("header")?.classList.remove("umbfy-header--hidden");
    if (modal) {
      root.classList.add("umbfy-nav-open");
      const first = panelRoot.querySelector("a,button");
      if (first) first.focus();
    }
  };

  const closeDrawer = (restoreFocus = true) => {
    panelRoot.hidden = true;
    setToggle(false);
    root.classList.remove("umbfy-nav-open");
    if (restoreFocus && lastFocus && typeof lastFocus.focus === "function") lastFocus.focus();
  };

  if (toggle && panelRoot) {
    navToggles.forEach((button) => button.addEventListener("click", () => (drawerOpen() ? closeDrawer() : openDrawer())));
    closeBtn?.addEventListener("click", () => closeDrawer());
    panelRoot.addEventListener("click", (e) => {
      // The dimmed backdrop (outside the panel) and any followed link close the drawer.
      if (e.target === panelRoot) closeDrawer();
      else if (e.target instanceof Element && e.target.closest("a")) closeDrawer();
    });
    // A non-modal panel closes when the visitor clicks elsewhere on the page.
    if (!modal) {
      document.addEventListener("click", (e) => {
        if (!drawerOpen() || !(e.target instanceof Node)) return;
        if (!panelRoot.contains(e.target) && !navToggles.some((b) => b.contains(e.target))) closeDrawer(false);
      });
    }

    // Growing to the desktop layout closes the phone menu once no toggle is left on screen.
    const shown = (button) => button.offsetParent !== null;
    window.matchMedia?.("(min-width: 64rem)").addEventListener?.("change", (e) => {
      if (e.matches && drawerOpen() && !navToggles.some(shown)) closeDrawer(false);
    });

    // Keep keyboard focus inside the open drawer (it is a modal dialog).
    panelRoot.addEventListener("keydown", (e) => {
      if (e.key !== "Tab" || !modal) return;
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

    document.querySelectorAll(":is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav").forEach((nav) => closeWithin(nav, null));
  });

  /* ------------------------------------------------------------ scrolling header */
  // --scrolled drives appearance changes (scroll-solid / scroll-change / scrolled-bg-*) and elevate.
  // --stuck drives Theme › Header sticky colours (independent of appearance).
  // scroll-none still gets --scrolled so CSS can keep the initial surface explicitly.
  const SCROLLING = ".umbfy-header--transparent, .umbfy-header--scroll-solid, .umbfy-header--scroll-elevate, .umbfy-header--scroll-none, .umbfy-header--scroll-change, .umbfy-header--hide-on-scroll.umbfy-header--sticky, [class*='umbfy-header--scrolled-bg-']";
  const header = document.querySelector(`${SCROLLING}, .umbfy-header--sticky`);
  if (header) {
    const scrolls = header.matches(SCROLLING);
    // Any sticky header: --stuck once the page scrolls (Theme › Header › Sticky colours).
    const sticky = header.matches(".umbfy-header--sticky");
    const hides = header.matches(".umbfy-header--hide-on-scroll.umbfy-header--sticky");
    let lastY = window.scrollY;
    let ticking = false;
    // Keyboard focus in the header, an open dropdown or the phone menu keep it on screen.
    const busy = () => drawerOpen() || !!header.querySelector(":focus-visible, :is(.umbfy-header__inner, .umbfy-header-menu) > .umbfy-nav .umbfy-nav__item--open");
    const update = () => {
      ticking = false;
      const y = window.scrollY;
      if (scrolls) header.classList.toggle("umbfy-header--scrolled", y > 8);
      if (sticky) header.classList.toggle("umbfy-header--stuck", y > 8);
      if (hides) {
        // Hide only after scrolling past the header and while going down; never while it is in use.
        const down = y > lastY + 4;
        const up = y < lastY - 4;
        if (busy() || y <= header.offsetHeight || up) header.classList.remove("umbfy-header--hidden");
        else if (down) header.classList.add("umbfy-header--hidden");
      }

      lastY = y;
    };
    update();
    window.addEventListener("scroll", () => {
      if (!ticking) {
        ticking = true;
        window.requestAnimationFrame(update);
      }
    }, { passive: true });
    // Keyboard users tabbing into a hidden header bring it back.
    header.addEventListener("focusin", () => header.classList.remove("umbfy-header--hidden"));
  }

  /* ------------------------------------------------------------ tight desktop header */
  const desktop = window.matchMedia("(min-width: 64rem)");
  const fitHeaders = () => {
    document.querySelectorAll(".umbfy-component--header .umbfy-header__inner").forEach((inner) => {
      const header = inner.closest(".umbfy-component--header");
      header.classList.remove("umbfy-header--tight", "umbfy-header--collapsed");
      if (!desktop.matches) return;
      const list = inner.querySelector(":scope > .umbfy-nav .umbfy-nav__list");
      const first = list && list.firstElementChild;
      // A logo in the middle sits over the page centre while the menu is split around it by count: the logo must
      // not cover a menu entry or the buttons.
      const brand = inner.querySelector(":scope > .umbfy-brand");
      const cta = inner.querySelector(":scope > .umbfy-header__cta");
      const items = list ? Array.from(list.children) : [];
      const covered = () => {
        if (!brand || getComputedStyle(brand).position !== "absolute") return false;
        const b = brand.getBoundingClientRect();
        return [...items, cta].some((el) => {
          if (!el) return false;
          const r = el.getBoundingClientRect();
          return r.width > 0 && r.left < b.right && r.right > b.left;
        });
      };
      const tooFull = () => (!!first && list.getBoundingClientRect().height > first.getBoundingClientRect().height * 1.5)
        || inner.scrollWidth > inner.clientWidth + 1 || covered();
      if (header.classList.contains("umbfy-header--logo-center") && items.length > 1) {
        // Start from the server's split each time (the width may have grown), then move it entry by entry
        // until the logo sits in the gap.
        const marked = items.findIndex((li) => li.classList.contains("umbfy-nav__item--split"));
        if (list.dataset.umbfySplit === undefined && marked > 0) list.dataset.umbfySplit = String(marked);
        const origin = Number(list.dataset.umbfySplit || marked);
        const splitAt = (i) => items.forEach((li, j) => li.classList.toggle("umbfy-nav__item--split", j === i));
        if (origin > 0) {
          splitAt(origin);
          for (let step = 1; covered() && step < items.length; step++) {
            const tries = [origin + step, origin - step].filter((i) => i > 0 && i < items.length);
            const fits = tries.find((i) => { splitAt(i); return !covered(); });
            if (fits === undefined) splitAt(origin);
          }
        }
      }
      if (!tooFull()) return;
      header.classList.add("umbfy-header--tight");
      if (tooFull()) header.classList.add("umbfy-header--collapsed");
    });
  };
  fitHeaders();
  if ("ResizeObserver" in window) {
    let pending = false;
    const observer = new ResizeObserver(() => {
      if (pending) return;
      pending = true;
      window.requestAnimationFrame(() => { pending = false; fitHeaders(); });
    });
    document.querySelectorAll(".umbfy-component--header .umbfy-header__inner").forEach((inner) => observer.observe(inner));
  } else {
    window.addEventListener("resize", fitHeaders, { passive: true });
  }
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(fitHeaders);

  /* ------------------------------------------------------------ bottom dock */
  const dock = document.querySelector("[data-umbfy-dock].umbfy-dock--hide-on-scroll");
  if (dock) {
    let lastY = window.scrollY;
    let ticking = false;
    const update = () => {
      ticking = false;
      const y = window.scrollY;
      const nearEnd = window.innerHeight + y >= document.documentElement.scrollHeight - 8;
      // Back when scrolling up, near the top or at the end of the page, while keyboard focus is in it or the menu is open.
      if (y < lastY - 4 || y < 80 || nearEnd || drawerOpen() || dock.querySelector(":focus-visible")) dock.classList.remove("umbfy-dock--hidden");
      else if (y > lastY + 4) dock.classList.add("umbfy-dock--hidden");
      lastY = y;
    };
    window.addEventListener("scroll", () => {
      if (!ticking) {
        ticking = true;
        window.requestAnimationFrame(update);
      }
    }, { passive: true });
    dock.addEventListener("focusin", () => dock.classList.remove("umbfy-dock--hidden"));
  }
})();
