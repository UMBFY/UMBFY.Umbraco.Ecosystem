import { css } from "@umbraco-cms/backoffice/external/lit";

/** Scoped Environment Manager layout tokens — UUI theme aware (light/dark). */
export const emShellStyles = css`
  :host {
    display: block;
    padding: var(--uui-size-layout-1);
    color: var(--uui-color-text);
    box-sizing: border-box;
  }

  *,
  *::before,
  *::after {
    box-sizing: border-box;
  }

  .em-shell {
    max-width: 72rem;
    width: 100%;
    display: grid;
    gap: var(--uui-size-space-5);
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

  .em-grid-2 {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: var(--uui-size-space-4);
  }

  .em-grid-4 {
    display: grid;
    grid-template-columns: repeat(4, minmax(0, 1fr));
    gap: var(--uui-size-space-4);
  }

  @media (max-width: 1023px) {
    .em-grid-4 {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  @media (max-width: 599px) {
    :host {
      padding: var(--uui-size-space-4);
    }

    .em-grid-2,
    .em-grid-4 {
      grid-template-columns: 1fr;
    }
  }

  @media (prefers-reduced-motion: reduce) {
    * {
      animation: none !important;
      transition: none !important;
    }
  }
`;
