import { nothing, svg, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import type { InheritChoice, VisualOption } from "./visual-controls.js";

/**
 * Picture sets for the Visual Choice editor (0.76): each stored value of a drop-down (card type, image position,
 * image shape, card width / height) or a number (grid columns) gets a small wireframe of what it does, so editors
 * pick by sight instead of reading a list. Drawings use classes the editor styles (frame, img, icon, line…) so
 * they follow the backoffice theme.
 */

export interface VisualChoiceSet {
  id: string;
  /** Spoken name of the group (the property label is shown by Umbraco). */
  label: string;
  /** The "Default" tile: what an empty value means. */
  inherit: InheritChoice;
  options: ReadonlyArray<VisualOption>;
  /** Stored values that mean the same as Default (e.g. "auto"); shown as Default. */
  defaultValues?: ReadonlyArray<string>;
}

const W = 60;
const H = 44;
const frame = (cls = "frame") => svg`<rect class=${cls} x="1" y="1" width=${W - 2} height=${H - 2} rx="5" />`;
const line = (x: number, y: number, w: number, cls = "line") => svg`<rect class=${cls} x=${x} y=${y} width=${w} height="3" rx="1.5" />`;
const title = (x: number, y: number, w: number) => line(x, y, w, "line line--title");
const draw = (body: TemplateResult, cls = "") => svg`<svg class="vcd ${cls}" viewBox="0 0 ${W} ${H}" width=${W} height=${H} aria-hidden="true" focusable="false">${body}</svg>`;

/** Text block: a title and two lines starting at (x, y), width w. */
const text = (x: number, y: number, w: number) => svg`${title(x, y, w * 0.7)}${line(x, y + 6, w)}${line(x, y + 11, w * 0.8)}`;

// ------------------------------------------------------------------ card type

const cardTypeStandard = draw(svg`${frame()}<rect class="img" x="1" y="1" width="58" height="17" rx="5" />${text(6, 23, 46)}`);
const cardTypeIcon = draw(svg`${frame()}<rect class="icon-bg" x="6" y="6" width="12" height="12" rx="3" /><circle class="icon" cx="12" cy="12" r="3.2" />${text(6, 23, 46)}`);
const cardTypeImage = draw(svg`${frame()}<rect class="img" x="1" y="1" width="58" height="24" rx="5" />${title(6, 29, 30)}${line(6, 35, 44)}`);
const cardTypeBehind = draw(svg`<rect class="img" x="1" y="1" width="58" height="42" rx="5" /><rect class="shade" x="1" y="18" width="58" height="25" rx="5" />${line(6, 26, 30, "line line--light line--title")}${line(6, 32, 44, "line line--light")}${line(6, 37, 36, "line line--light")}`);
const cardTypeFeatured = draw(svg`${frame("frame frame--accent")}<rect class="img" x="2" y="2" width="56" height="16" rx="4" /><rect class="badge" x="40" y="22" width="14" height="5" rx="2.5" />${text(6, 23, 30)}`);
const cardTypeHorizontal = draw(svg`${frame()}<rect class="img" x="1" y="1" width="22" height="42" rx="5" />${text(28, 12, 26)}`);
const cardTypeMinimal = draw(svg`${title(4, 10, 32)}${line(4, 17, 50)}${line(4, 23, 44)}${line(4, 29, 30)}`);

export const CARD_TYPES: VisualChoiceSet = {
  id: "card-type",
  label: "Card type",
  inherit: { label: "Default", detail: "Follows the grid's style", visual: cardTypeStandard },
  options: [
    { value: "standard", label: "Standard", visual: cardTypeStandard, help: "Image, then text" },
    { value: "icon", label: "Icon", visual: cardTypeIcon, help: "Icon instead of an image" },
    { value: "image", label: "Image", visual: cardTypeImage, help: "Large image, short text" },
    { value: "background-image", label: "Image behind", visual: cardTypeBehind, help: "Text on the photo" },
    { value: "featured", label: "Featured", visual: cardTypeFeatured, help: "Stands out in the grid" },
    { value: "horizontal", label: "Horizontal", visual: cardTypeHorizontal, help: "Image beside the text" },
    { value: "minimal", label: "Minimal", visual: cardTypeMinimal, help: "Text only, no panel" },
  ],
};

// ------------------------------------------------------------------ image position

export const IMAGE_POSITIONS: VisualChoiceSet = {
  id: "image-position",
  label: "Image position",
  inherit: { label: "Default", detail: "From the card type", visual: cardTypeStandard },
  options: [
    { value: "top", label: "Top", visual: cardTypeStandard },
    { value: "start", label: "Left", visual: cardTypeHorizontal, help: "Beside the text when the card is wide enough" },
    {
      value: "end",
      label: "Right",
      visual: draw(svg`${frame()}<rect class="img" x="37" y="1" width="22" height="42" rx="5" />${text(6, 12, 26)}`),
      help: "Beside the text when the card is wide enough",
    },
    { value: "background", label: "Behind text", visual: cardTypeBehind },
  ],
};

// ------------------------------------------------------------------ image shape (aspect ratio)

const ratio = (w: number, h: number) => {
  const scale = Math.min(52 / w, 38 / h);
  const rw = w * scale;
  const rh = h * scale;
  return draw(svg`<rect class="img" x=${(W - rw) / 2} y=${(H - rh) / 2} width=${rw} height=${rh} rx="3" />`);
};

export const ASPECT_RATIOS: VisualChoiceSet = {
  id: "aspect-ratio",
  label: "Image shape",
  inherit: { label: "Auto", detail: "Keeps the layout's shape", visual: draw(svg`<rect class="img img--dashed" x="6" y="6" width="48" height="32" rx="3" />`) },
  defaultValues: ["auto"],
  options: [
    { value: "16-9", label: "Wide", help: "16:9", visual: ratio(16, 9) },
    { value: "21-9", label: "Cinema", help: "21:9", visual: ratio(21, 9) },
    { value: "3-2", label: "Photo", help: "3:2", visual: ratio(3, 2) },
    { value: "4-3", label: "Classic", help: "4:3", visual: ratio(4, 3) },
    { value: "1-1", label: "Square", help: "1:1", visual: ratio(1, 1) },
    { value: "3-4", label: "Portrait", help: "3:4", visual: ratio(3, 4) },
  ],
};

// ------------------------------------------------------------------ width / height in the grid

const cells = (span: number, cols = 3) => {
  const gap = 3;
  const cw = (52 - gap * (cols - 1)) / cols;
  const parts = [];
  for (let i = 0; i < cols; i++) {
    const x = 4 + i * (cw + gap);
    parts.push(svg`<rect class=${i < span ? "cell cell--on" : "cell"} x=${x} y="12" width=${cw} height="20" rx="2" />`);
  }
  if (span > 1) parts.push(svg`<rect class="cell cell--on" x="4" y="12" width=${span * cw + (span - 1) * gap} height="20" rx="2" />`);
  return draw(svg`${parts}`);
};

export const CARD_WIDTHS: VisualChoiceSet = {
  id: "card-width",
  label: "Width",
  inherit: { label: "Default", detail: "One column", visual: cells(1) },
  defaultValues: ["1"],
  options: [
    { value: "2", label: "2 columns", visual: cells(2) },
    { value: "3", label: "3 columns", visual: cells(3) },
  ],
};

/** A 3 × 2 grid whose first card is one row high, or two. */
const rows = (span: number) =>
  draw(svg`
    <rect class="cell cell--on" x="4" y="4" width="16" height=${span > 1 ? 36 : 16} rx="2" />
    ${span > 1 ? null : svg`<rect class="cell" x="4" y="24" width="16" height="16" rx="2" />`}
    <rect class="cell" x="22" y="4" width="16" height="16" rx="2" /><rect class="cell" x="40" y="4" width="16" height="16" rx="2" />
    <rect class="cell" x="22" y="24" width="16" height="16" rx="2" /><rect class="cell" x="40" y="24" width="16" height="16" rx="2" />`);

export const CARD_HEIGHTS: VisualChoiceSet = {
  id: "card-height",
  label: "Height",
  inherit: { label: "Default", detail: "One row", visual: rows(1) },
  defaultValues: ["1"],
  options: [{ value: "2", label: "2 rows", visual: rows(2), help: "Tall card (bento layout)" }],
};

// ------------------------------------------------------------------ grid columns (a number)

const columns = (n: number) => {
  const gap = 2;
  const cw = (52 - gap * (n - 1)) / n;
  return draw(svg`${Array.from({ length: n }, (_, i) => svg`<rect class="cell cell--on" x=${4 + i * (cw + gap)} y="10" width=${cw} height="24" rx="2" />`)}`);
};

export const GRID_COLUMNS: VisualChoiceSet = {
  id: "columns",
  label: "Columns",
  inherit: { label: "Default", detail: "3 per row", visual: columns(3) },
  options: [1, 2, 3, 4, 5, 6].map((n) => ({ value: String(n), label: n === 1 ? "1 column" : `${n} columns`, visual: columns(n) })),
};

// ------------------------------------------------------------------ section and builder settings (0.77)

/**
 * A set whose first option is what an empty value renders (the renderers fall back to it), so that option is the
 * Default tile and is not repeated.
 */
const firstIsDefault = (id: string, label: string, options: VisualOption[]): VisualChoiceSet => ({
  id,
  label,
  inherit: { label: "Default", detail: options[0].label, visual: options[0].visual },
  defaultValues: [options[0].value],
  options: options.slice(1),
});

/** Two columns side by side, the first `left` parts of `total` wide. */
const split = (left: number, total: number) => {
  const gap = 3;
  const lw = ((52 - gap) * left) / total;
  return draw(svg`<rect class="cell cell--on" x="4" y="8" width=${lw} height="28" rx="2" /><rect class="cell" x=${4 + lw + gap} y="8" width=${52 - gap - lw} height="28" rx="2" />`);
};

export const COLUMN_RATIOS: VisualChoiceSet = firstIsDefault("column-ratio", "Column widths", [
  { value: "50-50", label: "Half and half", help: "50 / 50", visual: split(1, 2) },
  { value: "33-67", label: "Narrow left", help: "33 / 67", visual: split(1, 3) },
  { value: "67-33", label: "Wide left", help: "67 / 33", visual: split(2, 3) },
  { value: "25-75", label: "Slim left", help: "25 / 75", visual: split(1, 4) },
  { value: "75-25", label: "Slim right", help: "75 / 25", visual: split(3, 4) },
]);

/** Text beside an image `media` parts of (text + media) wide; full stacks the image under the text. */
const mediaBeside = (text: number, media: number) => {
  const gap = 4;
  const tw = ((52 - gap) * text) / (text + media);
  return draw(svg`${title(4, 12, tw * 0.75)}${line(4, 18, tw)}${line(4, 24, tw * 0.85)}<rect class="img" x=${4 + tw + gap} y="6" width=${52 - gap - tw} height="32" rx="3" />`);
};

export const MEDIA_WIDTHS: VisualChoiceSet = {
  id: "media-width",
  label: "Media width",
  inherit: { label: "Default", detail: "Half and half", visual: mediaBeside(1, 1) },
  defaultValues: ["default"],
  options: [
    { value: "narrow", label: "Narrow", help: "Smaller image", visual: mediaBeside(2, 1) },
    { value: "wide", label: "Wide", help: "Larger image", visual: mediaBeside(1, 1.5) },
    { value: "full", label: "Full width", help: "Image under the text", visual: draw(svg`${title(4, 5, 30)}${line(4, 11, 44)}<rect class="img" x="4" y="17" width="52" height="23" rx="3" />`) },
  ],
};

/** Footer columns: widths in parts, the wide one highlighted. */
const footerColumns = (parts: number[]) => {
  const gap = 3;
  const unit = (52 - gap * (parts.length - 1)) / parts.reduce((a, b) => a + b, 0);
  let x = 4;
  return draw(svg`${parts.map((p) => {
    const w = p * unit;
    const cell = svg`<rect class=${p > 1 ? "cell cell--on" : "cell"} x=${x} y="10" width=${w} height="24" rx="2" />`;
    x += w + gap;
    return cell;
  })}`);
};

export const FOOTER_COLUMN_WIDTHS: VisualChoiceSet = firstIsDefault("footer-columns", "Column widths", [
  { value: "equal", label: "Equal", visual: footerColumns([1, 1, 1, 1]) },
  { value: "wide-first", label: "Wide first", help: "Logo or intro first", visual: footerColumns([2, 1, 1, 1]) },
  { value: "wide-middle", label: "Wide middle", visual: footerColumns([1, 2, 1]) },
  { value: "wide-last", label: "Wide last", help: "e.g. a sign-up form", visual: footerColumns([1, 1, 2]) },
]);

/** A phone with blocks laid out as `kind`. */
const phone = (kind: "stack" | "two" | "center") => {
  const body =
    kind === "two"
      ? svg`<rect class="cell cell--on" x="20" y="7" width="9" height="13" rx="1.5" /><rect class="cell cell--on" x="31" y="7" width="9" height="13" rx="1.5" /><rect class="cell cell--on" x="20" y="23" width="9" height="13" rx="1.5" /><rect class="cell cell--on" x="31" y="23" width="9" height="13" rx="1.5" />`
      : kind === "center"
        ? svg`${[8, 17, 26].map((y) => svg`<rect class="cell cell--on" x="23" y=${y} width="14" height="6" rx="1.5" />`)}<rect class="line" x="24" y="35" width="12" height="2" rx="1" />`
        : svg`${[7, 17, 27].map((y) => svg`<rect class="cell cell--on" x="20" y=${y} width="20" height="8" rx="1.5" />`)}`;
  return draw(svg`<rect class="frame" x="17" y="2" width="26" height="40" rx="4" />${body}`);
};

export const FOOTER_PHONE_LAYOUTS: VisualChoiceSet = firstIsDefault("footer-phone", "On phones", [
  { value: "stack", label: "One column", visual: phone("stack") },
  { value: "two", label: "Two columns", visual: phone("two") },
  { value: "center", label: "Centred", visual: phone("center") },
]);

/** Text lines aligned in a column. */
const aligned = (where: "start" | "center" | "end") => {
  const at = (w: number) => (where === "start" ? 8 : where === "end" ? 52 - w : 30 - w / 2);
  return draw(svg`<rect class="cell" x="4" y="4" width="52" height="36" rx="3" />${title(at(26), 12, 26)}${line(at(36), 19, 36)}${line(at(30), 26, 30)}`);
};

export const ITEM_ALIGNMENTS: VisualChoiceSet = firstIsDefault("item-align", "Alignment", [
  { value: "start", label: "Left", visual: aligned("start") },
  { value: "center", label: "Centre", visual: aligned("center") },
  { value: "end", label: "Right", visual: aligned("end") },
]);

/** A header bar over a page: full width, or floating inset with round corners. */
const headerBar = (opts: { floating?: boolean; height?: number; edge?: "none" | "line" | "shadow" }) => {
  const h = opts.height ?? 11;
  const x = opts.floating ? 6 : 1;
  const y = opts.floating ? 4 : 1;
  const w = opts.floating ? 48 : 58;
  const edge =
    opts.edge === "line"
      ? svg`<rect class="accent-line" x=${x} y=${y + h} width=${w} height="1.4" />`
      : opts.edge === "shadow"
        ? svg`<rect class="shade-soft" x=${x} y=${y + h} width=${w} height="4" />`
        : null;
  const mid = y + h / 2 - 1.5;
  return draw(svg`${frame("frame frame--page")}${edge}<rect class=${opts.floating ? "bar bar--float" : "bar"} x=${x} y=${y} width=${w} height=${h} rx=${opts.floating ? 4 : 5} />
    <rect class="line line--title" x=${x + 4} y=${mid} width="10" height="3" rx="1.5" />${[0, 1, 2].map((i) => svg`<rect class="line" x=${x + w - 26 + i * 8} y=${mid} width="6" height="3" rx="1.5" />`)}
    ${line(8, 30, 30)}${line(8, 36, 40)}`);
};

export const HEADER_SHAPES: VisualChoiceSet = firstIsDefault("header-shape", "Shape", [
  { value: "standard", label: "Full width", visual: headerBar({}) },
  { value: "floating", label: "Floating", help: "Inset bar with round corners", visual: headerBar({ floating: true }) },
]);

export const HEADER_HEIGHTS: VisualChoiceSet = firstIsDefault("header-height", "Height", [
  { value: "standard", label: "Standard", visual: headerBar({}) },
  { value: "compact", label: "Compact", visual: headerBar({ height: 7 }) },
  { value: "tall", label: "Tall", visual: headerBar({ height: 16 }) },
]);

export const HEADER_EDGES: VisualChoiceSet = firstIsDefault("header-edge", "Bottom edge", [
  { value: "none", label: "None", visual: headerBar({}) },
  { value: "line", label: "Line", visual: headerBar({ edge: "line" }) },
  { value: "shadow", label: "Shadow", visual: headerBar({ edge: "shadow" }) },
]);

/** Form fields: n field rows and a button at (x, y), width w. */
const fields = (x: number, y: number, w: number, n = 3) =>
  svg`${Array.from({ length: n }, (_, i) => svg`<rect class="field" x=${x} y=${y + i * 7} width=${w} height="5" rx="1.5" />`)}<rect class="button" x=${x} y=${y + n * 7} width=${Math.min(16, w)} height="5" rx="2.5" />`;

export const CONTACT_FORM_STYLES: VisualChoiceSet = firstIsDefault("contact-form", "Style", [
  { value: "stacked", label: "Stacked", help: "Intro above the form", visual: draw(svg`${title(14, 3, 22)}${line(14, 8, 32)}${fields(14, 14, 32)}`) },
  { value: "split", label: "Split", help: "Intro beside the form", visual: draw(svg`${text(4, 10, 20)}${fields(30, 6, 26)}`) },
  { value: "card", label: "Card", help: "Form in a panel", visual: draw(svg`${frame()}${title(10, 5, 22)}${fields(10, 11, 40)}`) },
]);

/** An email field with its button, from x, width w. */
const signup = (x: number, y: number, w: number) =>
  svg`<rect class="field" x=${x} y=${y} width=${w - 14} height="6" rx="2" /><rect class="button" x=${x + w - 12} y=${y} width="12" height="6" rx="3" />`;

export const NEWSLETTER_STYLES: VisualChoiceSet = firstIsDefault("newsletter", "Style", [
  { value: "stacked", label: "Stacked", help: "Centred, field below", visual: draw(svg`${title(17, 9, 26)}${line(12, 15, 36)}${signup(10, 25, 40)}`) },
  { value: "inline", label: "Inline", help: "Text beside the field", visual: draw(svg`${title(4, 15, 18)}${line(4, 21, 22)}${signup(30, 17, 26)}`) },
  { value: "card", label: "Card", help: "In a panel", visual: draw(svg`${frame()}${title(8, 10, 26)}${line(8, 16, 36)}${signup(8, 26, 44)}`) },
  { value: "banner", label: "Banner", help: "Full-width strip", visual: draw(svg`<rect class="img" x="1" y="10" width="58" height="24" rx="3" />${line(6, 16, 20, "line line--light line--title")}${line(6, 22, 16, "line line--light")}<rect class="field field--light" x="30" y="17" width="16" height="6" rx="2" /><rect class="button" x="47" y="17" width="9" height="6" rx="3" />`) },
]);

// ------------------------------------------------------------------ newsletter name fields

/** The signup form with `n` name fields above the e-mail row, so the extra asking is visible. */
const nameFields = (n: number) => {
  const rows = Array.from({ length: n }, (_, i) =>
    svg`<rect class="field" x=${n === 2 ? 8 + i * 25 : 8} y="10" width=${n === 2 ? 22 : 44} height="6" rx="2" />`);
  return draw(svg`${rows}${signup(8, 22, 44)}${line(8, 33, 30)}`);
};

export const NEWSLETTER_NAME_FIELDS: VisualChoiceSet = {
  id: "newsletter-names",
  label: "Name fields",
  inherit: { label: "Default", detail: "E-mail only", visual: nameFields(0) },
  defaultValues: ["No name"],
  options: [
    { value: "First name", label: "First name", help: "One name field", visual: nameFields(1) },
    { value: "First and last name", label: "First and last", help: "Two name fields", visual: nameFields(2) },
  ],
};

// ------------------------------------------------------------------ mega menu

/** A dropped menu panel under a bar, split into `n` columns (0 draws the automatic flow). */
const megaPanel = (n: number) => {
  const cols = n || 3;
  const gap = 2;
  const cw = (52 - gap * (cols - 1)) / cols;
  return draw(svg`<rect class="cell" x="4" y="4" width="52" height="6" rx="2" />
    ${frame()}
    ${Array.from({ length: cols }, (_, i) => {
      const x = 4 + i * (cw + gap);
      return svg`<rect class="cell cell--on" x=${x} y="14" width=${cw} height="4" rx="1.5" />
        ${[21, 26, 31].slice(0, n === 0 && i === 2 ? 2 : 3).map((y) => line(x, y, cw))}`;
    })}`);
};

export const MEGA_MENU_COLUMNS: VisualChoiceSet = {
  id: "mega-columns",
  label: "Columns",
  inherit: { label: "Default", detail: "Automatic", visual: megaPanel(0) },
  defaultValues: ["Automatic"],
  options: [
    { value: "2 columns", label: "Two", help: "Two columns", visual: megaPanel(2) },
    { value: "3 columns", label: "Three", help: "Three columns", visual: megaPanel(3) },
    { value: "4 columns", label: "Four", help: "Four columns", visual: megaPanel(4) },
  ],
};

export const MEGA_MENU_WIDTHS: VisualChoiceSet = {
  id: "mega-width",
  label: "Width",
  inherit: {
    label: "Default",
    detail: "Aligned to the page",
    visual: draw(svg`<rect class="cell" x="4" y="4" width="52" height="6" rx="2" /><rect class="frame" x="10" y="13" width="40" height="27" rx="3" />${[18, 24, 30].map((y) => line(14, y, 32))}`),
  },
  defaultValues: ["Aligned to the page"],
  options: [
    {
      value: "Full width",
      label: "Full width",
      help: "Edge to edge",
      visual: draw(svg`<rect class="cell" x="4" y="4" width="52" height="6" rx="2" /><rect class="frame" x="0" y="13" width="60" height="27" rx="0" />${[18, 24, 30].map((y) => line(5, y, 50))}`),
    },
  ],
};

// ------------------------------------------------------------------ spacer

/** Two blocks of content with `h` units of empty space between them. */
const spacerGap = (h: number) => {
  const top = 21 - h / 2;
  return draw(svg`<rect class="cell" x="4" y=${top - 12} width="52" height="12" rx="2" />
    <rect class="cell" x="4" y=${top + h} width="52" height="12" rx="2" />
    <rect class="field" x="26" y=${top + h / 2 - 1.5} width="8" height="3" rx="1.5" />`);
};

export const SPACER_SIZES: VisualChoiceSet = {
  id: "spacer-size",
  label: "Space",
  inherit: { label: "Default", detail: "Medium", visual: spacerGap(10) },
  defaultValues: ["medium"],
  options: [
    { value: "small", label: "Small", help: "A short break", visual: spacerGap(5) },
    { value: "large", label: "Large", help: "A clear break", visual: spacerGap(15) },
    { value: "extra-large", label: "Extra large", help: "A full pause", visual: spacerGap(20) },
  ],
};

/** Three logo marks in a row (a circle and a word mark each), in the given classes, `h` units tall. */
const logos = (cls: [string, string, string], h = 8) => {
  const y = 22 - h / 2;
  return draw(svg`${[0, 1, 2].map((i) => {
    const x = 3 + i * 19;
    return svg`<circle class=${cls[i]} cx=${x + h / 2} cy="22" r=${h / 2} /><rect class=${cls[i]} x=${x + h + 1.5} y=${y + h * 0.25} width=${15 - h} height=${h * 0.5} rx="1" />`;
  })}`);
};

export const LOGO_COLOURS: VisualChoiceSet = firstIsDefault("logo-colour", "Logo colour", [
  { value: "greyscale", label: "Greyscale", help: "Colour on hover", visual: logos(["line", "line", "line"]) },
  { value: "colour", label: "Full colour", help: "As uploaded", visual: logos(["icon", "badge", "button"]) },
  { value: "mono", label: "One colour", help: "Text colour", visual: logos(["line line--title", "line line--title", "line line--title"]) },
]);

export const LOGO_SIZES: VisualChoiceSet = firstIsDefault("logo-size", "Logo size", [
  { value: "medium", label: "Medium", visual: logos(["line line--title", "line line--title", "line line--title"], 8) },
  { value: "small", label: "Small", visual: logos(["line line--title", "line line--title", "line line--title"], 5) },
  { value: "large", label: "Large", visual: logos(["line line--title", "line line--title", "line line--title"], 11) },
]);

/** Two people side by side: a photo in the given shape (w × h, corner radius r) above a name and a role. */
const people = (w: number, h: number, r: number) => {
  const y = Math.max(2, 26 - h);
  return draw(svg`${[0, 1].map((i) => {
    const x = 15 + i * 30 - w / 2;
    return svg`<rect class="img" x=${x} y=${y} width=${w} height=${h} rx=${r} />${line(15 + i * 30 - 9, 31, 18, "line line--title")}${line(15 + i * 30 - 7, 37, 14)}`;
  })}`);
};

export const PHOTO_SHAPES: VisualChoiceSet = firstIsDefault("photo-shape", "Photo shape", [
  { value: "square", label: "Square", help: "1:1", visual: people(20, 20, 3) },
  { value: "portrait", label: "Portrait", help: "Taller, 4:5", visual: people(18, 23, 3) },
  { value: "round", label: "Round", help: "Circle", visual: people(20, 20, 10) },
]);

/** Two list rows: an icon in the given background (none, circle or rounded square) beside a title and a line. */
const iconRows = (bg: "none" | "circle" | "square") => draw(svg`${[10, 28].map((y) => svg`${
  bg === "circle" ? svg`<circle class="icon-bg" cx="11" cy=${y + 3} r="7" />` : bg === "square" ? svg`<rect class="icon-bg" x="4" y=${y - 4} width="14" height="14" rx="3.5" />` : svg``
}<circle class="icon" cx="11" cy=${y + 3} r="3" />${title(23, y, 24)}${line(23, y + 6, 32)}`)}`);

export const ICON_STYLES: VisualChoiceSet = firstIsDefault("icon-style", "Icon style", [
  { value: "plain", label: "Plain", help: "The icon on its own", visual: iconRows("none") },
  { value: "circle", label: "Circle", help: "In a tinted circle", visual: iconRows("circle") },
  { value: "square", label: "Square", help: "In a tinted square", visual: iconRows("square") },
]);

// ------------------------------------------------------------------ theme design language (V1 issue #434)
//
// The Theme Designer's own drop-downs. These set the look of every band and every button on the site, so they
// are picked by sight like a block's settings: the same Visual Choice editor, the same tiles, the same Default
// tile meaning "follow the theme".

/** A band with text inside it: `pad` of space above and below, `gap` between the lines. */
const band = (pad: number, gap = 6, extra = "") =>
  draw(svg`<rect class=${"cell" + (extra === "on" ? " cell--on" : "")} x="2" y=${pad} width="56" height=${H - pad * 2} rx="3" />
    ${title(10, pad + 4, 28)}${line(10, pad + 4 + gap, 40)}`);

export const SECTION_PADDINGS: VisualChoiceSet = {
  id: "section-space",
  label: "Padding",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(8) },
  options: [
    { value: "none", label: "None", help: "Edge to edge", visual: band(1) },
    { value: "compact", label: "Compact", visual: band(5) },
    { value: "comfortable", label: "Comfortable", visual: band(8) },
    { value: "spacious", label: "Spacious", visual: band(12) },
    { value: "extra", label: "Extra", visual: band(16) },
  ],
};

export const SECTION_GAPS: VisualChoiceSet = {
  id: "section-gap",
  label: "Inner spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6, 8) },
  options: [
    { value: "none", label: "None", help: "No space between them", visual: band(6, 4) },
    { value: "tight", label: "Tight", visual: band(6, 7) },
    { value: "normal", label: "Normal", visual: band(6, 11) },
    { value: "relaxed", label: "Relaxed", visual: band(6, 16) },
  ],
};

/** A band whose corners are `r` round. */
const corners = (r: number) => draw(svg`<rect class="cell cell--on" x="3" y="6" width="54" height="32" rx=${r} />`);

export const SECTION_CORNERS: VisualChoiceSet = {
  id: "section-corners",
  label: "Corners",
  inherit: { label: "Default", detail: "Follows the theme", visual: corners(5) },
  options: [
    { value: "square", label: "Square", visual: corners(0) },
    { value: "small", label: "Small", visual: corners(3) },
    { value: "rounded", label: "Rounded", visual: corners(7) },
    { value: "large", label: "Large", visual: corners(13) },
  ],
};

/** A band with a shadow of the given depth under it. */
const shadow = (depth: number) =>
  draw(svg`${depth > 0 ? svg`<rect class="shade-soft" x=${4 + depth / 2} y=${8 + depth} width="52" height="30" rx="4" />` : svg``}
    <rect class="cell" x="4" y="8" width="52" height="30" rx="4" />`);

export const SECTION_SHADOWS: VisualChoiceSet = {
  id: "section-shadow",
  label: "Shadow",
  inherit: { label: "Default", detail: "Follows the theme", visual: shadow(2) },
  options: [
    { value: "none", label: "None", visual: shadow(0) },
    { value: "soft", label: "Soft", visual: shadow(2) },
    { value: "medium", label: "Medium", visual: shadow(4) },
    { value: "strong", label: "Strong", visual: shadow(7) },
  ],
};

/** A band framed by a border `w` thick. */
const framed = (w: number) =>
  draw(svg`<rect class="cell" x=${3 + w / 2} y=${6 + w / 2} width=${54 - w} height=${32 - w} rx="4"
    style=${w === 0 ? "stroke:none" : `stroke-width:${w}`} />`);

export const BORDER_WIDTHS: VisualChoiceSet = {
  id: "border-width",
  label: "Border",
  inherit: { label: "Default", detail: "Follows the theme", visual: framed(1) },
  options: [
    { value: "none", label: "None", visual: framed(0) },
    { value: "thin", label: "Thin", visual: framed(1) },
    { value: "medium", label: "Medium", visual: framed(2.5) },
    { value: "thick", label: "Thick", visual: framed(4.5) },
  ],
};

/** A heading with its eyebrow above or below it, optionally with a short rule. */
const eyebrow = (where: "above" | "below", rule?: "above" | "below") => {
  const eyeY = where === "above" ? 10 : 30;
  const headY = where === "above" ? 22 : 12;
  const ruleY = rule === "above" ? eyeY - 5 : eyeY + 7;
  return draw(svg`${frame("frame frame--page")}
    ${rule ? svg`<rect class="accent-line" x="10" y=${ruleY} width="14" height="2" rx="1" />` : svg``}
    <rect class="line line--title" x="10" y=${eyeY} width="16" height="3" rx="1.5" style="fill:var(--uui-color-selected)" />
    ${title(10, headY, 34)}${line(10, headY + 7, 40)}`);
};

export const EYEBROW_POSITIONS: VisualChoiceSet = {
  id: "eyebrow-position",
  label: "Eyebrow position",
  inherit: { label: "Default", detail: "Above the heading", visual: eyebrow("above") },
  options: [
    { value: "above", label: "Above", visual: eyebrow("above") },
    { value: "below", label: "Below", help: "Under the heading", visual: eyebrow("below") },
  ],
};

export const EYEBROW_RULES: VisualChoiceSet = {
  id: "eyebrow-rule",
  label: "Eyebrow rule",
  inherit: { label: "Default", detail: "No rule", visual: eyebrow("above") },
  options: [
    { value: "none", label: "None", visual: eyebrow("above") },
    { value: "above", label: "Above", help: "A short rule over the eyebrow", visual: eyebrow("above", "above") },
    { value: "below", label: "Below", help: "A short rule under the eyebrow", visual: eyebrow("above", "below") },
  ],
};

/** A button drawn the way the style paints it. */
const button = (opts: { kind?: "solid" | "outline" | "ghost" | "link"; r?: number; w?: number; h?: number }) => {
  const w = opts.w ?? 34;
  const h = opts.h ?? 14;
  const x = (W - w) / 2;
  const y = (H - h) / 2;
  const kind = opts.kind ?? "solid";
  const label = svg`<rect class=${kind === "solid" ? "line line--light line--title" : "line line--title"}
    x=${x + w / 2 - 8} y=${y + h / 2 - 1.5} width="16" height="3" rx="1.5" />`;
  const shell =
    kind === "solid"
      ? svg`<rect class="button" x=${x} y=${y} width=${w} height=${h} rx=${opts.r ?? 4} />`
      : kind === "outline"
        ? svg`<rect class="field" x=${x} y=${y} width=${w} height=${h} rx=${opts.r ?? 4}
            style="stroke:var(--uui-color-selected);stroke-width:1.5" />`
        : kind === "ghost"
          ? svg`<rect class="icon-bg" x=${x} y=${y} width=${w} height=${h} rx=${opts.r ?? 4} />`
          : svg`<rect class="accent-line" x=${x + w / 2 - 8} y=${y + h / 2 + 3} width="16" height="1.4" rx=".7" />`;
  return draw(svg`${shell}${label}`);
};

export const BUTTON_KINDS: VisualChoiceSet = {
  id: "button-kind",
  label: "Base",
  inherit: { label: "Default", detail: "Follows the Base Button", visual: button({}) },
  options: [
    { value: "solid", label: "Solid", help: "Filled with the colour scheme", visual: button({ kind: "solid" }) },
    { value: "outline", label: "Outline", help: "Its edge only", visual: button({ kind: "outline" }) },
    { value: "ghost", label: "Ghost", help: "Shows on hover", visual: button({ kind: "ghost" }) },
    { value: "link", label: "Link", help: "Reads as text", visual: button({ kind: "link" }) },
  ],
};

export const BUTTON_CORNERS: VisualChoiceSet = {
  id: "button-corners",
  label: "Corners",
  inherit: { label: "Default", detail: "Follows the theme", visual: button({ r: 4 }) },
  options: [
    { value: "square", label: "Square", visual: button({ r: 0 }) },
    { value: "rounded", label: "Rounded", visual: button({ r: 4 }) },
    { value: "pill", label: "Pill", visual: button({ r: 7 }) },
  ],
};

export const BUTTON_PADDINGS: VisualChoiceSet = {
  id: "button-padding",
  label: "Padding",
  inherit: { label: "Default", detail: "Follows the theme", visual: button({}) },
  options: [
    { value: "compact", label: "Compact", visual: button({ w: 26, h: 10 }) },
    { value: "normal", label: "Normal", visual: button({ w: 34, h: 14 }) },
    { value: "roomy", label: "Roomy", visual: button({ w: 44, h: 20 }) },
  ],
};

export const BUTTON_MOBILE_WIDTHS: VisualChoiceSet = {
  id: "button-mobile-width",
  label: "Width on mobile",
  inherit: { label: "Default", detail: "As wide as its label", visual: button({ w: 34 }) },
  options: [
    { value: "auto", label: "As its label", visual: button({ w: 34 }) },
    { value: "full", label: "Full width", help: "Spans its container", visual: button({ w: 54 }) },
  ],
};

/** Every set by its id (the data type's `visual` setting). */
// ------------------------------------------------------------------ theme geometry, space and text (V1 issue #434)
//
// The rest of the Theme Designer's drop-downs that have something to draw. Each one reuses a helper from the set
// above, so a corner is drawn the same way wherever corners are chosen. Sets whose values are words with nothing
// to draw (a colour scheme id, a font name, where fonts are hosted) stay plain drop-downs on purpose.

/**
 * The corner options a set offers. The id and label stay written out at each set, so a reader (and the test that
 * holds the pictures in step with the theme's drop-downs) can see every picture set's id in this file.
 */
const cornerOptions = (values: ReadonlyArray<[string, string, number]>): VisualOption[] =>
  values.map(([value, label, r]) => ({ value, label, visual: corners(r) }));

const cornerInherit = { label: "Default", detail: "Follows the theme", visual: corners(5) };

/** "leaf" rounds one diagonal pair only, so it needs a path rather than a rounded rect. */
const leaf = () =>
  draw(svg`<path class="cell cell--on" d="M15 6 H57 V32 Q57 38 51 38 H9 V12 Q9 6 15 6 Z" />`);

const CORNER_STEPS: ReadonlyArray<[string, string, number]> = [
  ["sharp", "Sharp", 0],
  ["subtle", "Subtle", 2],
  ["soft", "Soft", 5],
  ["rounded", "Rounded", 9],
  ["extra", "Extra", 14],
  ["pill", "Pill", 16],
];

export const THEME_CORNERS: VisualChoiceSet = {
  id: "theme-corners",
  label: "Corners",
  inherit: cornerInherit,
  options: cornerOptions(CORNER_STEPS),
};

export const THEME_ELEMENT_CORNERS: VisualChoiceSet = {
  id: "element-corners",
  label: "Corners",
  inherit: cornerInherit,
  options: [
    ...cornerOptions(CORNER_STEPS),
    { value: "leaf", label: "Leaf", help: "Two corners rounded", visual: leaf() },
  ],
};

export const THEME_INPUT_CORNERS: VisualChoiceSet = {
  id: "input-corners",
  label: "Field corners",
  inherit: cornerInherit,
  options: cornerOptions(CORNER_STEPS.filter(([value]) => value !== "extra")),
};

export const THEME_MENU_CORNERS: VisualChoiceSet = {
  id: "menu-corners",
  label: "Menu corners",
  inherit: cornerInherit,
  options: cornerOptions(CORNER_STEPS.filter(([value]) => value !== "pill")),
};

export const THEME_SHADOW_STRENGTHS: VisualChoiceSet = {
  id: "shadow-strength",
  label: "Shadow",
  inherit: { label: "Default", detail: "Follows the theme", visual: shadow(2) },
  options: [
    { value: "none", label: "None", visual: shadow(0) },
    { value: "subtle", label: "Subtle", visual: shadow(2) },
    { value: "strong", label: "Strong", visual: shadow(6) },
  ],
};

export const THEME_SHADOW_PRESETS: VisualChoiceSet = {
  id: "shadow-preset",
  label: "Shadow",
  inherit: { label: "Default", detail: "Follows the theme", visual: shadow(3) },
  options: [
    { value: "none", label: "None", visual: shadow(0) },
    { value: "subtle", label: "Subtle", visual: shadow(1) },
    { value: "soft", label: "Soft", visual: shadow(3) },
    { value: "elevated", label: "Elevated", visual: shadow(5) },
    { value: "floating", label: "Floating", visual: shadow(7) },
    { value: "strong", label: "Strong", visual: shadow(9) },
  ],
};

/** Three lines of text drawn `weight` thick. */
const weight = (thickness: number) =>
  draw(svg`${[12, 22, 32].map((y, i) =>
    svg`<rect class="line line--title" x="8" y=${y} width=${i === 2 ? 30 : 44} height=${thickness} rx=${thickness / 2} />`)}`);

export const THEME_BODY_WEIGHTS: VisualChoiceSet = {
  id: "body-weight",
  label: "Body weight",
  inherit: { label: "Default", detail: "Follows the theme", visual: weight(3) },
  options: [
    { value: "light", label: "Light", visual: weight(2) },
    { value: "regular", label: "Regular", visual: weight(3) },
    { value: "medium", label: "Medium", visual: weight(4.5) },
  ],
};

export const THEME_TEXT_WEIGHTS: VisualChoiceSet = {
  id: "text-weight",
  label: "Weight",
  inherit: { label: "Default", detail: "Follows the theme", visual: weight(3.5) },
  options: [
    { value: "regular", label: "Regular", visual: weight(3) },
    { value: "semibold", label: "Semibold", visual: weight(4.5) },
    { value: "bold", label: "Bold", visual: weight(6) },
  ],
};

// ------------------------------------------------------------------ font library (V1 issue #434)

/** A screen: a font already on the reader's device, so nothing is downloaded. */
const fontSystem = draw(svg`${frame()}<rect class="line line--title" x="18" y="13" width="24" height="7" rx="2" />${line(18, 25, 24)}${line(18, 31, 16)}`);

/** A ring with a gap, the shape of a web font fetched from a service. */
const fontService = draw(svg`<circle class="frame" cx="30" cy="22" r="14" /><rect class="line line--title" x="30" y="19" width="14" height="6" rx="3" />`);

/** A page carrying a letter: a file served from this site. */
const fontOwn = draw(svg`${frame()}<rect class="img" x="12" y="8" width="36" height="28" rx="3" /><rect class="line line--title" x="22" y="15" width="16" height="7" rx="2" />${line(22, 26, 16)}`);

export const THEME_FONT_SOURCES: VisualChoiceSet = {
  id: "font-source",
  label: "Source",
  inherit: { label: "Default", detail: "A system stack", visual: fontSystem },
  options: [
    { value: "system", label: "System", visual: fontSystem },
    { value: "google", label: "Google", visual: fontService },
    { value: "custom", label: "Your own", visual: fontOwn },
  ],
};

/** Upright or leaning lines. */
const fontSlant = (lean: number) =>
  draw(svg`${[12, 22, 32].map((y, i) =>
    svg`<rect class="line line--title" x="8" y=${y} width=${i === 2 ? 30 : 44} height="4" rx="2" transform=${`skewX(${-lean})`} />`)}`);

export const THEME_FONT_STYLES: VisualChoiceSet = {
  id: "font-style",
  label: "Style",
  inherit: { label: "Default", detail: "Upright", visual: fontSlant(0) },
  options: [
    { value: "normal", label: "Upright", visual: fontSlant(0) },
    { value: "italic", label: "Italic", visual: fontSlant(12) },
  ],
};

export const THEME_FONT_WEIGHTS: VisualChoiceSet = {
  id: "font-weight",
  label: "Weight",
  inherit: { label: "Default", detail: "Regular", visual: weight(3) },
  options: [
    { value: "100", label: "Thin", visual: weight(1) },
    { value: "200", label: "Extra light", visual: weight(1.5) },
    { value: "300", label: "Light", visual: weight(2) },
    { value: "400", label: "Regular", visual: weight(3) },
    { value: "500", label: "Medium", visual: weight(4) },
    { value: "600", label: "Semibold", visual: weight(5) },
    { value: "700", label: "Bold", visual: weight(6) },
    { value: "800", label: "Extra bold", visual: weight(7) },
    { value: "900", label: "Black", visual: weight(8) },
  ],
};

/** The shape a fallback family has: plain bars, bars with feet, even widths, or a leaning stroke. */
const stackSans = draw(svg`${[14, 24, 34].map((y) => svg`<rect class="line line--title" x="14" y=${y} width="32" height="5" rx="2.5" />`)}`);
const stackSerif = draw(svg`${[14, 24, 34].map((y) => svg`<rect class="line line--title" x="14" y=${y} width="32" height="5" rx="1" />`)}<rect class="line" x="10" y="12" width="3" height="27" rx="1.5" /><rect class="line" x="47" y="12" width="3" height="27" rx="1.5" />`);
const stackMono = draw(svg`${[0, 1, 2, 3].map((i) => svg`<rect class="line line--title" x=${10 + i * 11} y="14" width="7" height="16" rx="1.5" />`)}`);
const stackCursive = draw(svg`<path class="line line--title" d="M10 32 C 20 6, 28 36, 36 18 S 50 10, 50 24" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round" />`);

export const THEME_FONT_STACKS: VisualChoiceSet = {
  id: "font-stack",
  label: "Fallback stack",
  inherit: { label: "Default", detail: "Sans serif", visual: stackSans },
  options: [
    { value: "sans-serif", label: "Sans serif", visual: stackSans },
    { value: "serif", label: "Serif", visual: stackSerif },
    { value: "monospace", label: "Monospace", visual: stackMono },
    { value: "cursive", label: "Cursive", visual: stackCursive },
  ],
};

// ------------------------------------------------------------------ typography rows (V1 issue #434)

/** A role drawn at its own weight and size, so the list reads as a type scale. */
const typeRole = (height: number, width: number, lines = 0) =>
  draw(svg`<rect class="line line--title" x="8" y=${22 - height / 2} width=${width} height=${height} rx=${Math.min(3, height / 2)} />${
    [...Array(lines).keys()].map((i) => line(8, 26 + i * 6, i === lines - 1 ? 30 : 44))
  }`);

export const THEME_TYPE_ROLES: VisualChoiceSet = {
  id: "type-role",
  label: "Role",
  inherit: { label: "Body", detail: "Ordinary text", visual: typeRole(5, 44, 2) },
  options: [
    { value: "display-xl", label: "Display XL", visual: typeRole(16, 46) },
    { value: "display-l", label: "Display L", visual: typeRole(14, 42) },
    { value: "h1", label: "Heading 1", visual: typeRole(12, 40) },
    { value: "h2", label: "Heading 2", visual: typeRole(10, 36) },
    { value: "h3", label: "Heading 3", visual: typeRole(9, 32) },
    { value: "h4", label: "Heading 4", visual: typeRole(8, 28) },
    { value: "h5", label: "Heading 5", visual: typeRole(7, 24) },
    { value: "h6", label: "Heading 6", visual: typeRole(6, 20) },
    { value: "body-large", label: "Body large", visual: typeRole(6, 46, 2) },
    { value: "body", label: "Body", visual: typeRole(5, 44, 2) },
    { value: "body-small", label: "Body small", visual: typeRole(4, 40, 2) },
    { value: "caption", label: "Caption", visual: typeRole(3, 30) },
    { value: "label", label: "Eyebrow and label", visual: typeRole(4, 22) },
    { value: "button", label: "Button label", visual: typeRole(5, 26) },
  ],
};

/** Letter case: mixed heights, all tall, all short, or tall-first. */
const caseShape = (heights: ReadonlyArray<number>) =>
  draw(svg`${heights.map((h, i) => svg`<rect class="line line--title" x=${9 + i * 9} y=${14 + (16 - h)} width="6" height=${h} rx="1.5" />`)}`);

export const THEME_TYPE_TRANSFORMS: VisualChoiceSet = {
  id: "type-transform",
  label: "Letter case",
  inherit: { label: "Default", detail: "Follows the theme", visual: caseShape([16, 11, 16, 11, 16]) },
  options: [
    { value: "none", label: "As written", visual: caseShape([16, 11, 16, 11, 16]) },
    { value: "uppercase", label: "UPPERCASE", visual: caseShape([16, 16, 16, 16, 16]) },
    { value: "lowercase", label: "lowercase", visual: caseShape([11, 11, 11, 11, 11]) },
    { value: "capitalize", label: "Capitalise", visual: caseShape([16, 11, 11, 16, 11]) },
  ],
};

/** Mixed-height blocks read as sentence case; equal-height blocks as capitals. */
const letterCase = (upper: boolean) =>
  draw(svg`${[0, 1, 2, 3, 4].map((i) => {
    const h = upper || i === 0 ? 16 : i % 2 === 0 ? 11 : 16;
    return svg`<rect class="line line--title" x=${8 + i * 9} y=${14 + (16 - h)} width="6" height=${h} rx="1.5" />`;
  })}`);

export const THEME_TEXT_CASES: VisualChoiceSet = {
  id: "text-case",
  label: "Letter case",
  inherit: { label: "Default", detail: "Follows the theme", visual: letterCase(false) },
  options: [
    { value: "normal", label: "As typed", visual: letterCase(false) },
    { value: "uppercase", label: "CAPITALS", visual: letterCase(true) },
  ],
};

/** A line of text with or without a rule under it. */
const underlined = (on: boolean) =>
  draw(svg`${title(10, 18, 40)}${on ? line(10, 26, 40, "accent-line") : svg``}`);

export const THEME_LINK_UNDERLINES: VisualChoiceSet = {
  id: "link-underline",
  label: "Links",
  inherit: { label: "Default", detail: "Follows the theme", visual: underlined(true) },
  options: [
    { value: "underline", label: "Underlined", visual: underlined(true) },
    { value: "none", label: "Plain", help: "Colour only", visual: underlined(false) },
  ],
};

export const THEME_SPACING_UNITS: VisualChoiceSet = {
  id: "spacing-scale",
  label: "Spacing scale",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6, 8) },
  options: [
    { value: "compact", label: "Compact", visual: band(3, 6) },
    { value: "standard", label: "Standard", visual: band(6, 9) },
    { value: "roomy", label: "Roomy", visual: band(10, 13) },
  ],
};

export const THEME_SECTION_PADDINGS: VisualChoiceSet = {
  id: "theme-section-space",
  label: "Section padding",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(8) },
  options: [
    { value: "none", label: "None", help: "Edge to edge", visual: band(1) },
    { value: "compact", label: "Compact", visual: band(5) },
    { value: "comfortable", label: "Comfortable", visual: band(8) },
    { value: "spacious", label: "Spacious", visual: band(12) },
    { value: "extra", label: "Extra", visual: band(16) },
  ],
};

export const THEME_MOBILE_PADDINGS: VisualChoiceSet = {
  id: "mobile-space",
  label: "On phones",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(8) },
  options: [
    { value: "same", label: "Same", help: "As on a desktop", visual: band(12) },
    { value: "reduced", label: "Reduced", visual: band(8) },
    { value: "compact", label: "Compact", visual: band(4) },
  ],
};

export const THEME_CARD_PADDINGS: VisualChoiceSet = {
  id: "card-space",
  label: "Card padding",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6) },
  options: [
    { value: "none", label: "None", visual: band(1) },
    { value: "compact", label: "Compact", visual: band(4) },
    { value: "comfortable", label: "Comfortable", visual: band(7) },
    { value: "spacious", label: "Spacious", visual: band(11) },
  ],
};

export const THEME_RHYTHMS: VisualChoiceSet = {
  id: "rhythm",
  label: "Vertical rhythm",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6, 10) },
  options: [
    { value: "none", label: "None", visual: band(6, 5) },
    { value: "tight", label: "Tight", visual: band(6, 8) },
    { value: "normal", label: "Normal", visual: band(6, 11) },
    { value: "relaxed", label: "Relaxed", visual: band(6, 15) },
  ],
};

export const THEME_PARAGRAPH_SPACINGS: VisualChoiceSet = {
  id: "paragraph-space",
  label: "Paragraph spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6, 10) },
  options: [
    { value: "compact", label: "Compact", visual: band(6, 7) },
    { value: "normal", label: "Normal", visual: band(6, 10) },
    { value: "relaxed", label: "Relaxed", visual: band(6, 14) },
  ],
};

/** Content held `inset` from the band's edges: the container's side gutters. */
const gutters = (inset: number) =>
  draw(svg`${frame()}<rect class="cell cell--on" x=${2 + inset} y="8" width=${56 - inset * 2} height="28" rx="3" />`);

export const THEME_GUTTERS: VisualChoiceSet = {
  id: "gutters",
  label: "Side gutters",
  inherit: { label: "Default", detail: "Follows the theme", visual: gutters(6) },
  options: [
    { value: "none", label: "None", help: "Edge to edge", visual: gutters(0) },
    { value: "tight", label: "Tight", visual: gutters(3) },
    { value: "standard", label: "Standard", visual: gutters(6) },
    { value: "roomy", label: "Roomy", visual: gutters(10) },
  ],
};

/** Three columns with `gap` between them. */
const gridGap = (gap: number) => {
  const w = (56 - gap * 2) / 3;
  return draw(svg`${[0, 1, 2].map((i) =>
    svg`<rect class="cell cell--on" x=${2 + i * (w + gap)} y="8" width=${w} height="28" rx="3" />`)}`);
};

export const THEME_GRID_GAPS: VisualChoiceSet = {
  id: "grid-gap",
  label: "Grid gap",
  inherit: { label: "Default", detail: "Follows the theme", visual: gridGap(4) },
  options: [
    { value: "none", label: "None", visual: gridGap(0) },
    { value: "tight", label: "Tight", visual: gridGap(2) },
    { value: "standard", label: "Standard", visual: gridGap(5) },
    { value: "loose", label: "Loose", visual: gridGap(9) },
  ],
};

/** A bulleted list indented by `x`, with `gap` between the items. */
const listView = (x: number, gap: number) =>
  draw(svg`${[0, 1, 2].map((i) => {
    const y = 10 + i * gap;
    return svg`<circle class="icon" cx=${x} cy=${y + 1.5} r="2" /><rect class="line" x=${x + 6} y=${y} width=${44 - x} height="3" rx="1.5" />`;
  })}`);

export const THEME_LIST_INDENTS: VisualChoiceSet = {
  id: "list-indent",
  label: "List indent",
  inherit: { label: "Default", detail: "Follows the theme", visual: listView(10, 11) },
  options: [
    { value: "compact", label: "Compact", visual: listView(5, 11) },
    { value: "standard", label: "Standard", visual: listView(10, 11) },
    { value: "wide", label: "Wide", visual: listView(17, 11) },
  ],
};

export const THEME_LIST_ITEM_SPACES: VisualChoiceSet = {
  id: "list-item-space",
  label: "List item spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: listView(10, 11) },
  options: [
    { value: "tight", label: "Tight", visual: listView(10, 8) },
    { value: "normal", label: "Normal", visual: listView(10, 11) },
    { value: "relaxed", label: "Relaxed", visual: listView(10, 15) },
  ],
};

export const THEME_HEADING_ALIGNMENTS: VisualChoiceSet = {
  id: "heading-align",
  label: "Heading alignment",
  inherit: { label: "Default", detail: "Follows the theme", visual: aligned("start") },
  options: [
    { value: "start", label: "Left", visual: aligned("start") },
    { value: "center", label: "Centre", visual: aligned("center") },
    { value: "end", label: "Right", visual: aligned("end") },
  ],
};

// ------------------------------------------------------------------ theme type, size and motion (V1 issue #434)
//
// The last of the Theme Designer's drawable drop-downs. What stays a plain drop-down after this is only what has
// nothing to draw: a colour scheme id (the palettes are the picture), a style id, and where fonts are hosted.

/** Three headings stepping by `ratio`, over a line of body text: the type scale. */
const typeScale = (ratio: number) =>
  draw(svg`${[0, 1, 2].map((i) => {
    const h = 3 + (2 - i) * ratio;
    return svg`<rect class="line line--title" x="8" y=${8 + i * 9} width=${44 - i * 8} height=${h} rx=${h / 2} />`;
  })}${line(8, 36, 44)}`);

/** 0.105: where Google fonts are served from — a cloud outside the page, or a box inside the site's frame. */
const fontHost = (self: boolean) =>
  draw(svg`${frame()}${self
    ? svg`<rect class="line line--title" x="20" y="13" width="20" height="18" rx="3" />${line(24, 18, 12)}${line(24, 24, 12)}`
    : svg`<circle class="line line--title" cx="24" cy="22" r="7" /><circle class="line line--title" cx="34" cy="20" r="9" /><rect class="line line--title" x="17" y="22" width="26" height="8" rx="4" />`}`);

export const THEME_FONT_HOSTING: VisualChoiceSet = {
  id: "font-hosting",
  label: "Font hosting",
  inherit: { label: "Default", detail: "From Google", visual: fontHost(false) },
  options: [
    { value: "google", label: "From Google", help: "Loaded from Google Fonts", visual: fontHost(false) },
    { value: "self", label: "On your site", help: "Copied to your site; visitors never contact Google", visual: fontHost(true) },
  ],
};

/** A gradient's shape, painted in the tile's own colour fading out (0.105). */
const gradientShape = (type: "linear" | "radial" | "conic") => {
  if (type === "conic") {
    // Eight wedges round the centre, each a step fainter: the turn of an angular gradient.
    const wedges = Array.from({ length: 8 }, (_, i) => {
      const a = (i * Math.PI) / 4;
      const b = ((i + 1) * Math.PI) / 4;
      const p = (t: number, r: number) => `${(30 + Math.cos(t) * r).toFixed(1)},${(22 + Math.sin(t) * r).toFixed(1)}`;
      return svg`<path d=${`M30,22 L${p(a, 15)} A15,15 0 0 1 ${p(b, 15)} Z`} fill="currentColor" fill-opacity=${(0.9 - i * 0.1).toFixed(2)} />`;
    });
    return draw(svg`${frame()}${wedges}`);
  }

  const id = `umbfy-gradient-${type}`;
  return draw(svg`${frame()}<defs>${type === "radial"
    ? svg`<radialGradient id=${id}><stop offset="0" stop-color="currentColor" stop-opacity="0.9" /><stop offset="1" stop-color="currentColor" stop-opacity="0.08" /></radialGradient>`
    : svg`<linearGradient id=${id} x1="0" y1="1" x2="1" y2="0"><stop offset="0" stop-color="currentColor" stop-opacity="0.9" /><stop offset="1" stop-color="currentColor" stop-opacity="0.08" /></linearGradient>`}</defs>
    <rect x="12" y="8" width="36" height="28" rx="3" fill=${`url(#${id})`} />`);
};

export const THEME_GRADIENT_TYPES: VisualChoiceSet = {
  id: "gradient-type",
  label: "Gradient shape",
  inherit: { label: "Default", detail: "Linear", visual: gradientShape("linear") },
  options: [
    { value: "linear", label: "Linear", help: "A straight blend at the angle", visual: gradientShape("linear") },
    { value: "radial", label: "Radial", help: "Spreads from the centre", visual: gradientShape("radial") },
    { value: "conic", label: "Angular", help: "Turns round the centre from the angle", visual: gradientShape("conic") },
  ],
};

export const THEME_TYPE_SCALES: VisualChoiceSet = {
  id: "type-scale",
  label: "Type scale",
  inherit: { label: "Default", detail: "Follows the theme", visual: typeScale(1.6) },
  options: [
    { value: "compact", label: "Compact", help: "Sizes close together", visual: typeScale(0.8) },
    { value: "balanced", label: "Balanced", visual: typeScale(1.6) },
    { value: "dramatic", label: "Dramatic", help: "A big step each level", visual: typeScale(2.8) },
  ],
};

/** Lines of text `gap` apart: line height and, with a wider gap, paragraph rhythm. */
const lines = (gap: number) =>
  draw(svg`${[0, 1, 2, 3].map((i) => svg`<rect class="line" x="8" y=${Math.round(H / 2 - 1.5 * gap) + i * gap} width=${i === 3 ? 30 : 44} height="3" rx="1.5" />`)}`);

export const THEME_LINE_HEIGHTS: VisualChoiceSet = {
  id: "line-height",
  label: "Line height",
  inherit: { label: "Default", detail: "Follows the theme", visual: lines(9) },
  options: [
    { value: "tight", label: "Tight", visual: lines(6) },
    { value: "normal", label: "Normal", visual: lines(9) },
    { value: "relaxed", label: "Relaxed", visual: lines(12) },
  ],
};

/** Letters `space` apart: letter spacing. */
const tracking = (space: number) =>
  draw(svg`${[0, 1, 2, 3, 4].map((i) =>
    svg`<rect class="line line--title" x=${8 + i * (5 + space)} y="16" width="4" height="12" rx="1" />`)}`);

export const THEME_HEADING_TRACKINGS: VisualChoiceSet = {
  id: "heading-tracking",
  label: "Heading letter spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: tracking(2) },
  options: [
    { value: "tight", label: "Tight", visual: tracking(0) },
    { value: "normal", label: "Normal", visual: tracking(2) },
    { value: "wide", label: "Wide", visual: tracking(4.5) },
  ],
};

export const THEME_BODY_TRACKINGS: VisualChoiceSet = {
  id: "body-tracking",
  label: "Body letter spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: tracking(2) },
  options: [
    { value: "normal", label: "Normal", visual: tracking(2) },
    { value: "wide", label: "Wide", visual: tracking(4.5) },
  ],
};

export const THEME_BUTTON_TRACKINGS: VisualChoiceSet = {
  id: "button-tracking",
  label: "Letter spacing",
  inherit: { label: "Default", detail: "Follows the theme", visual: tracking(2) },
  options: [
    { value: "tight", label: "Tight", visual: tracking(0) },
    { value: "normal", label: "Normal", visual: tracking(2) },
    { value: "wide", label: "Wide", visual: tracking(4) },
    { value: "wider", label: "Wider", visual: tracking(6) },
  ],
};

/** Content `w` wide inside the page; `w` of 56 fills it edge to edge. */
const measure = (w: number) =>
  draw(svg`${frame("frame frame--page")}<rect class="cell cell--on" x=${(W - w) / 2} y="8" width=${w} height="28" rx="3" />`);

export const THEME_CONTENT_WIDTHS: VisualChoiceSet = {
  id: "content-width",
  label: "Content width",
  inherit: { label: "Default", detail: "Follows the theme", visual: measure(40) },
  options: [
    { value: "narrow", label: "Narrow", visual: measure(28) },
    { value: "standard", label: "Standard", visual: measure(40) },
    { value: "wide", label: "Wide", visual: measure(50) },
    { value: "fluid", label: "Fluid", help: "Follows the window", visual: measure(58) },
  ],
};

export const THEME_SECTION_WIDTHS: VisualChoiceSet = {
  id: "section-measure",
  label: "Section width",
  inherit: { label: "Default", detail: "Follows the theme", visual: measure(40) },
  options: [
    { value: "standard", label: "Standard", visual: measure(40) },
    { value: "wide", label: "Wide", visual: measure(48) },
    { value: "extra-wide", label: "Extra wide", visual: measure(54) },
    { value: "full", label: "Full", help: "Edge to edge", visual: measure(58) },
  ],
};

export const THEME_DENSITIES: VisualChoiceSet = {
  id: "density",
  label: "Density",
  inherit: { label: "Default", detail: "Follows the theme", visual: band(6, 9) },
  options: [
    { value: "compact", label: "Compact", visual: band(3, 6) },
    { value: "balanced", label: "Balanced", visual: band(6, 9) },
    { value: "airy", label: "Airy", visual: band(10, 13) },
  ],
};

/** Phone, tablet and desktop frames; the widest one is filled to show where the layout changes. */
const breakpointView = (step: 0 | 1 | 2) => {
  const widths = [10, 18, 26];
  let x = 3;
  const parts = widths.map((w, i) => {
    const cell = svg`<rect class=${i <= step ? "cell cell--on" : "cell"} x=${x} y=${H / 2 - 9 - i * 2} width=${w} height=${18 + i * 4} rx="2" />`;
    x += w + 3;
    return cell;
  });
  return draw(svg`${parts}`);
};

export const THEME_BREAKPOINTS: VisualChoiceSet = {
  id: "breakpoints",
  label: "Breakpoints",
  inherit: { label: "Default", detail: "Follows the theme", visual: breakpointView(1) },
  options: [
    { value: "compact", label: "Compact", help: "Layout changes sooner", visual: breakpointView(0) },
    { value: "standard", label: "Standard", visual: breakpointView(1) },
    { value: "wide", label: "Wide", help: "Layout changes later", visual: breakpointView(2) },
  ],
};

/** A header bar with a logo block `h` tall in it. */
const logoHeight = (h: number) =>
  draw(svg`<rect class="bar" x="1" y=${H / 2 - 11} width=${W - 2} height="22" rx="3" />
    <rect class="cell cell--on" x="6" y=${H / 2 - h / 2} width=${h * 2.4} height=${h} rx="2" />
    ${line(W - 22, H / 2 - 1.5, 16)}`);

export const THEME_LOGO_SIZES: VisualChoiceSet = {
  id: "theme-logo-size",
  label: "Logo size",
  inherit: { label: "Default", detail: "Follows the theme", visual: logoHeight(9) },
  options: [
    { value: "small", label: "Small", visual: logoHeight(6) },
    { value: "medium", label: "Medium", visual: logoHeight(9) },
    { value: "large", label: "Large", visual: logoHeight(13) },
    { value: "xlarge", label: "Extra large", visual: logoHeight(17) },
  ],
};

/** Trailing marks behind a moving block: more and longer marks read as slower. */
const speed = (trail: number) =>
  draw(svg`${Array.from({ length: trail }, (_, i) =>
    svg`<rect class="line" x=${8 + i * 7} y=${H / 2 - 1.5} width=${4 + i} height="3" rx="1.5" />`)}
    <rect class="cell cell--on" x=${10 + trail * 7} y=${H / 2 - 7} width="14" height="14" rx="3" />`);

export const THEME_MOTION_SPEEDS: VisualChoiceSet = {
  id: "motion-speed",
  label: "Motion speed",
  inherit: { label: "Default", detail: "Follows the theme", visual: speed(2) },
  options: [
    { value: "instant", label: "Instant", help: "No animation", visual: speed(0) },
    { value: "fast", label: "Fast", visual: speed(1) },
    { value: "normal", label: "Normal", visual: speed(2) },
    { value: "slow", label: "Slow", visual: speed(4) },
  ],
};

/** The easing curve itself, drawn from bottom left to top right. */
const easing = (d: string) =>
  draw(svg`<path class="accent-curve" d=${d} />`);

export const THEME_MOTION_EASINGS: VisualChoiceSet = {
  id: "motion-easing",
  label: "Motion easing",
  inherit: { label: "Default", detail: "Follows the theme", visual: easing("M6 38 C 24 38, 36 6, 54 6") },
  options: [
    { value: "standard", label: "Standard", visual: easing("M6 38 C 24 38, 36 6, 54 6") },
    { value: "smooth", label: "Smooth", visual: easing("M6 38 C 30 38, 30 6, 54 6") },
    { value: "snappy", label: "Snappy", visual: easing("M6 38 C 12 10, 20 6, 54 6") },
    { value: "gentle", label: "Gentle", visual: easing("M6 38 C 34 34, 44 14, 54 6") },
  ],
};

export const THEME_HOVER_LIFTS: VisualChoiceSet = {
  id: "hover-lift",
  label: "Hover lift",
  inherit: { label: "Default", detail: "Follows the theme", visual: shadow(3) },
  options: [
    { value: "none", label: "None", help: "Stays flat", visual: shadow(0) },
    { value: "subtle", label: "Subtle", visual: shadow(2) },
    { value: "normal", label: "Normal", visual: shadow(4) },
    { value: "strong", label: "Strong", visual: shadow(7) },
  ],
};

/** Light on the left, dark on the right: the site's colour mode. */
const colourMode = (auto: boolean) =>
  draw(svg`<rect class="frame frame--page" x="1" y="1" width=${W - 2} height=${H - 2} rx="5" />
    ${auto ? svg`<path class="shade" d="M30 1 H54 Q59 1 59 6 V38 Q59 43 54 43 H30 Z" />` : svg``}
    ${title(7, 14, 18)}${line(7, 21, 18)}
    ${auto ? svg`${line(35, 14, 18, "line line--light line--title")}${line(35, 21, 18, "line line--light")}` : svg`${title(35, 14, 18)}${line(35, 21, 18)}`}`);

export const THEME_DARK_MODES: VisualChoiceSet = {
  id: "dark-mode",
  label: "Dark mode",
  inherit: { label: "Default", detail: "Follows the theme", visual: colourMode(false) },
  options: [
    { value: "off", label: "Off", help: "Light only", visual: colourMode(false) },
    { value: "auto", label: "Automatic", help: "Follows the visitor's device", visual: colourMode(true) },
  ],
};

/** A button with an icon `r` across, `gap` from its label. */
const buttonIcon = (r: number, gap: number) =>
  draw(svg`<rect class="cell cell--on" x="6" y=${H / 2 - 9} width="48" height="18" rx="4" />
    <circle class="icon" cx=${13 + r} cy=${H / 2} r=${r} />
    ${line(13 + r * 2 + gap, H / 2 - 1.5, Math.max(8, 36 - r * 2 - gap), "line line--light")}`);

export const THEME_BUTTON_ICON_SIZES: VisualChoiceSet = {
  id: "button-icon-size",
  label: "Icon size",
  inherit: { label: "Default", detail: "Follows the theme", visual: buttonIcon(3.5, 4) },
  options: [
    { value: "small", label: "Small", visual: buttonIcon(2.5, 4) },
    { value: "normal", label: "Normal", visual: buttonIcon(3.5, 4) },
    { value: "large", label: "Large", visual: buttonIcon(5, 4) },
  ],
};

export const THEME_BUTTON_ICON_GAPS: VisualChoiceSet = {
  id: "button-icon-gap",
  label: "Icon gap",
  inherit: { label: "Default", detail: "Follows the theme", visual: buttonIcon(3.5, 4) },
  options: [
    { value: "tight", label: "Tight", visual: buttonIcon(3.5, 1) },
    { value: "normal", label: "Normal", visual: buttonIcon(3.5, 4) },
    { value: "wide", label: "Wide", visual: buttonIcon(3.5, 8) },
  ],
};

/** Which family the button's label is set in: the heading face, or the body face. */
const labelFace = (heading: boolean) =>
  draw(svg`<rect class="cell cell--on" x="6" y=${H / 2 - 9} width="48" height="18" rx="4" />
    ${heading
      ? svg`<rect class="line line--light" x="16" y=${H / 2 - 3} width="28" height="6" rx="1.5" />`
      : svg`<rect class="line line--light" x="16" y=${H / 2 - 2} width="28" height="4" rx="2" />`}`);

export const THEME_BUTTON_FONTS: VisualChoiceSet = {
  id: "button-font",
  label: "Label font",
  inherit: { label: "Default", detail: "Follows the theme", visual: labelFace(false) },
  options: [
    { value: "heading", label: "Heading font", visual: labelFace(true) },
    { value: "body", label: "Body font", visual: labelFace(false) },
  ],
};

/** A button at rest and the same button answering the pointer, so the motion is visible while choosing it. */
const hoverMotion = (kind: "none" | "lift" | "grow" | "sheen" | "press") => {
  const y = kind === "lift" ? -4 : kind === "press" ? 3 : 0;
  const grow = kind === "grow" ? 1.08 : 1;
  const w = 40 * grow;
  const h = 16 * grow;
  return draw(svg`<rect class="cell" x="6" y=${H / 2 - 8} width="40" height="16" rx="4" opacity="0.35" />
    <g transform=${`translate(${(40 - w) / 2 + 6} ${(16 - h) / 2 + H / 2 - 8 + y})`}>
      <rect class="cell cell--on" x="0" y="0" width=${w} height=${h} rx="4" />
      ${kind === "sheen"
        ? svg`<rect class="line line--light" x=${w * 0.45} y="2" width="5" height=${h - 4} rx="2" transform=${`skewX(-18)`} />`
        : nothing}
    </g>
    ${kind === "lift" ? svg`<rect class="line line--light" x="10" y=${H / 2 + 10} width="32" height="3" rx="1.5" />` : nothing}`);
};

export const THEME_BUTTON_HOVER_EFFECTS: VisualChoiceSet = {
  id: "button-hover-effect",
  label: "Movement on hover",
  inherit: { label: "Default", detail: "Colour change only", visual: hoverMotion("none") },
  options: [
    { value: "none", label: "None", visual: hoverMotion("none") },
    { value: "lift", label: "Lift", visual: hoverMotion("lift") },
    { value: "grow", label: "Grow", visual: hoverMotion("grow") },
    { value: "sheen", label: "Sheen", visual: hoverMotion("sheen") },
    { value: "press", label: "Press", visual: hoverMotion("press") },
  ],
};

export const VISUAL_CHOICE_SETS: Readonly<Record<string, VisualChoiceSet>> = Object.fromEntries(
  [
    THEME_BUTTON_HOVER_EFFECTS,
    CARD_TYPES, IMAGE_POSITIONS, ASPECT_RATIOS, CARD_WIDTHS, CARD_HEIGHTS, GRID_COLUMNS,
    COLUMN_RATIOS, MEDIA_WIDTHS, FOOTER_COLUMN_WIDTHS, FOOTER_PHONE_LAYOUTS, ITEM_ALIGNMENTS,
    HEADER_SHAPES, HEADER_HEIGHTS, HEADER_EDGES, CONTACT_FORM_STYLES, NEWSLETTER_STYLES, NEWSLETTER_NAME_FIELDS,
    MEGA_MENU_COLUMNS, MEGA_MENU_WIDTHS, SPACER_SIZES, LOGO_COLOURS, LOGO_SIZES, PHOTO_SHAPES, ICON_STYLES,
    SECTION_PADDINGS, SECTION_GAPS, SECTION_CORNERS, SECTION_SHADOWS, BORDER_WIDTHS, EYEBROW_POSITIONS, EYEBROW_RULES,
    BUTTON_KINDS, BUTTON_CORNERS, BUTTON_PADDINGS, BUTTON_MOBILE_WIDTHS,
    THEME_CORNERS, THEME_ELEMENT_CORNERS, THEME_INPUT_CORNERS, THEME_MENU_CORNERS,
    THEME_SHADOW_STRENGTHS, THEME_SHADOW_PRESETS, THEME_BODY_WEIGHTS, THEME_TEXT_WEIGHTS,
    THEME_TEXT_CASES, THEME_LINK_UNDERLINES, THEME_SPACING_UNITS, THEME_SECTION_PADDINGS,
    THEME_MOBILE_PADDINGS, THEME_CARD_PADDINGS, THEME_RHYTHMS, THEME_PARAGRAPH_SPACINGS,
    THEME_GUTTERS, THEME_GRID_GAPS, THEME_LIST_INDENTS, THEME_LIST_ITEM_SPACES,
    THEME_HEADING_ALIGNMENTS,
    THEME_FONT_HOSTING, THEME_GRADIENT_TYPES, THEME_TYPE_SCALES, THEME_LINE_HEIGHTS, THEME_HEADING_TRACKINGS, THEME_BODY_TRACKINGS,
    THEME_BUTTON_TRACKINGS, THEME_CONTENT_WIDTHS, THEME_SECTION_WIDTHS, THEME_DENSITIES,
    THEME_BREAKPOINTS, THEME_LOGO_SIZES, THEME_MOTION_SPEEDS, THEME_MOTION_EASINGS,
    THEME_HOVER_LIFTS, THEME_DARK_MODES, THEME_BUTTON_ICON_SIZES, THEME_BUTTON_ICON_GAPS,
    THEME_BUTTON_FONTS,
    THEME_FONT_SOURCES, THEME_FONT_STYLES, THEME_FONT_WEIGHTS, THEME_FONT_STACKS,
    THEME_TYPE_ROLES, THEME_TYPE_TRANSFORMS,
  ].map((s) => [s.id, s]),
);

const sameItems = (a: ReadonlyArray<string>, b: ReadonlyArray<string>) => a.length === b.length && a.every((v, i) => v === b[i]);

/**
 * The picture set for a data type: its `visual` setting, else recognised from its items (data types created before
 * the setting existed), else none (the editor then shows plain tiles with the stored values).
 */
export function visualChoiceSet(visual: string | undefined, items: ReadonlyArray<string>): VisualChoiceSet | undefined {
  if (visual && VISUAL_CHOICE_SETS[visual]) return VISUAL_CHOICE_SETS[visual];
  if (sameItems(items, ["standard", "icon", "image", "background-image", "featured", "horizontal", "minimal"])) return CARD_TYPES;
  if (sameItems(items, ["top", "start", "end", "background"])) return IMAGE_POSITIONS;
  if (sameItems(items, ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"])) return ASPECT_RATIOS;
  if (sameItems(items, ["1", "2", "3"])) return CARD_WIDTHS;
  if (sameItems(items, ["1", "2"])) return CARD_HEIGHTS;
  return undefined;
}

/**
 * The tiles to show: the set's options that the data type allows (in the set's order), then any configured item the
 * set has no picture for. Values that mean Default (e.g. "auto") are folded into the Default tile.
 */
export function visualOptions(set: VisualChoiceSet | undefined, items: ReadonlyArray<string>): VisualOption[] {
  if (!set) return items.map((value) => ({ value, label: value }));
  const allowed = items.length ? items : set.options.map((o) => o.value);
  const known = set.options.filter((o) => allowed.includes(o.value));
  const extra = allowed
    .filter((v) => !set.options.some((o) => o.value === v) && !(set.defaultValues ?? []).includes(v))
    .map((value) => ({ value, label: value }));
  return [...known, ...extra];
}

/** The tile that shows as selected: values that mean Default show the Default tile. */
export function selectedVisual(set: VisualChoiceSet | undefined, value: string | undefined): string | null {
  if (!value) return null;
  return set?.defaultValues?.includes(value) ? null : value;
}

/** Shared drawing styles for the wireframes (added to each host's static styles). */
export const visualChoiceDrawingStyles = `
  .vcd { display: block; width: 100%; max-width: 64px; height: auto; overflow: visible; }
  .vcd .frame { fill: var(--uui-color-surface); stroke: color-mix(in srgb, currentColor 35%, transparent); stroke-width: 1; }
  .vcd .frame--accent { stroke: var(--uui-color-selected); stroke-width: 2; }
  .vcd .img { fill: color-mix(in srgb, var(--uui-color-selected) 30%, var(--uui-color-surface-alt, #e2e8f0)); }
  .vcd .img--dashed { fill: none; stroke: color-mix(in srgb, currentColor 45%, transparent); stroke-dasharray: 3 2; }
  .vcd .shade { fill: color-mix(in srgb, #0f172a 72%, transparent); }
  .vcd .icon-bg { fill: color-mix(in srgb, var(--uui-color-selected) 16%, var(--uui-color-surface)); }
  .vcd .icon { fill: var(--uui-color-selected); }
  .vcd .badge { fill: var(--uui-color-selected); opacity: .55; }
  .vcd .line { fill: color-mix(in srgb, currentColor 30%, transparent); }
  .vcd .line--title { fill: color-mix(in srgb, currentColor 65%, transparent); }
  .vcd .line--light { fill: rgba(255, 255, 255, .85); }
  .vcd .cell { fill: color-mix(in srgb, currentColor 10%, transparent); stroke: color-mix(in srgb, currentColor 25%, transparent); stroke-width: .75; }
  .vcd .cell--on { fill: color-mix(in srgb, var(--uui-color-selected) 45%, var(--uui-color-surface)); stroke: var(--uui-color-selected); }
  .vcd .frame--page { fill: color-mix(in srgb, currentColor 4%, var(--uui-color-surface)); }
  .vcd .bar { fill: color-mix(in srgb, var(--uui-color-selected) 22%, var(--uui-color-surface)); }
  .vcd .bar--float { stroke: color-mix(in srgb, currentColor 30%, transparent); stroke-width: .75; }
  .vcd .accent-line { fill: color-mix(in srgb, currentColor 55%, transparent); }
  .vcd .accent-curve { fill: none; stroke: var(--uui-color-selected); stroke-width: 2.5; stroke-linecap: round; }
  .vcd .shade-soft { fill: color-mix(in srgb, #0f172a 16%, transparent); }
  .vcd .field { fill: var(--uui-color-surface); stroke: color-mix(in srgb, currentColor 35%, transparent); stroke-width: .75; }
  .vcd .field--light { stroke: none; fill: rgba(255, 255, 255, .9); }
  .vcd .button { fill: var(--uui-color-selected); }
`;
