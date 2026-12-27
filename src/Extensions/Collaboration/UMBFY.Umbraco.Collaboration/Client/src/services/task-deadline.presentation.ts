import { css, html, nothing } from "@umbraco-cms/backoffice/external/lit";
import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { localDate, taskDeadline, type EditorialTask } from "./editorial-task.model.js";

/** Re-render long-lived task views when the editor's local calendar day changes. */
export class TaskDeadlineClock {
  today = localDate();
  #timer?: number;

  constructor(private readonly host: UmbLitElement) {
    host.addController(this);
  }

  hostConnected(): void {
    this.#refresh();
    this.#timer = window.setInterval(this.#refresh, 60_000);
    document.addEventListener("visibilitychange", this.#refresh);
  }

  hostDisconnected(): void {
    window.clearInterval(this.#timer);
    document.removeEventListener("visibilitychange", this.#refresh);
  }

  #refresh = (): void => {
    const today = localDate();
    if (today !== this.today) {
      this.today = today;
      this.host.requestUpdate();
    }
  };
}

export function renderTaskDeadline(task: EditorialTask, today: string) {
  if (!task.dueDate) return "No due date";
  const deadline = taskDeadline(task, today);
  return html`<span class="task-deadline">
    <time datetime=${task.dueDate}>${task.dueDate}</time>
    ${deadline ? html`<uui-tag color=${deadline.color}>${deadline.label}</uui-tag>` : nothing}
  </span>`;
}

// Native theme colors keep the visual cue compatible with light and dark backoffice themes.
export const taskDeadlineStyles = css`
  [data-task-deadline="overdue"] {
    --deadline-accent: var(--uui-color-danger);
    --deadline-tint: color-mix(in srgb, var(--deadline-accent) 9%, var(--uui-color-surface));
  }
  [data-task-deadline="today"] {
    --deadline-accent: var(--uui-color-warning);
    --deadline-tint: color-mix(in srgb, var(--deadline-accent) 14%, var(--uui-color-surface));
  }
  [data-task-deadline="soon"] {
    --deadline-accent: var(--uui-color-warning);
    --deadline-tint: color-mix(in srgb, var(--deadline-accent) 7%, var(--uui-color-surface));
  }
  .task-deadline { display: inline-flex; flex-wrap: wrap; gap: 6px; align-items: center; }
  .task-deadline time { white-space: nowrap; font-variant-numeric: tabular-nums; }
`;
