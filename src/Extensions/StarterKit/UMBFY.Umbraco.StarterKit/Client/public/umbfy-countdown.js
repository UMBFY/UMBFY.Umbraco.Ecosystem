/**
 * Live countdown for UMBFY Countdown blocks (0.93). Progressive enhancement: the server renders the values at
 * request time; this ticks them every second in the units the block shows (data-umbfy-countdown-units: all,
 * no-seconds, days-hours, days) and, at the end, shows the message, hides the block (data-umbfy-countdown-hide)
 * or leaves zeros. Rounding matches CountdownLayout.Split on the server: every unit rounds down, and while time is
 * left the timer never reads all zeros (the smallest unit then shows 1).
 */
(() => {
  const roots = document.querySelectorAll("[data-umbfy-countdown]");
  if (!roots.length) return;

  const SIZES = { days: 86400, hours: 3600, minutes: 60, seconds: 1 };
  const SHOWN = {
    all: ["days", "hours", "minutes", "seconds"],
    "no-seconds": ["days", "hours", "minutes"],
    "days-hours": ["days", "hours"],
    days: ["days"],
  };
  const pad = (n) => String(Math.max(0, n)).padStart(2, "0");

  const split = (ms, units) => {
    const shown = SHOWN[units] || SHOWN.all;
    const seconds = Math.max(0, Math.ceil(ms / 1000));
    let rest = seconds;
    const out = {};
    for (const unit of shown) {
      out[unit] = Math.floor(rest / SIZES[unit]);
      rest %= SIZES[unit];
    }
    if (seconds > 0 && shown.every((unit) => out[unit] === 0)) out[shown[shown.length - 1]] = 1;
    return out;
  };

  const end = (root) => {
    if (root.hasAttribute("data-umbfy-countdown-hide")) {
      const section = root.closest("[data-umbfy-component]");
      if (section) section.hidden = true;
      return;
    }
    const message = root.querySelector("[data-umbfy-countdown-expired]");
    const list = root.querySelector("[data-umbfy-countdown-list]");
    if (message) {
      message.hidden = false;
      if (list) list.hidden = true;
    }
  };

  const tick = (root) => {
    const target = Date.parse(root.getAttribute("data-umbfy-countdown") || "");
    if (Number.isNaN(target)) return false;
    const left = target - Date.now();
    const values = split(left, root.getAttribute("data-umbfy-countdown-units") || "all");
    root.querySelectorAll(".umbfy-countdown__unit").forEach((el) => {
      const unit = el.getAttribute("data-unit");
      const value = el.querySelector("[data-umbfy-countdown-value]");
      if (value && unit && unit in values) value.textContent = pad(values[unit]);
    });
    if (left <= 0) {
      end(root);
      return false;
    }
    return true;
  };

  const live = Array.from(roots).filter((root) => tick(root));
  if (!live.length) return;
  const id = setInterval(() => {
    for (let i = live.length - 1; i >= 0; i--) {
      if (!tick(live[i])) live.splice(i, 1);
    }
    if (!live.length) clearInterval(id);
  }, 1000);
})();
