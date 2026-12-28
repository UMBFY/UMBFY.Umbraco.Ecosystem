/**
 * Gallery lightbox (0.92). Progressive enhancement: without JavaScript each image is a plain link to its large
 * version. With it, a click shows the image over the page in a native modal <dialog> (focus is kept inside, Esc
 * closes it and focus returns to the image clicked), with previous / next buttons, arrow keys, swipe and the caption.
 * Markup: [data-umbfy-lightbox] a[data-umbfy-lightbox-item][href] > img, caption in the figure's <figcaption>.
 */
(() => {
  const galleries = document.querySelectorAll("[data-umbfy-lightbox]");
  if (galleries.length === 0 || typeof HTMLDialogElement !== "function") return;

  // The website's own translations (Translation › Umbfy.Forms); without them the English texts below are used.
  const texts = JSON.parse(document.getElementById("umbfy-texts")?.textContent || "{}");
  let dialog, image, caption, counter, prev, next;
  let items = [];
  let index = 0;
  let opener = null;

  const button = (cls, label, glyph) => {
    const b = document.createElement("button");
    b.type = "button";
    b.className = "umbfy-lightbox__button " + cls;
    b.setAttribute("aria-label", label);
    const span = document.createElement("span");
    span.setAttribute("aria-hidden", "true");
    span.textContent = glyph;
    b.append(span);
    return b;
  };

  const build = () => {
    dialog = document.createElement("dialog");
    dialog.className = "umbfy-lightbox";
    dialog.setAttribute("aria-label", texts.imageViewer ?? "Image viewer");
    const figure = document.createElement("figure");
    figure.className = "umbfy-lightbox__figure";
    image = document.createElement("img");
    image.className = "umbfy-lightbox__image";
    image.decoding = "async";
    caption = document.createElement("figcaption");
    caption.className = "umbfy-lightbox__caption";
    figure.append(image, caption);
    counter = document.createElement("p");
    counter.className = "umbfy-lightbox__counter";
    counter.setAttribute("aria-live", "polite");
    prev = button("umbfy-lightbox__prev", texts.previousImage ?? "Previous image", "‹");
    next = button("umbfy-lightbox__next", texts.nextImage ?? "Next image", "›");
    const close = button("umbfy-lightbox__close", texts.close ?? "Close", "×");
    close.autofocus = true; // the first thing a keyboard or screen reader user lands on
    dialog.append(figure, counter, prev, next, close);
    document.body.append(dialog);

    prev.addEventListener("click", () => show(index - 1));
    next.addEventListener("click", () => show(index + 1));
    close.addEventListener("click", () => dialog.close());
    // A click on the dark backdrop (the dialog itself, outside the image and buttons) closes it.
    dialog.addEventListener("click", (e) => {
      if (e.target === dialog) dialog.close();
    });
    dialog.addEventListener("keydown", (e) => {
      if (items.length < 2) return;
      const rtl = getComputedStyle(dialog).direction === "rtl";
      if (e.key === "ArrowRight" || e.key === "ArrowLeft") {
        e.preventDefault();
        show(index + ((e.key === "ArrowRight") !== rtl ? 1 : -1));
      } else if (e.key === "Home" || e.key === "End") {
        e.preventDefault();
        show(e.key === "Home" ? 0 : items.length - 1);
      }
    });

    // Swipe: a mostly sideways drag of 40px or more.
    let startX = null;
    let startY = 0;
    figure.addEventListener("pointerdown", (e) => {
      startX = e.clientX;
      startY = e.clientY;
    });
    figure.addEventListener("pointerup", (e) => {
      if (startX === null || items.length < 2) return;
      const dx = e.clientX - startX;
      const dy = e.clientY - startY;
      startX = null;
      if (Math.abs(dx) >= 40 && Math.abs(dx) > Math.abs(dy)) show(index + (dx < 0 ? 1 : -1));
    });

    dialog.addEventListener("close", () => {
      image.removeAttribute("src");
      document.documentElement.classList.remove("umbfy-lightbox-open");
      opener?.focus();
      opener = null;
    });
  };

  const show = (i) => {
    index = (i + items.length) % items.length;
    const link = items[index];
    const thumb = link.querySelector("img");
    image.src = link.href;
    image.alt = thumb?.getAttribute("alt") ?? "";
    const text = link.closest("figure")?.querySelector("figcaption")?.textContent?.trim() ?? "";
    caption.textContent = text;
    caption.hidden = text === "";
    const many = items.length > 1;
    prev.hidden = !many;
    next.hidden = !many;
    counter.hidden = !many;
    counter.textContent = many ? `${index + 1} / ${items.length}` : "";
    // Warm the next image so stepping through feels instant.
    if (many) new Image().src = items[(index + 1) % items.length].href;
  };

  galleries.forEach((gallery) => {
    gallery.addEventListener("click", (e) => {
      const link = e.target instanceof Element ? e.target.closest("a[data-umbfy-lightbox-item]") : null;
      // Ctrl / Cmd / Shift / middle click keep the browser's own behaviour (open in a new tab or window).
      if (!link || e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
      e.preventDefault();
      if (!dialog) build();
      items = [...gallery.querySelectorAll("a[data-umbfy-lightbox-item]")];
      opener = link;
      show(items.indexOf(link));
      document.documentElement.classList.add("umbfy-lightbox-open");
      dialog.showModal();
    });
  });
})();
