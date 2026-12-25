import { css } from "@umbraco-cms/backoffice/external/lit";

/** Shared layout tokens for BI knowledge child components. */
export const knowledgeSharedStyles = css`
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
  .knowledge-form,
  .panel {
    margin: var(--uui-size-space-4) 0;
    padding: var(--uui-size-space-3);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
  }
  .coverage-list,
  .warn-list,
  .meta-list {
    margin: 0;
    padding-left: 1.2rem;
  }
  .chips {
    list-style: none;
    padding: 0;
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-2);
    margin: var(--uui-size-space-2) 0;
  }
  .chips li {
    display: flex;
    align-items: center;
    gap: var(--uui-size-space-1);
    background: var(--uui-color-surface-alt);
    padding: var(--uui-size-space-1) var(--uui-size-space-2);
    border-radius: var(--uui-border-radius);
  }
  .check {
    display: flex;
    align-items: center;
    gap: var(--uui-size-space-2);
  }
  .warn {
    color: var(--uui-color-danger);
  }
  select {
    width: 100%;
    min-height: var(--uui-size-11);
  }
  uui-box + uui-box {
    margin-top: var(--uui-size-space-4);
  }
  h3 {
    margin: var(--uui-size-space-3) 0 var(--uui-size-space-2);
  }
`;