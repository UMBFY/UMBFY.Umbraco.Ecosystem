(() => {
  const root = document.documentElement;
  const media = window.matchMedia("(prefers-color-scheme: dark)");
  const order = ["system", "light", "dark"];
  const labels = { system: "Theme: match system", light: "Theme: light", dark: "Theme: dark" };

  const applyTheme = (pref) => {
    const dark = pref === "dark" || (pref === "system" && media.matches);
    root.dataset.themePref = pref;
    root.dataset.theme = dark ? "dark" : "light";
    document.querySelectorAll("[data-theme-toggle]").forEach((button) => {
      button.setAttribute("aria-label", labels[pref]);
      button.setAttribute("title", labels[pref]);
    });
  };

  const storedPref = () => {
    try {
      return localStorage.getItem("umbfy-theme") || "system";
    } catch {
      return "system";
    }
  };

  applyTheme(storedPref());

  document.querySelectorAll("[data-theme-toggle]").forEach((button) => {
    button.addEventListener("click", () => {
      const next = order[(order.indexOf(root.dataset.themePref || "system") + 1) % order.length];
      try {
        localStorage.setItem("umbfy-theme", next);
      } catch {
        // Not persisted; still applies for this page.
      }
      applyTheme(next);
    });
  });

  // <select data-toggles="#price-fields" data-toggles-when="online"> shows its target only for the
  // listed values, so fields that mean nothing for the current choice are not left on screen to be
  // filled in. Progressive enhancement: without scripting the target stays visible and the server
  // ignores what does not apply.
  document.querySelectorAll("[data-toggles]").forEach((control) => {
    const target = document.querySelector(control.dataset.toggles);
    if (!target) {
      return;
    }
    const shownFor = (control.dataset.togglesWhen || "").split("|").filter(Boolean);
    // An inline display, not the hidden attribute: layout classes set display, and an author rule
    // beats the user agent's [hidden] { display: none }.
    const sync = () => {
      target.style.display = shownFor.includes(control.value) ? "" : "none";
    };
    control.addEventListener("change", sync);
    sync();
  });

  document.querySelectorAll("select[data-autosubmit]").forEach((select) => {
    select.addEventListener("change", () => select.form?.requestSubmit());
  });

  document.addEventListener("submit", (event) => {
    const message = event.submitter?.dataset.confirm || event.target.dataset?.confirm;
    if (message && !window.confirm(message)) {
      event.preventDefault();
    }
  });

  document.querySelectorAll("[data-copy-target]").forEach((button) => {
    button.addEventListener("click", async () => {
      const source = document.querySelector(button.dataset.copyTarget);
      if (!source) {
        return;
      }
      const text = "value" in source ? source.value : source.textContent;
      try {
        await navigator.clipboard.writeText(text);
      } catch {
        // Clipboard needs a secure context; leave the text selected for a manual copy.
        source.select?.();
        return;
      }
      const label = button.querySelector("[data-copy-label]") || button;
      // Remember the real label on the first copy only. Reading it again while "Copied" is showing
      // would capture that instead, and the button would never change back.
      if (button.dataset.copyLabelText === undefined) {
        button.dataset.copyLabelText = label.textContent;
      }
      window.clearTimeout(Number(button.dataset.copyTimer));
      button.classList.add("is-copied");
      label.textContent = "Copied";
      button.dataset.copyTimer = String(
        window.setTimeout(() => {
          label.textContent = button.dataset.copyLabelText;
          button.classList.remove("is-copied");
        }, 1800),
      );
    });
  });

  media.addEventListener("change", () => {
    if ((root.dataset.themePref || "system") === "system") {
      applyTheme("system");
    }
  });

  const shell = document.querySelector("[data-shell]");
  const toggle = document.querySelector("[data-nav-toggle]");
  if (!shell || !toggle) {
    return;
  }

  const backdrop = shell.querySelector("[data-nav-backdrop]");
  const setOpen = (open) => {
    shell.classList.toggle("is-nav-open", open);
    toggle.setAttribute("aria-expanded", open ? "true" : "false");
    if (backdrop) {
      backdrop.hidden = !open;
    }
  };

  toggle.addEventListener("click", () => setOpen(!shell.classList.contains("is-nav-open")));
  shell.querySelectorAll("[data-nav-close]").forEach((el) => el.addEventListener("click", () => setOpen(false)));
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && shell.classList.contains("is-nav-open")) {
      setOpen(false);
      toggle.focus();
    }
  });
})();
