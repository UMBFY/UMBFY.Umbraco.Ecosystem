import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { css, customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbNotificationHandler } from "@umbraco-cms/backoffice/notification";

export type RequestNotificationData = { message: string; action: string; open: () => void };

export const REQUEST_NOTIFICATION_ELEMENT = "umbfy-content-studio-request-notification";

/** A message with one button. Umbraco's own message has text only. */
@customElement(REQUEST_NOTIFICATION_ELEMENT)
export class ContentStudioRequestNotificationElement extends UmbLitElement {
  @property({ attribute: false })
  notificationHandler?: UmbNotificationHandler;

  @property({ attribute: false })
  data?: RequestNotificationData;

  #open = () => {
    this.data?.open();
    this.notificationHandler?.close();
  };

  override render() {
    return html`<uui-toast-notification-layout headline=${this.localize.term("contentStudio_sectionLabel")}>
      <p>${this.data?.message}</p>
      <uui-button
        slot="actions"
        look="secondary"
        data-testid="cs-request-notification-open"
        label=${this.data?.action ?? ""}
        @click=${this.#open}
      ></uui-button>
    </uui-toast-notification-layout>`;
  }

  static override styles = [
    UmbTextStyles,
    css`
      p {
        margin: 0;
      }
    `,
  ];
}

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-content-studio-request-notification": ContentStudioRequestNotificationElement;
  }
}
