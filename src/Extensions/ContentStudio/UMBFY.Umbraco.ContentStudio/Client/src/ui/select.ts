import { css, html } from "@umbraco-cms/backoffice/external/lit";

export type SelectChoice = {
  name: string;
  value: string;
  selected?: boolean;
  disabled?: boolean;
};

/**
 * Options for a native select. `selected` is bound as a property: the attribute stops working once a
 * person has picked something, and `.value` on the select is applied before its options exist.
 */
export function selectOptions(choices: readonly SelectChoice[]) {
  return choices.map(
    (choice) => html`<option value=${choice.value} .selected=${!!choice.selected} ?disabled=${!!choice.disabled}>
      ${choice.name}
    </option>`,
  );
}

/** The one look every Content Studio dropdown shares, matching Umbraco's own form fields. */
export const contentStudioSelectStyles = css`
  select {
    appearance: none;
    box-sizing: border-box;
    width: 100%;
    max-width: 100%;
    min-height: 40px;
    margin: 0;
    padding: var(--uui-size-1, 3px) 36px var(--uui-size-1, 3px) var(--uui-size-space-4, 12px);
    border: 1px solid var(--uui-color-border, #d8d7d9);
    border-radius: var(--uui-border-radius, 3px);
    background-color: var(--uui-color-surface, #fff);
    background-image: linear-gradient(45deg, transparent 50%, currentColor 50%),
      linear-gradient(135deg, currentColor 50%, transparent 50%);
    background-position:
      right 18px center,
      right 13px center;
    background-repeat: no-repeat;
    background-size: 5px 5px;
    color: var(--uui-color-text, #060606);
    font: inherit;
    font-weight: 400;
    line-height: 1.4;
    text-overflow: ellipsis;
    cursor: pointer;
    transition: border-color 120ms ease;
  }

  select:hover:not(:disabled) {
    border-color: var(--uui-color-border-emphasis, #a1a1a1);
  }

  select:focus-visible {
    outline: calc(2px * var(--uui-show-focus-outline, 1)) solid var(--uui-color-focus, #3544b1);
    outline-offset: 1px;
  }

  select:disabled {
    background-color: var(--uui-color-disabled, #f6f6f7);
    border-color: var(--uui-color-disabled-standalone, #d8d7d9);
    color: var(--uui-color-disabled-contrast, #a1a1a1);
    cursor: not-allowed;
  }

  option {
    background-color: var(--uui-color-surface, #fff);
    color: var(--uui-color-text, #060606);
  }
`;
