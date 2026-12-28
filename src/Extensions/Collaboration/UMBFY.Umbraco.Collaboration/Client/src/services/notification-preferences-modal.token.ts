import { UmbModalToken } from "@umbraco-cms/backoffice/modal";

export interface NotificationPreferences {
  mentions: boolean;
  replies: boolean;
  taskReminders: boolean;
}

export const NOTIFICATION_PREFERENCES_PATH = "umbfy/collaboration/inbox/preferences";
export const NOTIFICATION_PREFERENCES_MODAL_ALIAS = "UMBFY.Collaboration.NotificationPreferences";
export const NOTIFICATION_PREFERENCES_MODAL = new UmbModalToken<Record<string, never>, NotificationPreferences>(
  NOTIFICATION_PREFERENCES_MODAL_ALIAS, { modal: { type: "sidebar", size: "small" } });
