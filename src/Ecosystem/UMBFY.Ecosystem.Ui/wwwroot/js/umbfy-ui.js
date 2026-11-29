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
      const original = label.textContent;
      button.classList.add("is-copied");
      label.textContent = "Copied";
      window.setTimeout(() => {
        label.textContent = original;
        button.classList.remove("is-copied");
      }, 1800);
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
