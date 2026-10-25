/**
 * Click-to-load embeds for the UMBFY Starter Kit (0.96 Map & Location; also used by Safe Embed and HTML Embed). No framework.
 *
 * Markup (rendered by the server): a placeholder [data-umbfy-embed] with a notice, a [data-umbfy-embed-load] button,
 * an "Open in …" link, and a <template data-umbfy-embed-template> holding the allow-listed, sandboxed iframe. Nothing
 * is requested from the third party until the visitor presses the button; then the template's iframe replaces the
 * placeholder and receives focus, so keyboard and screen reader users land on what they asked for.
 *
 * Without JavaScript the template stays inert and the link opens the content on the provider's own site.
 */
(() => {
  const load = (placeholder) => {
    const template = placeholder.querySelector("template[data-umbfy-embed-template]");
    if (!template) return;
    const content = template.content.cloneNode(true);
    const frame = content.querySelector("iframe");
    placeholder.replaceWith(content);
    if (frame) {
      frame.setAttribute("tabindex", "-1");
      frame.focus({ preventScroll: true });
    }
  };

  // HTML Embed (0.101): a Fit content frame takes the height its document reports. Only a message whose source is
  // one of the page's own HTML Embed frames counts, and the height is clamped, so a widget can only size itself.
  window.addEventListener("message", (e) => {
    const data = e.data;
    if (!data || data.type !== "umbfy:html-embed:height" || typeof data.height !== "number") return;
    for (const frame of document.querySelectorAll("iframe[data-umbfy-html-embed]")) {
      if (frame.contentWindow !== e.source) continue;
      const box = frame.closest(".umbfy-embed-frame--auto");
      if (box) box.style.height = Math.min(4000, Math.max(60, Math.ceil(data.height))) + "px";
      break;
    }
  });

  document.addEventListener("click", (e) => {
    const button = e.target instanceof Element ? e.target.closest("[data-umbfy-embed-load]") : null;
    const placeholder = button?.closest("[data-umbfy-embed]");
    if (!placeholder) return;
    e.preventDefault();
    load(placeholder);
  });
})();
