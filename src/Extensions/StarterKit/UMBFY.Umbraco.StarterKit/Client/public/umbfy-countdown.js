/**
 * Live countdown for UMBFY Countdown blocks. Progressive enhancement: server-rendered
 * values show without JS; this only ticks units and swaps in the expired message.
 */
(() => {
  const roots = document.querySelectorAll("[data-umbfy-countdown]");
  if (!roots.length) return;

  const pad = (n) => String(Math.max(0, n)).padStart(2, "0");
  const parts = (ms) => {
    const t = Math.max(0, Math.floor(ms / 1000));
    return { days: Math.floor(t / 86400), hours: Math.floor((t % 86400) / 3600), minutes: Math.floor((t % 3600) / 60), seconds: t % 60 };
  };

  const tick = (root) => {
    const target = Date.parse(root.getAttribute("data-umbfy-countdown") || "");
    if (Number.isNaN(target)) return false;
    const left = target - Date.now();
    const units = root.querySelector("[data-umbfy-countdown-units]");
    const expired = root.querySelector("[data-umbfy-countdown-expired]");
    if (left <= 0) {
      if (units) units.hidden = true;
      if (expired) expired.hidden = false;
      else if (root.getAttribute("data-umbfy-expired") && units) {
        const p = document.createElement("p");
        p.className = "umbfy-countdown__expired";
        p.setAttribute("data-umbfy-countdown-expired", "");
        p.textContent = root.getAttribute("data-umbfy-expired") || "";
        units.replaceWith(p);
      }
      return false;
    }
    const p = parts(left);
    root.querySelectorAll(".umbfy-countdown__unit").forEach((el) => {
      const unit = el.getAttribute("data-unit");
      const value = el.querySelector("[data-umbfy-countdown-value]");
      if (!value || !unit || !(unit in p)) return;
      value.textContent = pad(p[unit]);
    });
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
