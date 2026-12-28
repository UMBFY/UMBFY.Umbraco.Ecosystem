import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import { collaborationRealtimeClient, formatConflictMessage, type CollaborationConflictInfo } from "./collaboration-realtime.client.js";
import { CONFLICT_REVIEW_MODAL, type ConflictReviewResult } from "./conflict-review-modal.token.js";
import { compareReviewSnapshots, snapshotReviewData, snapshotsMatch } from "./conflict-review.model.js";
import { requestDiscussion, resourcePath, type ResourceKind } from "./discussions-api.js";
import { selectResourceCulture, workspaceCulture, type ResourceLanguages } from "./resource-language.model.js";

export type CollaborationConflictWorkspaceLike = {
  getHasUnpersistedChanges?: () => boolean;
  getData?: () => unknown;
  getPersistedData?: () => unknown;
  getUnique?: () => string | undefined | null;
  reload?: () => Promise<void>;
};

/** Pure conflict UX helpers — Umbraco workspace adapter stays separate. */
export class CollaborationConflictGuard {
  static buildMessage(conflict: CollaborationConflictInfo | undefined): string | undefined {
    return conflict ? formatConflictMessage(conflict) : undefined;
  }

  static shouldWarnBeforeReload(conflict: CollaborationConflictInfo | undefined): boolean {
    return Boolean(conflict?.hasUnsavedChanges || conflict?.state === "ConflictRisk");
  }

  /** Presence and a clean dirty flag alone cannot establish that this tab saved the current revision. */
  static shouldQuietlyRefreshBaseline(options: {
    state: CollaborationConflictInfo["state"] | undefined;
    workspaceDirty: boolean;
    ownPersistGrace?: boolean;
    soloEditor?: boolean;
  }): boolean {
    return !options.workspaceDirty && Boolean(options.ownPersistGrace) &&
      (options.state === "ConflictRisk" || options.state === "RemoteChangeAvailable");
  }

  static readonly saveAttemptInterceptionSupported = false;
}

function revisionKey(conflict?: CollaborationConflictInfo): string {
  return [conflict?.resourceKey, conflict?.latestRevision, conflict?.baselineRevision,
    conflict?.detectionAvailable, conflict?.state].join(":");
}

function resource(key?: string): { key: string; kind: ResourceKind } | undefined {
  if (!key) return undefined;
  const [kind, unique, extra] = key.split(":");
  return (kind === "content" || kind === "media") && !!unique && !extra &&
    /^[0-9a-f-]{36}$/i.test(unique) ? { kind, key: unique } : undefined;
}

/** Workspace-scoped compare + safe native reload. Opening a review never mutates the workspace. */
export class CollaborationConflictWorkspaceContext extends UmbControllerBase {
  #unsub?: () => void;
  #reloadUnsub?: () => void;
  #reviewUnsub?: () => void;
  #workspace?: CollaborationConflictWorkspaceLike;
  #peek?: (message: string, color?: "warning" | "danger") => void;
  #lastPeekedKey?: string;
  #conflictRiskTimer?: ReturnType<typeof setTimeout>;
  #reviewOpen = false;

  static readonly conflictRiskSettleMs = 600;

  constructor(host: UmbControllerHost) {
    super(host);
    this.consumeContext(UMB_ENTITY_DETAIL_WORKSPACE_CONTEXT, (workspace) => {
      this.#workspace = workspace ? workspace as CollaborationConflictWorkspaceLike : undefined;
    });
    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      this.#peek = notifications ? (message, color = "warning") => {
        notifications.peek(color, { data: { headline: "Collaboration", message } });
      } : undefined;
    });
    this.#unsub = collaborationRealtimeClient.onConflictStateChange(conflict => this.#onConflict(conflict));
    this.#reloadUnsub = collaborationRealtimeClient.registerReloadHandler(() => this.#confirmReload());
    this.#reviewUnsub = collaborationRealtimeClient.registerConflictReviewHandler(() => this.#openReview());
  }

  override hostDisconnected(): void {
    this.#clearConflictRiskTimer();
    this.#unsub?.();
    this.#reloadUnsub?.();
    this.#reviewUnsub?.();
    this.#unsub = undefined;
    this.#reloadUnsub = undefined;
    this.#reviewUnsub = undefined;
    this.#workspace = undefined;
    super.hostDisconnected();
  }

  #isWorkspaceDirty(): boolean {
    return typeof this.#workspace?.getHasUnpersistedChanges === "function"
      ? Boolean(this.#workspace.getHasUnpersistedChanges()) : true;
  }

  #matches(workspace: CollaborationConflictWorkspaceLike, resourceKey: string, unique: string): boolean {
    return this.#workspace === workspace && collaborationRealtimeClient.currentResourceKey === resourceKey &&
      workspace.getUnique?.()?.toLowerCase() === unique.toLowerCase();
  }

  async #openReview(): Promise<boolean> {
    const workspace = this.#workspace;
    const conflict = collaborationRealtimeClient.currentConflict;
    const resourceKey = conflict?.resourceKey;
    const target = resource(resourceKey);
    if (!workspace || !target || !resourceKey || !this.#matches(workspace, resourceKey, target.key)) return false;
    if (this.#reviewOpen) return true;
    this.#reviewOpen = true;
    const isCurrent = () => this.#matches(workspace, resourceKey, target.key);
    try {
      await umbOpenModal(this, CONFLICT_REVIEW_MODAL, { data: {
        isCurrent,
        load: () => this.#compare(workspace, target, resourceKey),
        reload: () => isCurrent() ? this.#confirmReload() : Promise.resolve(false),
        subscribe: (invalidate) => {
          let previous = revisionKey(collaborationRealtimeClient.currentConflict);
          return collaborationRealtimeClient.onConflictStateChange(current => {
            const next = revisionKey(current);
            if (!isCurrent() || next !== previous) invalidate();
            previous = next;
          });
        },
      } });
    } catch { /* Native sidebar cancellation leaves the draft unchanged. */ }
    finally { this.#reviewOpen = false; }
    return true;
  }

  async #compare(workspace: CollaborationConflictWorkspaceLike, target: { key: string; kind: ResourceKind },
    resourceKey: string): Promise<ConflictReviewResult> {
    const fail = (message: string): ConflictReviewResult => ({ message });
    if (!this.#matches(workspace, resourceKey, target.key)) return fail("The original workspace is no longer available.");
    const path = location.pathname;
    const before = collaborationRealtimeClient.currentConflict;
    if (!before?.detectionAvailable || !before.latestRevision || before.resourceKey !== resourceKey)
      return fail("The saved revision is unavailable. Return to editing and try again when Collaboration reconnects.");
    const original = snapshotReviewData(workspace.getPersistedData?.(), target.key);
    const mine = snapshotReviewData(workspace.getData?.(), target.key);
    if (!original || !mine) return fail("The native workspace has no comparable saved baseline. Review the content manually.");
    const auth = await this.getContext(UMB_AUTH_CONTEXT);
    if (!auth) return fail("Your backoffice session is unavailable.");
    const config = await auth.getOpenApiConfiguration();
    // Read through existing native/resource permission gates; do not update the live native detail store.
    const languages = await requestDiscussion<ResourceLanguages>(config, resourcePath(target.kind, target.key) + "/languages");
    const culture = selectResourceCulture(languages, workspaceCulture(path, target.kind, target.key));
    if (culture === undefined) return fail("Open a saved language variant you can access before comparing changes.");
    const nativePath = (target.kind === "content" ? "document/" : "media/") + encodeURIComponent(target.key);
    const saved = await requestDiscussion<unknown>(config, nativePath);
    const confirmed = await requestDiscussion<ResourceLanguages>(config, resourcePath(target.kind, target.key) + "/languages");
    if (selectResourceCulture(confirmed, culture) !== culture) return fail("Access to the selected language has changed.");
    const after = await collaborationRealtimeClient.getConflictState();
    if (!this.#matches(workspace, resourceKey, target.key) || location.pathname !== path ||
        revisionKey(after) !== revisionKey(before) ||
        !snapshotsMatch(original, snapshotReviewData(workspace.getPersistedData?.(), target.key)) ||
        !snapshotsMatch(mine, snapshotReviewData(workspace.getData?.(), target.key)))
      return fail("The workspace or saved revision changed during review. Refresh the comparison.");
    const latest = snapshotReviewData(saved, target.key);
    const comparison = latest && compareReviewSnapshots(original, mine, latest, culture);
    return comparison ? { comparison, resourceName: before.displayName, dirty: this.#isWorkspaceDirty() } :
      fail("The saved content could not be compared safely. Review it in the native editor.");
  }

  async #confirmReload(): Promise<boolean> {
    const workspace = this.#workspace;
    const key = collaborationRealtimeClient.currentResourceKey;
    const target = resource(key);
    if (!workspace || !key || !target || !this.#matches(workspace, key, target.key)) return false;
    if (this.#isWorkspaceDirty() && !window.confirm("Reload the latest version? Your unsaved changes may be lost.")) return false;
    if (!this.#matches(workspace, key, target.key)) return false;
    return this.reloadLatest({ confirmDestructive: true });
  }

  async reloadLatest(options?: { confirmDestructive?: boolean }): Promise<boolean> {
    const workspace = this.#workspace;
    const key = collaborationRealtimeClient.currentResourceKey;
    const target = resource(key);
    if (!workspace || !key || !target || !this.#matches(workspace, key, target.key)) return false;
    if (this.#isWorkspaceDirty() && !options?.confirmDestructive) {
      this.#peek?.("Reload will discard your unsaved changes. Confirm to continue.", "danger");
      return false;
    }
    if (!workspace.reload) {
      this.#peek?.("Reload is not available in this workspace.", "warning");
      return false;
    }
    await workspace.reload();
    if (!this.#matches(workspace, key, target.key) || this.#isWorkspaceDirty()) return false;
    await collaborationRealtimeClient.refreshBaseline();
    return true;
  }

  async confirmSuccessfulSave(): Promise<void> {
    if (!this.#isWorkspaceDirty() && collaborationRealtimeClient.isInOwnPersistGrace())
      await collaborationRealtimeClient.refreshBaseline();
  }

  #clearConflictRiskTimer(): void {
    if (this.#conflictRiskTimer !== undefined) clearTimeout(this.#conflictRiskTimer);
    this.#conflictRiskTimer = undefined;
  }

  #onConflict(conflict: CollaborationConflictInfo | undefined): void {
    this.#clearConflictRiskTimer();
    if (!conflict || conflict.state === "None") return;
    // Give the native persistence observable time to report an actual save before showing a peek.
    this.#conflictRiskTimer = setTimeout(() => {
      this.#conflictRiskTimer = undefined;
      const current = collaborationRealtimeClient.currentConflict;
      if (current && revisionKey(current) === revisionKey(conflict)) this.#presentConflict(current);
    }, CollaborationConflictWorkspaceContext.conflictRiskSettleMs);
  }

  #presentConflict(conflict: CollaborationConflictInfo): void {
    if (CollaborationConflictGuard.shouldQuietlyRefreshBaseline({
      state: conflict.state, workspaceDirty: this.#isWorkspaceDirty(),
      ownPersistGrace: collaborationRealtimeClient.isInOwnPersistGrace(),
    })) return;
    const message = CollaborationConflictGuard.buildMessage(conflict);
    if (!message || !this.#peek) return;
    const key = revisionKey(conflict);
    if (this.#lastPeekedKey === key) return;
    this.#lastPeekedKey = key;
    this.#peek(message, conflict.state === "ConflictRisk" ? "danger" : "warning");
  }
}
export { CollaborationConflictWorkspaceContext as api };
