import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import {
  collaborationRealtimeClient,
  formatConflictMessage,
  type CollaborationConflictInfo,
} from "./collaboration-realtime.client.js";

export type CollaborationConflictWorkspaceLike = {
  getHasUnpersistedChanges?: () => boolean;
  reload?: () => Promise<void>;
};

/**
 * Pure conflict UX helpers — Umbraco workspace adapter stays separate.
 */
export class CollaborationConflictGuard {
  static buildMessage(conflict: CollaborationConflictInfo | undefined): string | undefined {
    if (!conflict) {
      return undefined;
    }
    return formatConflictMessage(conflict);
  }

  static shouldWarnBeforeReload(conflict: CollaborationConflictInfo | undefined): boolean {
    return Boolean(conflict?.hasUnsavedChanges || conflict?.state === "ConflictRisk");
  }

  /**
   * Own-save race: ContentSaved evaluates ConflictRisk while this tab still reported
   * UnsavedChanges. Once the workspace is clean, refresh baseline instead of warning.
   */
  static shouldQuietlyRefreshBaseline(options: {
    state: CollaborationConflictInfo["state"] | undefined;
    workspaceDirty: boolean;
  }): boolean {
    return options.state === "ConflictRisk" && !options.workspaceDirty;
  }

  /**
   * Save interception via undocumented DOM/monkey-patch is intentionally unsupported.
   * Persistent conflict warning remains the supported COL-06 pre-save awareness path.
   */
  static readonly saveAttemptInterceptionSupported = false;
}

/**
 * Workspace-scoped conflict awareness: persistent warning, safe reload, baseline refresh.
 * Never auto-reloads and never discards dirty state without explicit confirmation.
 */
export class CollaborationConflictWorkspaceContext extends UmbControllerBase {
  #unsub?: () => void;
  #reloadUnsub?: () => void;
  #workspace?: CollaborationConflictWorkspaceLike;
  #peek?: (message: string, color?: "warning" | "danger") => void;
  #lastPeekedKey?: string;
  #conflictRiskTimer?: ReturnType<typeof setTimeout>;

  /** Delay before surfacing ConflictRisk — own-save races clear dirty within this window. */
  static readonly conflictRiskSettleMs = 600;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT, (workspace) => {
      this.#workspace = workspace
        ? (workspace as CollaborationConflictWorkspaceLike)
        : undefined;
    });

    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      this.#peek = notifications
        ? (message: string, color: "warning" | "danger" = "warning") => {
            notifications.peek(color, {
              data: {
                headline: "Collaboration",
                message,
              },
            });
          }
        : undefined;
    });

    this.#unsub = collaborationRealtimeClient.onConflictStateChange((conflict) => {
      this.#onConflict(conflict);
    });

    this.#reloadUnsub = collaborationRealtimeClient.registerReloadHandler(async () => {
      const conflict = collaborationRealtimeClient.currentConflict;
      const dirty =
        typeof this.#workspace?.getHasUnpersistedChanges === "function"
          ? Boolean(this.#workspace.getHasUnpersistedChanges())
          : Boolean(conflict?.hasUnsavedChanges);

      if (dirty) {
        const confirmed = window.confirm(
          "Reload the latest version? Your unsaved changes may be lost.",
        );
        if (!confirmed) {
          return true; // handled — user cancelled
        }
        return this.reloadLatest({ confirmDestructive: true });
      }

      return this.reloadLatest({ confirmDestructive: true });
    });
  }

  override hostDisconnected(): void {
    this.#clearConflictRiskTimer();
    this.#unsub?.();
    this.#unsub = undefined;
    this.#reloadUnsub?.();
    this.#reloadUnsub = undefined;
    this.#workspace = undefined;
    super.hostDisconnected();
  }

  #isWorkspaceDirty(): boolean {
    if (typeof this.#workspace?.getHasUnpersistedChanges === "function") {
      return Boolean(this.#workspace.getHasUnpersistedChanges());
    }
    return Boolean(collaborationRealtimeClient.currentConflict?.hasUnsavedChanges);
  }

  #clearConflictRiskTimer(): void {
    if (this.#conflictRiskTimer !== undefined) {
      clearTimeout(this.#conflictRiskTimer);
      this.#conflictRiskTimer = undefined;
    }
  }

  async reloadLatest(options?: { confirmDestructive?: boolean }): Promise<boolean> {
    const conflict = collaborationRealtimeClient.currentConflict;
    const dirty =
      typeof this.#workspace?.getHasUnpersistedChanges === "function"
        ? Boolean(this.#workspace.getHasUnpersistedChanges())
        : Boolean(conflict?.hasUnsavedChanges);

    if (dirty && !options?.confirmDestructive) {
      this.#peek?.(
        "Reload will discard your unsaved changes. Confirm to continue.",
        "danger",
      );
      return false;
    }

    if (typeof this.#workspace?.reload !== "function") {
      this.#peek?.("Reload is not available in this workspace.", "warning");
      return false;
    }

    await this.#workspace.reload();
    await collaborationRealtimeClient.refreshBaseline();
    return true;
  }

  /** After a successful own save when workspace is clean — advances this session only. */
  async confirmSuccessfulSave(): Promise<void> {
    if (this.#isWorkspaceDirty()) {
      return;
    }
    await collaborationRealtimeClient.refreshBaseline();
  }

  #onConflict(conflict: CollaborationConflictInfo | undefined): void {
    this.#clearConflictRiskTimer();

    if (!conflict || conflict.state === "None") {
      return;
    }

    // Own-save race: ContentSaved evaluates while this tab still reports UnsavedChanges,
    // producing ConflictRisk against the revision we just wrote. Once the workspace is clean,
    // advance baseline quietly — do not toast "changed while you were editing".
    if (conflict.state === "ConflictRisk") {
      this.#conflictRiskTimer = setTimeout(() => {
        this.#conflictRiskTimer = undefined;
        void this.#settleConflictRisk();
      }, CollaborationConflictWorkspaceContext.conflictRiskSettleMs);
      return;
    }

    this.#presentConflict(conflict);
  }

  async #settleConflictRisk(): Promise<void> {
    const conflict = collaborationRealtimeClient.currentConflict;
    if (!conflict || conflict.state !== "ConflictRisk") {
      return;
    }

    if (!this.#isWorkspaceDirty()) {
      await collaborationRealtimeClient.refreshBaseline();
      return;
    }

    this.#presentConflict(conflict);
  }

  #presentConflict(conflict: CollaborationConflictInfo): void {
    if (
      CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
        state: conflict.state,
        workspaceDirty: this.#isWorkspaceDirty(),
      })
    ) {
      void collaborationRealtimeClient.refreshBaseline();
      return;
    }

    const message = CollaborationConflictGuard.buildMessage(conflict);
    if (!message || !this.#peek) {
      return;
    }

    const key = `${conflict.resourceKey}:${conflict.state}:${conflict.latestRevision}`;
    if (this.#lastPeekedKey === key) {
      return;
    }
    this.#lastPeekedKey = key;
    this.#peek(message, conflict.state === "ConflictRisk" ? "danger" : "warning");
  }
}

export { CollaborationConflictWorkspaceContext as api };
