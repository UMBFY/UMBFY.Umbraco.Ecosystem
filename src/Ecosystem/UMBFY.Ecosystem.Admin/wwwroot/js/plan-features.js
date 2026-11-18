// Plan features: warns when a ticked feature (a starter kit) uses features the plan leaves out, and offers to add them.
(() => {
  const form = document.querySelector("form:has([data-kit-warning])");
  if (!form) return;
  const boxes = [...form.querySelectorAll("input[name=SelectedCapabilities]")];
  const byKey = new Map(boxes.map((b) => [b.value, b]));
  const warning = form.querySelector("[data-kit-warning]");
  const text = form.querySelector("[data-kit-warning-text]");
  const restricted = () => form.querySelector("input[name=CapabilityMode][value=selected]")?.checked;

  const missing = () => {
    const result = [];
    for (const box of boxes) {
      if (!box.checked || !box.dataset.requires) continue;
      const needs = box.dataset.requires.split(" ").filter((k) => byKey.has(k) && !byKey.get(k).checked);
      if (needs.length) result.push({ kit: box.dataset.name, needs });
    }
    return result;
  };

  const update = () => {
    const gaps = restricted() ? missing() : [];
    warning.hidden = gaps.length === 0;
    if (!gaps.length) return;
    text.textContent = gaps
      .map((g) => `${g.kit} uses ${g.needs.map((k) => byKey.get(k).dataset.name).join(", ")}, which this plan leaves out.`)
      .join(" ") + " Websites created from the kit would have those parts hidden.";
  };

  form.querySelector("[data-kit-complete]").addEventListener("click", () => {
    for (const gap of missing()) gap.needs.forEach((k) => (byKey.get(k).checked = true));
    update();
  });
  // Ticking a feature means the plan is limited to the ticked features.
  boxes.forEach((b) => b.addEventListener("change", () => {
    const selected = form.querySelector("input[name=CapabilityMode][value=selected]");
    if (b.checked && selected) selected.checked = true;
    update();
  }));
  form.querySelectorAll("input[name=CapabilityMode]").forEach((r) => r.addEventListener("change", update));
  update();
})();
