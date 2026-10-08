import { css } from "@umbraco-cms/backoffice/external/lit";

/** Scoped Environment Manager layout tokens — UUI theme aware (light/dark). */
export const emShellStyles = css`
  :host {
    display: block;
    width: 100%;
    min-width: 0;
    padding: clamp(16px, 2vw, 32px);
    color: var(--uui-color-text);
    box-sizing: border-box;
  }

  *,
  *::before,
  *::after {
    box-sizing: border-box;
  }

  .em-shell,
  .environment-manager-page {
    width: 100%;
    max-width: 1600px;
    margin-inline: auto;
    display: grid;
    gap: 20px;
    min-width: 0;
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
    border: 1px solid var(--uui-color-border);
    border-radius: calc(var(--uui-border-radius) + 2px);
    background: var(--uui-color-surface, #fff);
    padding: var(--uui-size-space-5);
    display: grid;
    gap: var(--uui-size-space-4);
    min-width: 0;
  }

  .em-panel h2 {
    margin: 0;
    font-size: var(--uui-type-h5-size);
    font-weight: 650;
  }

  .em-panel-head {
    display: flex;
    justify-content: space-between;
    align-items: center;
    gap: var(--uui-size-space-3);
    flex-wrap: wrap;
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
