import { css, html, nothing } from "@umbraco-cms/backoffice/external/lit";

/** The top of every Content Studio screen: what it is, one line on what it is for, and the main action. */
export function pageHeader(title: string, intro: string, action: unknown = nothing) {
  return html`<header class="header">
    <div>
      <h1>${title}</h1>
      <p>${intro}</p>
    </div>
    ${action}
  </header>`;
}

/** The one layout every Content Studio screen shares. Put it before the styles of the screen itself. */
export const contentStudioPageStyles = css`
  :host {
    display: block;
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

  .header {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--uui-size-space-4);
  }

  .header h1 {
    margin: 0;
    font-size: var(--uui-type-h3-size);
    line-height: 1.3;
  }

  .header p {
    margin: var(--uui-size-space-1) 0 0;
    max-width: 48rem;
    color: var(--uui-color-text-alt);
  }

  .filters {
    display: flex;
    flex-wrap: wrap;
    align-items: end;
    gap: var(--uui-size-space-4);
  }

  .filters label {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-1);
    font-size: var(--uui-type-small-size);
    font-weight: 600;
  }

  .filters select,
  .filters uui-input {
    min-width: 13rem;
  }

  .filters uui-input {
    flex: 1 1 13rem;
    max-width: 24rem;
  }

  .scroll {
    overflow-x: auto;
  }

  .table {
    width: 100%;
    border-collapse: collapse;
  }

  .table th,
  .table td {
    padding: var(--uui-size-space-4) var(--uui-size-space-3);
    border-bottom: 1px solid var(--uui-color-divider-standalone);
    text-align: left;
    vertical-align: middle;
  }

  .table th {
    padding-block: var(--uui-size-space-2);
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
    font-weight: 600;
    white-space: nowrap;
  }

  .table tbody tr:last-child td {
    border-bottom: 0;
  }

  .table .name {
    overflow-wrap: anywhere;
  }

  .table .name strong,
  .table .name a {
    font-weight: 600;
  }

  .table a {
    color: var(--uui-color-interactive);
  }

  .table .actions {
    text-align: right;
  }

  .row-buttons {
    display: inline-flex;
    flex-wrap: wrap;
    justify-content: flex-end;
    gap: var(--uui-size-space-2);
  }

  .sub-line {
    display: block;
    margin-top: 2px;
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
  }

  .facts {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
    gap: var(--uui-size-space-4);
  }

  .fact {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-1);
    padding: var(--uui-size-space-4) var(--uui-size-space-5);
    border: 1px solid var(--uui-color-divider-standalone);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
  }

  .fact strong {
    display: block;
    font-size: var(--uui-type-h3-size);
    line-height: 1.3;
  }

  .fact span {
    order: -1;
    font-weight: 600;
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
  }

  details.more > summary {
    color: var(--uui-color-interactive);
    cursor: pointer;
  }

  details.more > summary:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .muted,
  .empty {
    margin: 0;
    color: var(--uui-color-text-alt);
  }

  .warn {
    color: var(--uui-color-warning-standalone);
  }

  .sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip: rect(0 0 0 0);
  }
`;
