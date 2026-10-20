import { svg, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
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

/** Every set by its id (the data type's `visual` setting). */
export const VISUAL_CHOICE_SETS: Readonly<Record<string, VisualChoiceSet>> = Object.fromEntries(
  [CARD_TYPES, IMAGE_POSITIONS, ASPECT_RATIOS, CARD_WIDTHS, CARD_HEIGHTS, GRID_COLUMNS].map((s) => [s.id, s]),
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
`;
