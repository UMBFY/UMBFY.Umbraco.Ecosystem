import { css } from "@umbraco-cms/backoffice/external/lit";

/** Shared layout tokens for BI discovery child components. */
export const discoverySharedStyles = css`
  :host {
    display: block;
  }
  .meta {
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
  }
  .status {
    display: flex;
    align-items: center;
    gap: var(--uui-size-space-3);
    padding: var(--uui-size-space-4);
  }
  .empty {
    padding: var(--uui-size-space-4) 0;
  }
  .row {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-3);
    align-items: end;
  }
  .grow {
    flex: 1;
    min-width: 12rem;
  }
  .actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-2);
    margin: var(--uui-size-space-3) 0;
  }
  .grid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(14rem, 1fr));
    gap: var(--uui-size-space-4);
  }
  .panel {
    margin: var(--uui-size-space-4) 0;
    padding: var(--uui-size-space-3);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
  }
  .table {
    width: 100%;
    border-collapse: collapse;
  }
  .table th,
  .table td {
    text-align: left;
    padding: var(--uui-size-space-2);
    border-bottom: 1px solid var(--uui-color-border);
    vertical-align: top;
  }
  .scope-grid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(12rem, 1fr));
    gap: var(--uui-size-space-2);
  }
  .check {
    display: flex;
    align-items: flex-start;
    gap: var(--uui-size-space-2);
  }
  .warn-list,
  .meta-list {
    margin: 0;
    padding-left: 1.2rem;
  }
  .badge-row {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-1);
    margin-top: var(--uui-size-space-1);
  }
  .warn {
    color: var(--uui-color-danger);
  }
  .ok {
    color: var(--uui-color-positive);
  }
  select {
    width: 100%;
    min-height: var(--uui-size-11);
  }
  h3 {
    margin: var(--uui-size-space-3) 0 var(--uui-size-space-2);
  }
  uui-box + uui-box {
    margin-top: var(--uui-size-space-4);
  }
`;