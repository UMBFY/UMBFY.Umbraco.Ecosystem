// Loaded synchronously in <head> so the stored theme is applied before first paint.
(() => {
  const root = document.documentElement;
  let pref = "system";
  try {
    pref = localStorage.getItem("umbfy-theme") || "system";
  } catch {
    // Storage can be blocked; fall back to the system preference.
  }
  const dark = pref === "dark" || (pref === "system" && window.matchMedia("(prefers-color-scheme: dark)").matches);
  root.dataset.themePref = pref;
  root.dataset.theme = dark ? "dark" : "light";
})();
