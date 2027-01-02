import { css } from "@umbraco-cms/backoffice/external/lit";

/** The one layout every page of the UMBFY section shares (docs/packages/Hub/PAGE-LAYOUT.md). Put it before a page's own styles. */
export const hubPageStyles = css`
  :host {
    display: block;
    /* Breakpoints follow the space the view has beside the section tree, not the window. */
    container-type: inline-size;
  }

  .page {
    box-sizing: border-box;
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-5);
    max-width: 80rem;
    margin-inline: auto;
    padding: var(--uui-size-space-6);
  }

  /* A native select that looks like uui-input. */
  select {
    box-sizing: border-box;
    height: var(--uui-size-11);
    padding: 0 var(--uui-size-space-3);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    color: var(--uui-color-text);
    font: inherit;
  }

  select:focus-visible {
    outline: 2px solid var(--uui-color-focus);
  }

  .muted {
    color: var(--uui-color-text-alt);
  }
`;
