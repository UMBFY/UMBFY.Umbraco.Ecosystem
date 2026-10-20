import { svg, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";

/**
 * Small pictures for Component Design choices (0.76): corners, shadow, border, panel, inner space and hover, so a
 * card's shape and depth are picked by sight. Null draws the Default (theme) look. Unknown options draw nothing
 * and the tile stays a plain text chip.
 */

const W = 56;
const H = 40;
const wrap = (body: TemplateResult) =>
  svg`<svg class="dvx" viewBox="0 0 ${W} ${H}" width=${W} height=${H} aria-hidden="true" focusable="false">${body}</svg>`;

/** A card at (x, y) with corner radius r; cls picks fill/stroke. */
const card = (r: number, cls = "c", x = 10, y = 7, w = 36, h = 24) =>
  svg`<rect class=${cls} x=${x} y=${y} width=${w} height=${h} rx=${r} />`;
const lines = (x = 15, y = 13) =>
  svg`<rect class="l l--t" x=${x} y=${y} width="16" height="2.5" rx="1.25" /><rect class="l" x=${x} y=${y + 5} width="24" height="2.5" rx="1.25" /><rect class="l" x=${x} y=${y + 10} width="19" height="2.5" rx="1.25" />`;

const RADIUS: Record<string, number> = { none: 0, small: 2.5, medium: 5, large: 9 };
const corner = (r: number) => wrap(svg`${card(r, "c c--stroke")}<path class="hint" d="M10 ${7 + Math.max(r, 3) + 4} V ${7 + r} ${r ? `Q 10 7 ${10 + r} 7` : ""} H ${10 + Math.max(r, 3) + 6}" />${lines()}`);

const SHADOW: Record<string, [number, number]> = { none: [0, 0], subtle: [1.2, 0.18], soft: [2.6, 0.24], elevated: [4.4, 0.32] };
const shadow = (depth: [number, number]) =>
  wrap(svg`${depth[0] ? svg`<ellipse class="sh" cx="28" cy=${31 + depth[0] * 0.8} rx=${18 + depth[0] * 1.2} ry=${1.6 + depth[0] * 0.7} style=${`opacity:${depth[1]}`} />` : null}${card(4, "c c--stroke", 10, 7 - depth[0] * 0.6)}${lines(15, 13 - depth[0] * 0.6)}`);

const border = (kind: string | null) => {
  switch (kind) {
    case "none": return wrap(svg`${card(4, "c c--fill")}${lines()}`);
    case "thin": return wrap(svg`${card(4, "c c--stroke")}${lines()}`);
    case "strong": return wrap(svg`${card(4, "c c--strong")}${lines()}`);
    case "dashed": return wrap(svg`${card(4, "c c--dashed")}${lines()}`);
    case "accent": return wrap(svg`${card(4, "c c--stroke")}<rect class="accent" x="10" y="7" width="36" height="3" rx="1.5" />${lines(15, 14)}`);
    default: return wrap(svg`${card(4, "c c--stroke")}${lines()}`);
  }
};

const panel = (kind: string | null) => {
  switch (kind) {
    case "card": return wrap(svg`<ellipse class="sh" cx="28" cy="32.5" rx="20" ry="2.2" style="opacity:.2" />${card(5, "c c--stroke")}${lines()}`);
    case "outlined": return wrap(svg`${card(5, "c c--strong c--clear")}${lines()}`);
    case "elevated": return wrap(svg`<ellipse class="sh" cx="28" cy="34" rx="23" ry="3.6" style="opacity:.3" />${card(5, "c", 10, 5)}${lines(15, 11)}`);
    case "tinted": return wrap(svg`${card(5, "c c--tint")}${lines()}`);
    case "inverted": return wrap(svg`${card(5, "c c--dark")}${svg`<rect class="l l--light" x="15" y="13" width="16" height="2.5" rx="1.25" /><rect class="l l--light" x="15" y="18" width="24" height="2.5" rx="1.25" />`}`);
    default: return wrap(svg`${card(5, "c c--stroke")}${lines()}`);
  }
};

const DENSITY: Record<string, number> = { compact: 2, comfortable: 5, spacious: 8 };
const density = (inset: number) =>
  wrap(svg`${card(4, "c c--stroke", 8, 5, 40, 30)}<rect class="pad" x=${8 + inset} y=${5 + inset} width=${40 - 2 * inset} height=${30 - 2 * inset} rx="2" />${lines(8 + inset + 3, 5 + inset + 3)}`);

const hover = (kind: string | null) => {
  switch (kind) {
    case "lift": return wrap(svg`${card(4, "c c--ghost", 10, 9)}${card(4, "c c--stroke", 10, 4)}${lines(15, 10)}<path class="arrow" d="M50 22 V12 M47 15 L50 12 L53 15" />`);
    case "scale": return wrap(svg`${card(4, "c c--ghost", 13, 9, 30, 20)}${card(5, "c c--stroke", 8, 5, 40, 28)}${lines(14, 11)}`);
    case "border": return wrap(svg`${card(5, "c c--glow")}${lines()}`);
    case "shadow": return wrap(svg`<ellipse class="sh" cx="28" cy="34" rx="23" ry="3.6" style="opacity:.35" />${card(4, "c c--stroke")}${lines()}`);
    case "color": return wrap(svg`${card(4, "c c--tint c--stroke")}${lines()}`);
    default: return wrap(svg`${card(4, "c c--stroke")}${lines()}`);
  }
};

/** The picture of one Component Design choice, or undefined when the option has no picture. */
export function designVisual(option: string, value: string | null): TemplateResult | undefined {
  switch (option) {
    case "radius": return corner(value == null ? 5 : RADIUS[value] ?? 5);
    case "shadow": return shadow(value == null ? SHADOW.subtle : SHADOW[value] ?? SHADOW.none);
    case "border": return border(value);
    case "preset": return panel(value);
    case "density": return density(value == null ? 5 : DENSITY[value] ?? 5);
    case "hover": return hover(value);
    default: return undefined;
  }
}

export const designVisualStyles = `
  .dvx { display: block; width: 56px; height: 40px; overflow: visible; }
  .dvx .c { fill: var(--uui-color-surface); }
  .dvx .c--stroke { stroke: color-mix(in srgb, currentColor 40%, transparent); stroke-width: 1; }
  .dvx .c--strong { stroke: color-mix(in srgb, currentColor 75%, transparent); stroke-width: 2; }
  .dvx .c--dashed { stroke: color-mix(in srgb, currentColor 55%, transparent); stroke-width: 1.2; stroke-dasharray: 3 2; }
  .dvx .c--fill { fill: color-mix(in srgb, currentColor 8%, var(--uui-color-surface)); }
  .dvx .c--clear { fill: none; }
  .dvx .c--tint { fill: color-mix(in srgb, var(--uui-color-selected) 14%, var(--uui-color-surface)); }
  .dvx .c--dark { fill: #1e293b; }
  .dvx .c--ghost { fill: none; stroke: color-mix(in srgb, currentColor 22%, transparent); stroke-dasharray: 2 2; }
  .dvx .c--glow { stroke: var(--uui-color-selected); stroke-width: 2.2; }
  .dvx .accent { fill: var(--uui-color-selected); }
  .dvx .sh { fill: #0f172a; }
  .dvx .pad { fill: color-mix(in srgb, var(--uui-color-selected) 10%, transparent); stroke: color-mix(in srgb, var(--uui-color-selected) 45%, transparent); stroke-dasharray: 2 1.5; stroke-width: .8; }
  .dvx .l { fill: color-mix(in srgb, currentColor 28%, transparent); }
  .dvx .l--t { fill: color-mix(in srgb, currentColor 60%, transparent); }
  .dvx .l--light { fill: rgba(255, 255, 255, .85); }
  .dvx .hint { fill: none; stroke: var(--uui-color-selected); stroke-width: 2.2; stroke-linecap: round; }
  .dvx .arrow { fill: none; stroke: var(--uui-color-selected); stroke-width: 1.6; stroke-linecap: round; stroke-linejoin: round; }
`;
