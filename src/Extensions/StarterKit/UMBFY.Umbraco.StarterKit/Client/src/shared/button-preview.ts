import { css, html, nothing, type TemplateResult } from "@umbraco-cms/backoffice/external/lit";
import type { ButtonLook } from "./style-library.js";
import { buttonLookVars } from "./style-library.js";

const arrow = html`<svg class="b-icon" viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8h9M8.5 4.5 12 8l-3.5 3.5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/></svg>`;

/** One button drawn with a look; `state` forces how it looks on hover so both can be seen side by side. */
export function previewButton(look: ButtonLook, label: string, state: "rest" | "hover" | "live" = "live", icon = false): TemplateResult {
  return html`<span
    class="b b-${look.kind} b-${state} fx-${look.hoverEffect}"
    style=${buttonLookVars(look)}
    tabindex=${state === "live" ? "0" : "-1"}
    >${label}${icon ? arrow : nothing}</span
  >`;
}

/** The buttons as a sidebar shows them: at rest and on hover, with an icon, on a light and a dark band, on mobile. */
export function buttonSpecimen(look: ButtonLook, page: string, dark: string): TemplateResult {
  return html`<div class="b-specimen">
    <div class="b-row" style=${`background:${page}`}>
      <figure>${previewButton(look, "Get started", "rest")}<figcaption>At rest</figcaption></figure>
      <figure>${previewButton(look, "Get started", "hover")}<figcaption>Hover, focus, press</figcaption></figure>
      <figure>${previewButton(look, "Learn more", "live", true)}<figcaption>With an icon · try it</figcaption></figure>
    </div>
    <div class="b-row" style=${`background:${dark}`}>
      <figure>${previewButton(look, "On a dark band", "live")}</figure>
      <figure class="b-phone ${look.fullOnMobile ? "full" : ""}">${previewButton(look, "On mobile", "live")}${look.fullOnMobile ? html`<small>Full width</small>` : nothing}</figure>
    </div>
  </div>`;
}

export const buttonPreviewStyles = css`
  .b {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    gap: var(--b-gap);
    padding: var(--b-pad);
    border-radius: var(--b-radius);
    background: var(--b-fill);
    color: var(--b-label);
    border: var(--b-border-width) solid var(--b-border);
    font-family: var(--b-font);
    font-weight: var(--b-weight);
    font-size: 14px;
    letter-spacing: var(--b-tracking);
    text-transform: var(--b-case);
    line-height: 1.2;
    cursor: pointer;
    transition: all 0.18s ease;
    position: relative;
    overflow: hidden;
    white-space: nowrap;
  }
  .b-link {
    text-decoration: underline;
    text-underline-offset: 3px;
  }
  .b-icon {
    width: var(--b-icon);
    height: var(--b-icon);
  }
  .b-hover,
  .b-live:hover,
  .b-live:focus-visible {
    background: var(--b-hover-fill);
    color: var(--b-hover-label);
    border-color: var(--b-hover-border);
    transform: var(--b-hover-transform);
  }
  .fx-lift.b-hover,
  .fx-lift.b-live:hover {
    box-shadow: 0 8px 18px rgba(15, 23, 42, 0.22);
  }
  .fx-sheen::after {
    content: "";
    position: absolute;
    inset: 0;
    background: linear-gradient(110deg, transparent 30%, rgba(255, 255, 255, 0.45) 50%, transparent 70%);
    transform: translateX(-120%);
    transition: transform 0.5s ease;
  }
  .fx-sheen.b-hover::after,
  .fx-sheen.b-live:hover::after {
    transform: translateX(120%);
  }
  .b-specimen {
    display: grid;
    border: 1px solid var(--uui-color-border);
    border-radius: 8px;
    overflow: hidden;
  }
  .b-row {
    display: flex;
    flex-wrap: wrap;
    gap: 24px;
    align-items: flex-start;
    padding: 22px;
  }
  .b-row figure {
    margin: 0;
    display: grid;
    gap: 6px;
    justify-items: start;
  }
  .b-row figcaption {
    font-size: 11px;
    color: #64748b;
  }
  .b-phone {
    width: 170px;
    padding: 10px;
    border: 2px solid rgba(255, 255, 255, 0.35);
    border-radius: 14px;
  }
  .b-phone.full .b {
    width: 100%;
    box-sizing: border-box;
  }
  .b-phone small {
    color: rgba(255, 255, 255, 0.7);
    font-size: 10px;
  }
`;
