import { css } from "@umbraco-cms/backoffice/external/lit";

/** Scoped Environment Manager layout tokens — UUI theme aware (light/dark). */
export const emShellStyles = css`
  :host {
    display: block;
    width: 100%;
    min-width: 0;
    padding: var(--uui-size-space-6);
    color: var(--uui-color-text);
    box-sizing: border-box;
  }

  *,
  *::before,
  *::after {
    box-sizing: border-box;
  }

  /*
   * The same width as every page of the UMBFY section (docs/packages/Hub/PAGE-LAYOUT.md).
   * At 1600px a form row stretched the full monitor, so labels and their fields ended up
   * a screen apart and nothing read as a group.
   */
  .em-shell,
  .environment-manager-page {
    width: 100%;
    max-width: calc(80rem - 2 * var(--uui-size-space-6));
    margin-inline: auto;
    display: grid;
    gap: var(--uui-size-space-5, 18px);
    min-width: 0;
  }

  /* Wide, data-dense screens (tables, compare) may use the full width. */
  .environment-manager-page.is-wide {
    max-width: 1600px;
  }

  .environment-manager-dashboard {
    display: grid;
    gap: 20px;
    min-width: 0;
  }

  .environment-manager-metrics {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(min(100%, 210px), 1fr));
    gap: 16px;
  }

  /*
   * Native selects are used throughout (filters, row actions, route pickers). Unstyled they
   * render as grey OS controls next to UUI inputs and are the first thing that reads as
   * "unfinished" on a screen. Give them the same shape, height and focus ring as uui-input.
   */
  select,
  .em-select {
    font: inherit;
    color: var(--uui-color-text);
    background-color: var(--uui-color-surface);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    min-height: var(--uui-size-11, 2.5rem);
    padding: 0 2rem 0 var(--uui-size-space-3, 9px);
    appearance: none;
    background-image: linear-gradient(45deg, transparent 50%, currentColor 50%),
      linear-gradient(135deg, currentColor 50%, transparent 50%);
    background-position: right 1rem center, right 0.65rem center;
    background-size: 0.35rem 0.35rem, 0.35rem 0.35rem;
    background-repeat: no-repeat;
    cursor: pointer;
  }

  select:hover,
  .em-select:hover {
    border-color: var(--uui-color-border-emphasis);
  }

  select:focus-visible,
  .em-select:focus-visible {
    outline: 2px solid var(--uui-color-focus, var(--uui-color-current));
    outline-offset: 1px;
  }

  select:disabled,
  .em-select:disabled {
    cursor: default;
    opacity: 0.6;
  }

  .em-muted {
    color: var(--uui-color-text-alt);
  }

  .em-error {
    color: var(--uui-color-danger);
  }

  .em-warn {
    color: var(--uui-color-warning-standalone, var(--uui-color-warning));
  }

  .em-success {
    color: var(--uui-color-positive, var(--uui-color-current));
  }

  .em-meta {
    font-size: var(--uui-type-small-size);
    color: var(--uui-color-text-alt);
  }

  .em-panel {
    border: 1px solid var(--uui-color-divider-standalone);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    padding: var(--uui-size-space-5);
    display: grid;
    gap: var(--uui-size-space-4);
    min-width: 0;
  }

  /* The head of a uui-box: the panels stand next to them. */
  .em-panel h2 {
    margin: 0;
    font-size: var(--uui-type-h5-size);
    font-weight: 400;
  }

  .em-panel-head {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: var(--uui-size-space-3);
    flex-wrap: wrap;
    margin: calc(-1 * var(--uui-size-space-5)) calc(-1 * var(--uui-size-space-5)) 0;
    padding: var(--uui-size-space-3) var(--uui-size-space-5);
    border-bottom: 1px solid var(--uui-color-divider-standalone);
  }

  @media (max-width: 599px) {
    :host {
      padding: var(--uui-size-space-4);
    }
  }

  @media (prefers-reduced-motion: reduce) {
    * {
      animation: none !important;
      transition: none !important;
    }
  }
`;
