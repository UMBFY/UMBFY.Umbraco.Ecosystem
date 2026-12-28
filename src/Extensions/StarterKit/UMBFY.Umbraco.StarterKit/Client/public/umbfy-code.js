/**
 * Code Block copy buttons for the UMBFY Starter Kit (0.97). No framework.
 *
 * The button copies the code's text exactly as written (the server renders it escaped, one line per span) and says
 * "Copied" for two seconds, also to screen readers through the block's status line. Without scripts the button is
 * hidden by the stylesheet and the code can still be selected.
 */
(() => {
  const fallbackCopy = (text) => {
    const area = document.createElement("textarea");
    area.value = text;
    area.setAttribute("readonly", "");
    area.style.position = "fixed";
    area.style.opacity = "0";
    document.body.appendChild(area);
    area.select();
    let ok = false;
    try {
      ok = document.execCommand("copy");
    } catch {
      ok = false;
    }
    area.remove();
    return ok;
  };

  document.addEventListener("click", async (e) => {
    const button = e.target instanceof Element ? e.target.closest("[data-umbfy-copy]") : null;
    const block = button?.closest(".umbfy-code");
    const code = block?.querySelector("pre code");
    if (!button || !code) return;
    const text = code.textContent ?? "";
    let ok = false;
    try {
      await navigator.clipboard.writeText(text);
      ok = true;
    } catch {
      ok = fallbackCopy(text);
    }
    if (!ok) return;

    const label = button.querySelector(".umbfy-code__copy-label");
    const status = block.querySelector("[data-umbfy-copy-status]");
    const copied = button.getAttribute("data-umbfy-copied") || "Copied";
    const original = label?.dataset.umbfyLabel ?? label?.textContent ?? "";
    if (label) {
      label.dataset.umbfyLabel = original;
      label.textContent = copied;
    }
    if (status) status.textContent = copied;
    button.classList.add("umbfy-code__copy--done");
    window.clearTimeout(Number(button.dataset.umbfyTimer));
    button.dataset.umbfyTimer = String(window.setTimeout(() => {
      if (label) label.textContent = original;
      if (status) status.textContent = "";
      button.classList.remove("umbfy-code__copy--done");
    }, 2000));
  });
})();
