/**
 * WAI-ARIA tabs for UMBFY Starter Kit (SK-07; 0.86). No framework dependency.
 * - Click, arrow keys (reversed on right-to-left pages), Home / End.
 * - A link to a panel's id (#billing) opens that tab, also when the hash changes later.
 * - Inactive panels are hidden "until found": the browser's find-in-page reaches them and opens their tab.
 */
(() => {
  const roots = document.querySelectorAll("[data-umbfy-tabs]");
  roots.forEach((root) => {
    const tabs = Array.from(root.querySelectorAll('[role="tab"]'));
    const panels = tabs.map((tab) => document.getElementById(tab.getAttribute("aria-controls")));
    if (!tabs.length) return;

    const select = (index, focus) => {
      tabs.forEach((tab, i) => {
        const selected = i === index;
        tab.setAttribute("aria-selected", selected ? "true" : "false");
        tab.tabIndex = selected ? 0 : -1;
        const panel = panels[i];
        if (!panel) return;
        if (selected) panel.removeAttribute("hidden");
        else panel.setAttribute("hidden", "until-found");
      });
      if (focus) tabs[index]?.focus();
    };

    tabs.forEach((tab, index) => {
      tab.addEventListener("click", () => select(index, true));
      tab.addEventListener("keydown", (e) => {
        const rtl = getComputedStyle(tab).direction === "rtl";
        const forward = rtl ? "ArrowLeft" : "ArrowRight";
        const back = rtl ? "ArrowRight" : "ArrowLeft";
        let next = null;
        if (e.key === forward || e.key === "ArrowDown") next = (index + 1) % tabs.length;
        if (e.key === back || e.key === "ArrowUp") next = (index - 1 + tabs.length) % tabs.length;
        if (e.key === "Home") next = 0;
        if (e.key === "End") next = tabs.length - 1;
        if (next === null) return;
        e.preventDefault();
        select(next, true);
      });
    });

    // Find-in-page found text in a hidden panel: open its tab.
    panels.forEach((panel, index) => panel?.addEventListener("beforematch", () => select(index, false)));

    const fromHash = () => {
      const id = decodeURIComponent(location.hash.slice(1));
      const index = id ? panels.findIndex((panel) => panel?.id === id) : -1;
      if (index >= 0) select(index, false);
    };
    window.addEventListener("hashchange", fromHash);
    fromHash();
  });
})();
