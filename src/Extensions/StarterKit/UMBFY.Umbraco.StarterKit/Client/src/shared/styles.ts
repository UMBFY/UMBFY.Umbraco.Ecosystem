import { css } from "@umbraco-cms/backoffice/external/lit";

/** Shared layout/typography for Starter Kit property editors. */
export const editorStyles = css`
  :host {
    display: block;
    font-family: var(--uui-font-family), sans-serif;
    color: var(--uui-color-text);
    font-size: var(--uui-type-default-size);
    line-height: 1.4;
  }

  .sk-editor {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-3);
  }

  .sk-header {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-1);
  }

  .sk-label {
    font-weight: 600;
    color: var(--uui-color-text);
  }

  .sk-help {
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
  }

  .sk-toolbar {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-2);
    align-items: center;
  }

  .sk-btn {
    appearance: none;
    border: 1px solid var(--uui-color-border);
    background: var(--uui-color-surface);
    color: var(--uui-color-text);
    border-radius: var(--uui-border-radius);
    padding: var(--uui-size-space-2) var(--uui-size-space-3);
    cursor: pointer;
    font: inherit;
  }

  .sk-btn:hover {
    background: var(--uui-color-surface-emphasis);
  }

  .sk-btn:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .sk-btn[aria-pressed="true"],
  .sk-btn.is-active {
    border-color: var(--uui-color-selected);
    background: var(--uui-color-selected);
    color: var(--uui-color-selected-contrast);
  }

  .sk-field {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-1);
  }

  .sk-field label {
    font-weight: 600;
  }

  .sk-input,
  .sk-select,
  .sk-textarea {
    font: inherit;
    color: inherit;
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    padding: var(--uui-size-space-2) var(--uui-size-space-3);
  }

  .sk-input:focus-visible,
  .sk-select:focus-visible,
  .sk-textarea:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 1px;
  }

  .sk-preview {
    border: 1px dashed var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    padding: var(--uui-size-space-4);
    background: linear-gradient(
      135deg,
      var(--uui-color-surface) 0%,
      var(--uui-color-surface-alt, var(--uui-color-background)) 100%
    );
    min-height: 3rem;
  }

  .sk-preview-caption {
    color: var(--uui-color-text-alt);
    font-size: var(--uui-type-small-size);
    margin-bottom: var(--uui-size-space-2);
  }

  .sk-chips {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-2);
  }

  .sk-swatch-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(7.5rem, 1fr));
    gap: var(--uui-size-space-2);
  }

  .sk-swatch {
    display: flex;
    flex-direction: column;
    align-items: stretch;
    gap: var(--uui-size-space-1);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    padding: var(--uui-size-space-2);
    cursor: pointer;
    text-align: left;
    font: inherit;
    color: inherit;
  }

  .sk-swatch:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .sk-swatch[aria-pressed="true"] {
    border-color: var(--uui-color-selected);
    box-shadow: 0 0 0 1px var(--uui-color-selected);
  }

  .sk-swatch-color {
    height: 1.75rem;
    border-radius: calc(var(--uui-border-radius) - 1px);
    border: 1px solid var(--uui-color-border);
  }

  .sk-swatch-id {
    font-size: var(--uui-type-small-size);
    word-break: break-all;
  }

  .sk-group-title {
    font-weight: 600;
    margin: var(--uui-size-space-2) 0 var(--uui-size-space-1);
  }

  .sk-list {
    display: flex;
    flex-direction: column;
    gap: var(--uui-size-space-2);
    max-height: 16rem;
    overflow: auto;
  }

  .sk-list-item {
    display: flex;
    flex-direction: column;
    gap: 2px;
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    padding: var(--uui-size-space-3);
    cursor: pointer;
    text-align: left;
    font: inherit;
    color: inherit;
  }

  .sk-list-item:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .sk-list-item[aria-pressed="true"] {
    border-color: var(--uui-color-selected);
    background: var(--uui-color-selected);
    color: var(--uui-color-selected-contrast);
  }

  .sk-meta {
    font-size: var(--uui-type-small-size);
    opacity: 0.85;
  }

  .sk-tabs {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-1);
  }

  .sk-radio-row {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-3);
  }

  .sk-radio {
    display: inline-flex;
    align-items: center;
    gap: var(--uui-size-space-1);
  }

  .sk-layout-blocks {
    display: flex;
    align-items: flex-end;
    gap: var(--uui-size-space-2);
    min-height: 3.5rem;
  }

  .sk-layout-block {
    height: 2.5rem;
    background: var(--uui-color-selected);
    opacity: 0.35;
    border-radius: 2px;
  }

  .sk-layout-block.is-active {
    opacity: 1;
  }

  .sk-spacing-bar {
    height: 0.75rem;
    border-radius: 999px;
    background: var(--uui-color-border);
    overflow: hidden;
  }

  .sk-spacing-bar > span {
    display: block;
    height: 100%;
    background: var(--uui-color-selected);
  }

  .sk-button-preview {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    min-width: 6rem;
    border: 1px solid transparent;
    border-radius: var(--uui-border-radius);
    padding: 0.5rem 1rem;
    font: inherit;
    cursor: default;
  }

  .sk-button-preview.primary {
    background: #2563eb;
    color: #fff;
  }

  .sk-button-preview.secondary {
    background: #e2e8f0;
    color: #0f172a;
  }

  .sk-button-preview.outline {
    background: transparent;
    border-color: #2563eb;
    color: #2563eb;
  }

  .sk-button-preview.ghost {
    background: transparent;
    color: #0f172a;
    border-color: #cbd5e1;
  }

  .sk-button-preview.text {
    background: transparent;
    color: #2563eb;
  }

  .sk-button-preview.small {
    padding: 0.25rem 0.75rem;
    font-size: 0.875rem;
  }

  .sk-button-preview.large {
    padding: 0.75rem 1.25rem;
    font-size: 1.05rem;
  }

  /* SK-08.12 shared design editors */
  .sk-row {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(10rem, 1fr));
    gap: var(--uui-size-space-3);
  }

  .sk-status {
    display: flex;
    align-items: center;
    justify-content: space-between;
    gap: var(--uui-size-space-2);
    flex-wrap: wrap;
  }

  .sk-badge {
    display: inline-flex;
    align-items: center;
    gap: 0.25rem;
    border-radius: 999px;
    padding: 0.1rem 0.55rem;
    font-size: var(--uui-type-small-size);
    background: var(--uui-color-surface-alt, #f3f4f6);
    color: var(--uui-color-text);
    border: 1px solid var(--uui-color-border);
  }

  .sk-badge.is-pass {
    background: #ecfdf5;
    border-color: #6ee7b7;
    color: #065f46;
  }

  .sk-badge.is-fail {
    background: #fef2f2;
    border-color: #fca5a5;
    color: #991b1b;
  }

  .sk-warning {
    border-left: 3px solid #d97706;
    background: #fffbeb;
    color: #78350f;
    padding: var(--uui-size-space-2) var(--uui-size-space-3);
    border-radius: var(--uui-border-radius);
    font-size: var(--uui-type-small-size);
  }

  .sk-details {
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    padding: var(--uui-size-space-2) var(--uui-size-space-3);
  }

  .sk-details > summary {
    cursor: pointer;
    font-weight: 600;
  }

  .sk-details[open] > summary {
    margin-bottom: var(--uui-size-space-3);
  }

  .sk-scheme-grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr));
    gap: var(--uui-size-space-2);
  }

  .sk-scheme {
    appearance: none;
    display: flex;
    flex-direction: column;
    gap: 0.15rem;
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    padding: 0.6rem 0.7rem;
    text-align: left;
    cursor: pointer;
    font: inherit;
    min-height: 4.25rem;
  }

  .sk-scheme:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .sk-scheme[aria-pressed="true"] {
    box-shadow: 0 0 0 2px var(--uui-color-selected);
    border-color: var(--uui-color-selected);
  }

  .sk-scheme small {
    opacity: 0.9;
    font-size: 0.75rem;
  }

  /* Visual left / centre / right alignment (SK-08.14). */
  .sk-align {
    display: flex;
    flex-wrap: wrap;
    gap: var(--uui-size-space-2);
  }

  .sk-align-btn {
    display: inline-flex;
    flex-direction: column;
    align-items: center;
    gap: 0.25rem;
    min-width: 4.25rem;
    padding: var(--uui-size-space-2) var(--uui-size-space-3);
    border: 1px solid var(--uui-color-border);
    border-radius: var(--uui-border-radius);
    background: var(--uui-color-surface);
    color: inherit;
    font: inherit;
    font-size: var(--uui-type-small-size);
    cursor: pointer;
  }

  .sk-align-btn:focus-visible {
    outline: 2px solid var(--uui-color-focus);
    outline-offset: 2px;
  }

  .sk-align-btn[aria-checked="true"] {
    border-color: var(--uui-color-selected);
    box-shadow: 0 0 0 1px var(--uui-color-selected);
    background: color-mix(in srgb, var(--uui-color-selected) 12%, var(--uui-color-surface));
  }

  .sk-align-icon {
    display: block;
    width: 1.5rem;
    height: 1rem;
    background:
      linear-gradient(currentColor, currentColor) 0 0 / 100% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 0 50% / 70% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 0 100% / 85% 2px no-repeat;
    opacity: 0.85;
  }

  .sk-align-icon--center {
    background:
      linear-gradient(currentColor, currentColor) 50% 0 / 100% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 50% 50% / 70% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 50% 100% / 85% 2px no-repeat;
  }

  .sk-align-icon--end {
    background:
      linear-gradient(currentColor, currentColor) 100% 0 / 100% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 100% 50% / 70% 2px no-repeat,
      linear-gradient(currentColor, currentColor) 100% 100% / 85% 2px no-repeat;
  }
`;
