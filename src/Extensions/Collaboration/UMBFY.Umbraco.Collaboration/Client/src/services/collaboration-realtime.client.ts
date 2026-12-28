import {
  HubConnectionBuilder,
  HubConnectionState,
  LogLevel,
} from "@umbraco-cms/backoffice/external/signalr";
import type { HubConnection } from "@umbraco-cms/backoffice/external/signalr";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_SERVER_CONTEXT } from "@umbraco-cms/backoffice/server";
import {
  collaboratorsFromBucket,
  createEmptyResourcePresenceIndex,
  normalizeResourceKey,
  upsertResourceUsers,
  type ResourcePresenceIndex,
} from "./collaboration-resource-presence.index.js";

export type CollaborationTransportClientState =
  | "Disconnected"
  | "Connecting"
  | "Connected"
  | "Reconnecting";

export type CollaborationTransportStateListener = (
  state: CollaborationTransportClientState,
) => void;

export type UserPresenceStatus = "Online" | "Away" | "Offline";

export interface PresenceUser {
  userKey: string;
  displayName: string;
  status: UserPresenceStatus;
  lastSeenAt: string;
  lastActiveAt: string;
  activeSessionCount: number;
}

export type PresenceUsersListener = (users: PresenceUser[]) => void;

export interface ResourcePresenceUser {
  userKey: string;
  displayName: string;
  sessionCount: number;
}

export interface ResourcePresenceInfo {
  resourceKey: string;
  resourceType: string;
  resourceId: string;
  displayName: string;
}

export type ResourceActivity = "Viewing" | "Editing" | "UnsavedChanges";

export interface ResourceCollaborator {
  userKey: string;
  displayName: string;
  status: string;
  activity: ResourceActivity;
  hasUnsavedChanges: boolean;
  sessionCount: number;
}

/** Per online user, optional current resource label(s) for minimal header UX. */
export type PresenceLocationMap = ReadonlyMap<string, string>;

export type PresenceLocationsListener = (locations: PresenceLocationMap) => void;

export type ResourceAwarenessListener = (
  collaborators: readonly ResourceCollaborator[],
) => void;

export type CollaborationChangeType = "Saved" | "Published";

export interface CollaborationChangeNotification {
  eventId: string;
  resourceKey: string;
  resourceType: string;
  resourceId: string;
  displayName: string;
  changeType: CollaborationChangeType;
  actorKind: "User" | "System";
  actorKey?: string;
  actorDisplayName: string;
  occurredAt: string;
  culture?: string;
  revision?: string;
}

export type ChangeNotificationListener = (
  notification: CollaborationChangeNotification,
) => void;

export type CollaborationConflictState =
  | "None"
  | "RemoteChangeAvailable"
  | "ConflictRisk";

export interface CollaborationConflictInfo {
  state: CollaborationConflictState;
  detectionAvailable: boolean;
  resourceKey?: string;
  displayName?: string;
  baselineRevision?: string;
  latestRevision?: string;
  hasUnsavedChanges: boolean;
  serverUtc?: string;
}

export type ConflictStateListener = (
  conflict: CollaborationConflictInfo | undefined,
) => void;

export type ResourcePresenceIndexListener = (index: ResourcePresenceIndex) => void;

export interface TeamPulseOpenRequest {
  /** Optional resource filter (`content:<guid>` / `media:<guid>`). */
  resourceKey?: string;
  displayName?: string;
}

export type TeamPulseOpenListener = (request: TeamPulseOpenRequest) => void;

export const COLLABORATION_HUB_PATH = "/umbraco/collaborationHub";

/** Matches server PresenceOptions.HeartbeatInterval default. */
export const PRESENCE_HEARTBEAT_INTERVAL_MS = 20_000;

/** Local coarse activity window before treating the tab as inactive. */
export const PRESENCE_LOCAL_AWAY_AFTER_MS = 60_000;

/** Minimum gap between local activity signal updates. */
export const PRESENCE_ACTIVITY_THROTTLE_MS = 5_000;

/**
 * Client coalesce window for hub SetActivity calls.
 * Keeps normal typing/evaluate storms from mapping 1:1 onto the 100ms server throttle.
 */
export const SET_ACTIVITY_COALESCE_MS = 75;

interface PresenceUserDto {
  userKey: string;
  displayName: string;
  status: string;
  lastSeenAt: string;
  lastActiveAt: string;
  activeSessionCount: number;
}

interface PresenceChangeDto {
  changeType: string;
  user: PresenceUserDto;
}

interface PresenceSnapshotDto {
  users: PresenceUserDto[];
  selfUserKey?: string;
  SelfUserKey?: string;
  serverUtc: string;
}

interface ResourcePresenceUserDto {
  userKey: string;
  displayName: string;
  sessionCount: number;
}

interface ResourcePresenceDto {
  resourceKey: string;
  resourceType: string;
  resourceId: string;
  displayName: string;
}

interface ResourcePresenceSnapshotDto {
  resource: ResourcePresenceDto;
  users: ResourcePresenceUserDto[];
  serverUtc: string;
}

interface ResourcePresenceChangeDto {
  changeType: string;
  resource: ResourcePresenceDto;
  user: ResourcePresenceUserDto;
  usersOnResource: ResourcePresenceUserDto[];
}

interface ResourceCollaboratorDto {
  userKey: string;
  displayName: string;
  status: string;
  activity: string;
  hasUnsavedChanges: boolean;
  sessionCount: number;
}

interface ResourceAwarenessSnapshotDto {
  resource: ResourcePresenceDto;
  collaborators: ResourceCollaboratorDto[];
  serverUtc: string;
}

interface ResourceActivityChangeDto {
  changeType: string;
  resource: ResourcePresenceDto;
  user: ResourceCollaboratorDto;
  collaborators: ResourceCollaboratorDto[];
}

interface ChangeNotificationDto {
  eventId: string;
  resource: ResourcePresenceDto;
  changeType: string;
  actor: {
    kind: string;
    actorKey?: string;
    displayName: string;
  };
  occurredAt: string;
  culture?: string;
  revision?: string;
}

interface ConflictStateDto {
  state: string;
  detectionAvailable: boolean;
  resource?: ResourcePresenceDto;
  baselineRevision?: string;
  latestRevision?: string;
  hasUnsavedChanges: boolean;
  serverUtc: string;
}

/**
 * Shared transport client. Prevents duplicate connections from repeated
 * initialization while allowing explicit start/stop and disposal.
 */
export class CollaborationRealtimeClient {
  #connection?: HubConnection;
  #startPromise?: Promise<void>;
  #state: CollaborationTransportClientState = "Disconnected";
  #listeners = new Set<CollaborationTransportStateListener>();
  #presenceListeners = new Set<PresenceUsersListener>();
  #locationListeners = new Set<PresenceLocationsListener>();
  #awarenessListeners = new Set<ResourceAwarenessListener>();
  #changeListeners = new Set<ChangeNotificationListener>();
  #inboxListeners = new Set<() => void>();
  #conflictListeners = new Set<ConflictStateListener>();
  #resourcePresenceListeners = new Set<ResourcePresenceIndexListener>();
  #teamPulseOpenListeners = new Set<TeamPulseOpenListener>();
  #currentConflict?: CollaborationConflictInfo;
  /** UI-only dismiss; does not clear server baseline/stale state. */
  #conflictUiDismissed = false;
  /**
   * After leaving UnsavedChanges (own save/publish), briefly treat clean-workspace
   * conflict pushes as own-write races instead of "review latest".
   */
  #ownPersistGraceUntil = 0;
  #ownPersistResourceKey?: string;
  #presenceHydrated = false;
  #reloadHandlers = new Set<() => Promise<boolean>>();
  #reviewHandlers = new Set<() => Promise<boolean>>();
  #disposed = false;
  #heartbeatTimer?: ReturnType<typeof setInterval>;
  #users = new Map<string, PresenceUser>();
  /** userKey → resource display label for minimal header list */
  #locations = new Map<string, string>();
  /** resourceKey → unique collaborators (central map for Team Pulse filter / future tree). */
  #resourcePresenceIndex: ResourcePresenceIndex = createEmptyResourcePresenceIndex();
  #teamPulseFocusKey?: string;
  #currentResourceKey?: string;
  #currentResourceLabel?: string;
  #currentResourceActivity: ResourceActivity = "Viewing";
  #currentResourceCollaborators: ResourceCollaborator[] = [];
  #lastActivityAt = Date.now();
  #activityCleanup?: () => void;
  #activityThrottleUntil = 0;
  /**
   * Server-derived authenticated user key (from Heartbeat ack).
   * Never taken from client-claimed identity or display name.
   */
  #authenticatedUserKey?: string;
  /** Monotonic claim generation so stale SetCurrentResource responses cannot overwrite newer navigation. */
  #resourceClaimGeneration = 0;
  /** Monotonic activity generation so stale SetActivity responses cannot overwrite newer activity. */
  #activityClaimGeneration = 0;
  /** Latest activity waiting to flush through the coalesce scheduler. */
  #pendingActivity?: ResourceActivity;
  #activityFlushTimer?: ReturnType<typeof setTimeout>;
  #activityFlushInFlight = false;
  #activityFlushForce = false;
  #activityFlushPromise?: Promise<void>;

  get state(): CollaborationTransportClientState {
    return this.#state;
  }

  /**
   * Authoritative current user key from Collaboration hub identity.
   * Used to exclude self from collaborator editing warnings.
   */
  get authenticatedUserKey(): string | undefined {
    return this.#authenticatedUserKey;
  }

  get onlineUsers(): PresenceUser[] {
    return [...this.#users.values()]
      .filter((u) => u.status === "Online" || u.status === "Away")
      .sort((a, b) => a.displayName.localeCompare(b.displayName));
  }

  get onlineUserCount(): number {
    return this.onlineUsers.length;
  }

  onStateChange(listener: CollaborationTransportStateListener): () => void {
    this.#listeners.add(listener);
    listener(this.#state);
    return () => this.#listeners.delete(listener);
  }

  onPresenceUsersChange(listener: PresenceUsersListener): () => void {
    this.#presenceListeners.add(listener);
    listener(this.onlineUsers);
    return () => this.#presenceListeners.delete(listener);
  }

  onPresenceLocationsChange(listener: PresenceLocationsListener): () => void {
    this.#locationListeners.add(listener);
    listener(this.#locations);
    return () => this.#locationListeners.delete(listener);
  }

  onCurrentResourceAwarenessChange(
    listener: ResourceAwarenessListener,
  ): () => void {
    this.#awarenessListeners.add(listener);
    listener(this.#currentResourceCollaborators);
    return () => this.#awarenessListeners.delete(listener);
  }

  onDiscussionInboxChanged(listener: () => void): () => void {
    this.#inboxListeners.add(listener);
    return () => this.#inboxListeners.delete(listener);
  }

  onChangeNotification(listener: ChangeNotificationListener): () => void {
    this.#changeListeners.add(listener);
    return () => this.#changeListeners.delete(listener);
  }

  onConflictStateChange(listener: ConflictStateListener): () => void {
    this.#conflictListeners.add(listener);
    listener(this.visibleConflict);
    return () => this.#conflictListeners.delete(listener);
  }

  onResourcePresenceIndexChange(listener: ResourcePresenceIndexListener): () => void {
    this.#resourcePresenceListeners.add(listener);
    listener(this.#resourcePresenceIndex);
    return () => this.#resourcePresenceListeners.delete(listener);
  }

  /**
   * Opens Team Pulse (Header App). Pass a resource key to show that resource only.
   * Intended for future tree indicators / programmatic focus — not DOM tree patching.
   */
  requestOpenTeamPulse(request: TeamPulseOpenRequest = {}): void {
    this.#teamPulseFocusKey = request.resourceKey
      ? normalizeResourceKey(request.resourceKey)
      : undefined;
    for (const listener of this.#teamPulseOpenListeners) {
      listener({
        resourceKey: request.resourceKey,
        displayName: request.displayName,
      });
    }
  }

  onTeamPulseOpenRequest(listener: TeamPulseOpenListener): () => void {
    this.#teamPulseOpenListeners.add(listener);
    return () => this.#teamPulseOpenListeners.delete(listener);
  }

  clearTeamPulseFocus(): void {
    this.#teamPulseFocusKey = undefined;
  }

  get teamPulseFocusKey(): string | undefined {
    return this.#teamPulseFocusKey;
  }

  get resourcePresenceIndex(): ResourcePresenceIndex {
    return this.#resourcePresenceIndex;
  }

  getResourceCollaborators(resourceKey: string): readonly ResourceCollaborator[] {
    const bucket = this.#resourcePresenceIndex.get(normalizeResourceKey(resourceKey));
    return collaboratorsFromBucket(bucket);
  }

  get presenceLocations(): PresenceLocationMap {
    return this.#locations;
  }

  get currentResourceKey(): string | undefined {
    return this.#currentResourceKey;
  }

  get isRecentlyActiveEditor(): boolean {
    return document.visibilityState !== "hidden" &&
      Date.now() - this.#lastActivityAt < PRESENCE_LOCAL_AWAY_AFTER_MS &&
      this.#currentResourceActivity !== "Viewing";
  }

  get currentResourceActivity(): ResourceActivity {
    return this.#currentResourceActivity;
  }

  get currentResourceLabel(): string | undefined {
    return this.#currentResourceLabel;
  }

  get currentResourceCollaborators(): readonly ResourceCollaborator[] {
    return this.#currentResourceCollaborators;
  }

  get currentConflict(): CollaborationConflictInfo | undefined {
    return this.#currentConflict;
  }

  /** True after the first successful presence snapshot for this connection. */
  get presenceHydrated(): boolean {
    return this.#presenceHydrated;
  }

  /** Conflict shown in UI (respects local dismiss until state escalates/changes). */
  get visibleConflict(): CollaborationConflictInfo | undefined {
    if (!this.#currentConflict || this.#conflictUiDismissed) {
      return undefined;
    }
    if (
      this.#currentConflict.state === "None" &&
      this.#currentConflict.detectionAvailable
    ) {
      return undefined;
    }
    return this.#currentConflict;
  }

  /** Dismisses conflict UI only — underlying stale baseline remains. */
  dismissConflictUi(): void {
    this.#conflictUiDismissed = true;
    this.#notifyConflict();
  }

  /**
   * Workspace contexts register a supported reload handler.
   * Header Team Pulse can request reload without DOM hacks.
   */
  registerReloadHandler(handler: () => Promise<boolean>): () => void {
    this.#reloadHandlers.add(handler);
    return () => this.#reloadHandlers.delete(handler);
  }

  async requestReloadLatest(_options?: { confirmDestructive?: boolean }): Promise<boolean> {
    // No workspace = no reload. Never acknowledge a fresh baseline without loading native data.
    for (const handler of this.#reloadHandlers) {
      return handler();
    }
    return false;
  }

  registerConflictReviewHandler(handler: () => Promise<boolean>): () => void {
    this.#reviewHandlers.add(handler);
    return () => this.#reviewHandlers.delete(handler);
  }

  async requestConflictReview(): Promise<boolean> {
    for (const handler of this.#reviewHandlers) {
      if (await handler()) return true;
    }
    return false;
  }

  /** Native persisted-data evidence from this workspace, never a user-level actor or presence guess. */
  markOwnPersistGrace(durationMs = 3000): void {
    this.#ownPersistResourceKey = this.#currentResourceKey;
    this.#ownPersistGraceUntil = Date.now() + Math.max(0, durationMs);
  }

  /** True when no other authenticated collaborators are present on the current resource. */
  isSoloEditorOnCurrentResource(): boolean {
    const self = this.#authenticatedUserKey;
    if (!this.#currentResourceKey) {
      return true;
    }
    return this.#currentResourceCollaborators.every(
      (c) => !self || c.userKey === self,
    );
  }

  isInOwnPersistGrace(): boolean {
    return !!this.#currentResourceKey && this.#ownPersistResourceKey === this.#currentResourceKey && Date.now() < this.#ownPersistGraceUntil;
  }

  async refreshBaseline(): Promise<CollaborationConflictInfo | undefined> {
    const connection = this.#connection;
    if (!connection || connection.state !== HubConnectionState.Connected) {
      return undefined;
    }

    const resourceKey = this.#currentResourceKey;
    const generation = this.#resourceClaimGeneration;
    try {
      const ack = await connection.invoke<{
        accepted?: boolean;
        state?: ConflictStateDto;
      }>("RefreshBaseline");
      if (resourceKey !== this.#currentResourceKey || generation !== this.#resourceClaimGeneration) return undefined;
      if (ack?.state) {
        this.#applyConflictState(ack.state);
      }
      return this.#currentConflict;
    } catch {
      return undefined;
    }
  }

  async getConflictState(): Promise<CollaborationConflictInfo | undefined> {
    const connection = this.#connection;
    if (!connection || connection.state !== HubConnectionState.Connected) {
      return this.#currentConflict;
    }

    const resourceKey = this.#currentResourceKey;
    const generation = this.#resourceClaimGeneration;
    try {
      const ack = await connection.invoke<{
        accepted?: boolean;
        state?: ConflictStateDto;
      }>("GetConflictState");
      if (resourceKey !== this.#currentResourceKey || generation !== this.#resourceClaimGeneration) return undefined;
      if (ack?.state) {
        this.#applyConflictState(ack.state);
      }
      return this.#currentConflict;
    } catch {
      return this.#currentConflict;
    }
  }

  async setCurrentResource(
    claim: {
      resourceType: string;
      resourceId: string;
    },
    options?: { force?: boolean },
  ): Promise<void> {
    const key = `${claim.resourceType}:${claim.resourceId}`;
    const generation = ++this.#resourceClaimGeneration;
    if (key !== this.#currentResourceKey) {
      this.#ownPersistGraceUntil = 0;
      this.#ownPersistResourceKey = undefined;
    }
    const connection = this.#connection;
    if (!connection || connection.state !== HubConnectionState.Connected) {
      // Remember intent so reconnect can restore resource presence.
      this.#currentResourceKey = key;
      this.#currentResourceLabel = undefined;
      this.#currentResourceActivity = "Viewing";
      this.#conflictUiDismissed = false;
      return;
    }

    if (!options?.force && this.#currentResourceKey === key) {
      return;
    }

    try {
      const ack = await connection.invoke<{
        accepted?: boolean;
        snapshot?: ResourcePresenceSnapshotDto;
      }>("SetCurrentResource", {
        resourceType: claim.resourceType,
        resourceId: claim.resourceId,
      });

      if (generation !== this.#resourceClaimGeneration) {
        return;
      }

      if (ack?.accepted !== false) {
        this.#currentResourceKey = key;
        this.#currentResourceLabel = undefined;
        this.#currentResourceActivity = "Viewing";
        this.#conflictUiDismissed = false;
        if (ack?.snapshot) {
          this.#applyResourceSnapshot(ack.snapshot);
        }
        const conflictAck = ack as { conflict?: ConflictStateDto };
        if (conflictAck.conflict) {
          this.#applyConflictState(conflictAck.conflict);
        } else {
          this.#currentConflict = undefined;
          this.#notifyConflict();
        }
      }
    } catch {
      // Transient failures are recovered on next navigation/heartbeat/reconnect.
    }
  }

  async clearCurrentResource(): Promise<void> {
    ++this.#resourceClaimGeneration;
    this.#ownPersistGraceUntil = 0;
    this.#ownPersistResourceKey = undefined;
    const connection = this.#connection;
    const hadResource = this.#currentResourceKey !== undefined;
    this.#currentResourceKey = undefined;
    this.#currentResourceLabel = undefined;
    this.#currentResourceActivity = "Viewing";
    this.#currentResourceCollaborators = [];
    this.#currentConflict = undefined;
    this.#conflictUiDismissed = false;
    this.#notifyAwareness();
    this.#notifyConflict();
    if (!hadResource || !connection || connection.state !== HubConnectionState.Connected) {
      return;
    }

    try {
      await connection.invoke("ClearCurrentResource");
    } catch {
      // ignore
    }
  }

  async setActivity(
    activity: ResourceActivity,
    options?: { force?: boolean },
  ): Promise<void> {
    const connection = this.#connection;
    if (!connection || connection.state !== HubConnectionState.Connected) {
      if (this.#currentResourceKey) {
        this.#currentResourceActivity = activity;
      }
      return;
    }
    if (!this.#currentResourceKey) {
      return;
    }
    if (!options?.force && this.#currentResourceActivity === activity) {
      return;
    }

    // Optimistic local state so UI evaluates do not keep re-queuing the same transition.
    this.#currentResourceActivity = activity;
    this.#pendingActivity = activity;
    if (options?.force) {
      this.#activityFlushForce = true;
      if (this.#activityFlushTimer) {
        clearTimeout(this.#activityFlushTimer);
        this.#activityFlushTimer = undefined;
      }
      this.#activityFlushPromise = undefined;
      await this.#flushPendingActivity();
      return;
    }

    if (!this.#activityFlushPromise) {
      this.#activityFlushPromise = new Promise<void>((resolve) => {
        this.#activityFlushTimer = setTimeout(() => {
          this.#activityFlushTimer = undefined;
          void this.#flushPendingActivity().finally(() => {
            this.#activityFlushPromise = undefined;
            resolve();
          });
        }, SET_ACTIVITY_COALESCE_MS);
      });
    }

    await this.#activityFlushPromise;
  }

  async #flushPendingActivity(): Promise<void> {
    if (this.#activityFlushInFlight) {
      // Wait for the in-flight flush; a newer pending value is drained in its loop.
      while (this.#activityFlushInFlight) {
        await new Promise((r) => setTimeout(r, 5));
      }
      if (!this.#pendingActivity) {
        return;
      }
    }

    this.#activityFlushInFlight = true;
    try {
      while (this.#pendingActivity) {
        const activity = this.#pendingActivity;
        const force = this.#activityFlushForce;
        this.#pendingActivity = undefined;
        this.#activityFlushForce = false;

        const connection = this.#connection;
        if (
          !connection ||
          connection.state !== HubConnectionState.Connected ||
          !this.#currentResourceKey
        ) {
          return;
        }

        const generation = ++this.#activityClaimGeneration;
        try {
          const ack = await connection.invoke<{
            accepted?: boolean;
            changed?: boolean;
            snapshot?: ResourceAwarenessSnapshotDto;
          }>("SetActivity", { activity });

          if (generation !== this.#activityClaimGeneration) {
            continue;
          }

          if (ack?.accepted !== false) {
            this.#currentResourceActivity = activity;
            if (ack?.snapshot) {
              this.#applyAwarenessSnapshot(ack.snapshot);
            }
            const conflictAck = ack as { conflict?: ConflictStateDto };
            if (conflictAck.conflict) {
              this.#applyConflictState(conflictAck.conflict);
            }
          }
        } catch {
          // Transient failures are recovered on next workspace evaluation.
          if (force) {
            return;
          }
        }
      }
    } finally {
      this.#activityFlushInFlight = false;
    }
  }

  async getResourcePresenceSnapshot(
    resourceKey: string,
  ): Promise<ResourcePresenceSnapshotDto | undefined> {
    const connection = this.#connection;
    if (!connection || connection.state !== HubConnectionState.Connected) {
      return undefined;
    }

    try {
      return await connection.invoke<ResourcePresenceSnapshotDto>(
        "GetResourcePresenceSnapshot",
        resourceKey,
      );
    } catch {
      return undefined;
    }
  }

  start(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    if (this.#disposed) {
      return Promise.reject(
        new Error("Collaboration realtime client has been disposed."),
      );
    }

    if (this.#connection?.state === HubConnectionState.Connected) {
      return Promise.resolve();
    }

    if (this.#startPromise) {
      return this.#startPromise;
    }

    // Assign the shared promise synchronously before any await so concurrent
    // start() callers (duplicate auth observers) always dedupe to one connect.
    const inflight = this.#connect(options).finally(() => {
      if (this.#startPromise === inflight) {
        this.#startPromise = undefined;
      }
    });
    this.#startPromise = inflight;
    return inflight;
  }

  async stop(): Promise<void> {
    // External stop cancels any in-flight start so a later start() can run.
    this.#startPromise = undefined;
    await this.#teardownConnection();
  }

  /**
   * Tears down hub state without clearing `#startPromise`.
   * Used by `#connect` so concurrent start() callers still share one attempt.
   * Preserves resource/activity intent and authenticated user key so retry/reconnect
   * can reclaim presence and keep self-filtered awareness.
   */
  async #teardownConnection(): Promise<void> {
    this.#stopHeartbeat();
    this.#detachActivityListeners();
    const connection = this.#connection;
    this.#connection = undefined;
    this.#users.clear();
    this.#locations.clear();
    this.#resourcePresenceIndex = createEmptyResourcePresenceIndex();
    this.#teamPulseFocusKey = undefined;
    this.#currentResourceLabel = undefined;
    this.#currentResourceCollaborators = [];
    this.#currentConflict = undefined;
    this.#conflictUiDismissed = false;
    this.#presenceHydrated = false;
    this.#notifyPresence();
    this.#notifyLocations();
    this.#notifyResourcePresence();
    this.#notifyAwareness();
    this.#notifyConflict();
    this.#setState("Disconnected");
    if (connection) {
      try {
        await connection.stop();
      } catch {
        // Stopping a failed connection must not crash the backoffice.
      }
    }
  }

  async dispose(): Promise<void> {
    this.#disposed = true;
    this.#listeners.clear();
    this.#presenceListeners.clear();
    this.#locationListeners.clear();
    this.#awarenessListeners.clear();
    this.#changeListeners.clear();
    this.#conflictListeners.clear();
    this.#resourcePresenceListeners.clear();
    this.#teamPulseOpenListeners.clear();
    this.#reloadHandlers.clear();
    this.#reviewHandlers.clear();
    await this.stop();
    this.#currentResourceKey = undefined;
    this.#currentResourceLabel = undefined;
    this.#currentResourceActivity = "Viewing";
    this.#authenticatedUserKey = undefined;
    this.#ownPersistGraceUntil = 0;
  }

  /** Test helper to restore a fresh client instance state. */
  resetForTests(): void {
    this.#stopHeartbeat();
    this.#detachActivityListeners();
    if (this.#activityFlushTimer) {
      clearTimeout(this.#activityFlushTimer);
      this.#activityFlushTimer = undefined;
    }
    this.#pendingActivity = undefined;
    this.#activityFlushInFlight = false;
    this.#activityFlushForce = false;
    this.#activityFlushPromise = undefined;
    this.#disposed = false;
    this.#connection = undefined;
    this.#startPromise = undefined;
    this.#listeners.clear();
    this.#presenceListeners.clear();
    this.#locationListeners.clear();
    this.#awarenessListeners.clear();
    this.#changeListeners.clear();
    this.#conflictListeners.clear();
    this.#resourcePresenceListeners.clear();
    this.#teamPulseOpenListeners.clear();
    this.#reloadHandlers.clear();
    this.#reviewHandlers.clear();
    this.#users.clear();
    this.#locations.clear();
    this.#resourcePresenceIndex = createEmptyResourcePresenceIndex();
    this.#teamPulseFocusKey = undefined;
    this.#currentResourceKey = undefined;
    this.#currentResourceLabel = undefined;
    this.#currentResourceActivity = "Viewing";
    this.#currentResourceCollaborators = [];
    this.#currentConflict = undefined;
    this.#conflictUiDismissed = false;
    this.#ownPersistGraceUntil = 0;
    this.#ownPersistResourceKey = undefined;
    this.#presenceHydrated = false;
    this.#authenticatedUserKey = undefined;
    this.#lastActivityAt = Date.now();
    this.#activityThrottleUntil = 0;
    this.#resourceClaimGeneration = 0;
    this.#activityClaimGeneration = 0;
    this.#setState("Disconnected");
  }

  /** Test helper: seed local resource/activity as if already claimed. */
  seedCurrentResourceForTests(
    resourceKey: string,
    activity: ResourceActivity = "Viewing",
  ): void {
    this.#currentResourceKey = resourceKey;
    this.#currentResourceActivity = activity;
    this.#currentResourceLabel = undefined;
    this.#currentResourceCollaborators = [];
  }

  /**
   * Test helper: attach a mock hub connection without negotiating SignalR.
   * Connection must expose `state` and `invoke` like HubConnection.
   */
  attachConnectionForTests(connection: {
    state: HubConnectionState | string | number;
    invoke: (...args: unknown[]) => Promise<unknown>;
  }): void {
    this.#connection = connection as unknown as HubConnection;
    this.#setState("Connected");
  }

  /** Test helper: run reconnect restore path against the attached mock connection. */
  async restoreResourceAfterReconnectForTests(): Promise<void> {
    const connection = this.#connection;
    if (!connection) {
      return;
    }
    await this.#restoreResourceAfterReconnect(connection);
  }

  /** Test helper: run post-connect hydration (snapshot + restore) against the mock hub. */
  async onConnectedForTests(): Promise<void> {
    const connection = this.#connection;
    if (!connection) {
      return;
    }
    await this.#onConnected(connection);
  }

  /** Test helper: expose claim generation counters for race / reconnect proofs. */
  get resourceClaimGenerationForTests(): number {
    return this.#resourceClaimGeneration;
  }

  /** Test helper: seed server-derived identity without SignalR. */
  setAuthenticatedUserKeyForTests(userKey: string | undefined): void {
    this.#authenticatedUserKey = userKey;
  }

  /** Exposes in-flight start promise for duplicate-init tests. */
  get isStarting(): boolean {
    return this.#startPromise !== undefined;
  }

  /** Whether the heartbeat loop is running (test helper). */
  get isHeartbeatRunning(): boolean {
    return this.#heartbeatTimer !== undefined;
  }

  markLocalActivityForTests(at = Date.now()): void {
    this.#lastActivityAt = at;
  }

  /** Test helper to inject a server conflict state without SignalR. */
  applyConflictStateForTests(dto: {
    state: string;
    detectionAvailable: boolean;
    hasUnsavedChanges?: boolean;
    baselineRevision?: string;
    latestRevision?: string;
    resourceKey?: string;
    displayName?: string;
  }): void {
    this.#applyConflictState({
      state: dto.state,
      detectionAvailable: dto.detectionAvailable,
      hasUnsavedChanges: Boolean(dto.hasUnsavedChanges),
      baselineRevision: dto.baselineRevision,
      latestRevision: dto.latestRevision,
      resource: dto.resourceKey
        ? {
            resourceKey: dto.resourceKey,
            resourceType: "content",
            resourceId: "00000000-0000-0000-0000-000000000001",
            displayName: dto.displayName || dto.resourceKey,
          }
        : undefined,
      serverUtc: new Date().toISOString(),
    });
  }

  async #connect(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    // Do not call stop() here — it clears `#startPromise` and allows a second
    // concurrent connect (post-login auth race → stuck "unavailable" until refresh).
    await this.#teardownConnection();
    this.#setState("Connecting");

    const hubUrl = `${options.serverUrl.replace(/\/$/, "")}${COLLABORATION_HUB_PATH}`;
    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: options.accessTokenFactory,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on("PresenceSnapshot", (users: PresenceUserDto[]) => {
      this.#applySnapshot(users);
    });
    connection.on("PresenceChanged", (change: PresenceChangeDto) => {
      this.#applyChange(change);
    });
    connection.on("ResourcePresenceChanged", (change: ResourcePresenceChangeDto) => {
      this.#applyResourceChange(change);
    });
    connection.on("ResourcePresenceSnapshot", (snapshot: ResourcePresenceSnapshotDto) => {
      this.#applyResourceSnapshot(snapshot);
    });
    connection.on("ResourceActivityChanged", (change: ResourceActivityChangeDto) => {
      this.#applyActivityChange(change);
    });
    connection.on("ResourceAwarenessSnapshot", (snapshot: ResourceAwarenessSnapshotDto) => {
      this.#applyAwarenessSnapshot(snapshot);
    });
    connection.on("DiscussionInboxChanged", () => {
      for (const listener of this.#inboxListeners) listener();
    });
    connection.on("ChangeNotificationReceived", (dto: ChangeNotificationDto) => {
      this.#applyChangeNotification(dto);
    });
    connection.on("ConflictStateChanged", (dto: ConflictStateDto) => {
      this.#applyConflictState(dto);
    });

    connection.onreconnecting(() => {
      this.#stopHeartbeat();
      this.#setState("Reconnecting");
    });
    connection.onreconnected(() => {
      void this.#onConnected(connection);
    });
    connection.onclose(() => {
      if (this.#connection === connection) {
        this.#connection = undefined;
        this.#stopHeartbeat();
        this.#users.clear();
        this.#locations.clear();
        this.#resourcePresenceIndex = createEmptyResourcePresenceIndex();
        this.#teamPulseFocusKey = undefined;
        // Keep resource/activity intent + authenticated user key for controller retry reclaim.
        this.#currentResourceLabel = undefined;
        this.#currentResourceCollaborators = [];
        this.#currentConflict = undefined;
        this.#conflictUiDismissed = false;
        this.#presenceHydrated = false;
        this.#notifyPresence();
        this.#notifyLocations();
        this.#notifyResourcePresence();
        this.#notifyAwareness();
        this.#notifyConflict();
        this.#setState("Disconnected");
      }
    });

    this.#connection = connection;
    this.#attachActivityListeners();

    try {
      await connection.start();
      if (this.#connection !== connection) {
        await connection.stop();
        return;
      }
      await this.#onConnected(connection);
    } catch {
      if (this.#connection === connection) {
        this.#connection = undefined;
      }
      this.#stopHeartbeat();
      this.#setState("Disconnected");
    }
  }

  async #onConnected(connection: HubConnection): Promise<void> {
    this.#setState("Connected");
    try {
      const snapshot = await connection.invoke<PresenceSnapshotDto>("GetPresenceSnapshot");
      const selfKey = snapshot?.selfUserKey || snapshot?.SelfUserKey;
      if (selfKey) {
        this.#authenticatedUserKey = selfKey;
      }
      // Hydrated must flip BEFORE presence notify — otherwise the header badge stays on
      // the Connecting loader forever (Connected + presenceReady=false).
      this.#presenceHydrated = true;
      this.#applySnapshot(snapshot?.users ?? []);
    } catch {
      // Snapshot failure must not tear down the transport; heartbeats may still recover.
      this.#presenceHydrated = true;
      this.#notifyPresence();
    }
    this.#startHeartbeat(connection);
    await this.#restoreResourceAfterReconnect(connection);
  }

  /**
   * After SignalR reconnect the hub connection id changes and OnConnectedAsync
   * registers a fresh session without resource/activity. Re-claim the last known
   * resource so collaborators and conflict state converge without navigation.
   */
  async #restoreResourceAfterReconnect(connection: HubConnection): Promise<void> {
    if (this.#disposed || this.#connection !== connection) {
      return;
    }

    const key = this.#currentResourceKey;
    if (!key) {
      return;
    }

    const separator = key.indexOf(":");
    if (separator <= 0 || separator >= key.length - 1) {
      return;
    }

    const resourceType = key.slice(0, separator);
    const resourceId = key.slice(separator + 1);
    const activity = this.#currentResourceActivity;

    await this.setCurrentResource({ resourceType, resourceId }, { force: true });
    if (
      this.#disposed ||
      this.#connection !== connection ||
      this.#currentResourceKey !== key
    ) {
      return;
    }

    if (activity !== "Viewing") {
      await this.setActivity(activity, { force: true });
    }
  }

  #startHeartbeat(connection: HubConnection): void {
    this.#stopHeartbeat();
    const tick = () => {
      void this.#sendHeartbeat(connection);
    };
    tick();
    this.#heartbeatTimer = setInterval(tick, PRESENCE_HEARTBEAT_INTERVAL_MS);
  }

  #stopHeartbeat(): void {
    if (this.#heartbeatTimer !== undefined) {
      clearInterval(this.#heartbeatTimer);
      this.#heartbeatTimer = undefined;
    }
  }

  async #sendHeartbeat(connection: HubConnection): Promise<void> {
    if (this.#disposed || this.#connection !== connection) {
      return;
    }
    if (connection.state !== HubConnectionState.Connected) {
      return;
    }

    const isActive =
      document.visibilityState !== "hidden" &&
      Date.now() - this.#lastActivityAt < PRESENCE_LOCAL_AWAY_AFTER_MS;

    try {
      const ack = await connection.invoke<{
        userKey?: string;
        UserKey?: string;
      }>("Heartbeat", { isActive });
      const userKey = ack?.userKey || ack?.UserKey;
      if (userKey) {
        this.#authenticatedUserKey = userKey;
      }
    } catch {
      // Transient heartbeat failures are recovered by reconnect / next tick.
    }
  }

  #attachActivityListeners(): void {
    if (this.#activityCleanup || typeof window === "undefined") {
      return;
    }

    const onActivity = () => {
      const now = Date.now();
      if (now < this.#activityThrottleUntil) {
        return;
      }
      this.#activityThrottleUntil = now + PRESENCE_ACTIVITY_THROTTLE_MS;
      this.#lastActivityAt = now;
    };

    const windowEvents = ["pointerdown", "keydown", "focus"] as const;
    for (const eventName of windowEvents) {
      window.addEventListener(eventName, onActivity, { passive: true });
    }
    document.addEventListener("visibilitychange", onActivity);

    this.#activityCleanup = () => {
      for (const eventName of windowEvents) {
        window.removeEventListener(eventName, onActivity);
      }
      document.removeEventListener("visibilitychange", onActivity);
    };
  }

  #detachActivityListeners(): void {
    this.#activityCleanup?.();
    this.#activityCleanup = undefined;
  }

  #applySnapshot(users: PresenceUserDto[]): void {
    this.#users.clear();
    for (const dto of users ?? []) {
      const mapped = mapPresenceUser(dto);
      if (mapped && mapped.status !== "Offline") {
        this.#users.set(mapped.userKey, mapped);
      }
    }
    this.#notifyPresence();
  }

  #applyChange(change: PresenceChangeDto): void {
    if (!change?.user) {
      return;
    }
    const mapped = mapPresenceUser(change.user);
    if (!mapped) {
      return;
    }

    if (change.changeType === "UserOffline" || mapped.status === "Offline") {
      this.#users.delete(mapped.userKey);
      this.#locations.delete(mapped.userKey);
      this.#notifyLocations();
    } else {
      this.#users.set(mapped.userKey, mapped);
    }
    this.#notifyPresence();
  }

  #applyResourceSnapshot(snapshot: ResourcePresenceSnapshotDto): void {
    if (!snapshot?.resource) {
      return;
    }
    const label = snapshot.resource.displayName || snapshot.resource.resourceKey;
    if (
      this.#currentResourceKey &&
      snapshot.resource.resourceKey.toLowerCase() === this.#currentResourceKey.toLowerCase()
    ) {
      this.#currentResourceLabel = label;
    }
    for (const user of snapshot.users ?? []) {
      if (user?.userKey) {
        this.#locations.set(user.userKey, formatLocation(label, "Viewing"));
      }
    }
    this.#resourcePresenceIndex = upsertResourceUsers(
      this.#resourcePresenceIndex,
      snapshot.resource,
      (snapshot.users ?? []).map((u) => ({
        userKey: u.userKey,
        displayName: u.displayName,
        sessionCount: u.sessionCount,
        activity: "Viewing" as const,
      })),
    );
    this.#notifyLocations();
    this.#notifyResourcePresence();
  }

  #applyResourceChange(change: ResourcePresenceChangeDto): void {
    if (!change?.resource || !change.user) {
      return;
    }

    const label = change.resource.displayName || change.resource.resourceKey;
    if (change.changeType === "UserLeftResource") {
      const stillPresent = (change.usersOnResource ?? []).some(
        (u) => u.userKey === change.user.userKey,
      );
      if (!stillPresent) {
        // Only clear when the user left this label; another resource may remain.
        const current = this.#locations.get(change.user.userKey);
        if (current?.startsWith(label)) {
          this.#locations.delete(change.user.userKey);
        }
      }
    } else {
      this.#locations.set(change.user.userKey, formatLocation(label, "Viewing"));
    }
    this.#resourcePresenceIndex = upsertResourceUsers(
      this.#resourcePresenceIndex,
      change.resource,
      (change.usersOnResource ?? []).map((u) => ({
        userKey: u.userKey,
        displayName: u.displayName,
        sessionCount: u.sessionCount,
        activity: "Viewing" as const,
      })),
    );
    this.#notifyLocations();
    this.#notifyResourcePresence();
  }

  #applyAwarenessSnapshot(snapshot: ResourceAwarenessSnapshotDto): void {
    if (!snapshot?.resource) {
      return;
    }

    const label = snapshot.resource.displayName || snapshot.resource.resourceKey;
    const collaborators = (snapshot.collaborators ?? [])
      .map(mapCollaborator)
      .filter((c): c is ResourceCollaborator => c !== undefined);

    for (const collaborator of collaborators) {
      this.#locations.set(
        collaborator.userKey,
        formatLocation(label, collaborator.activity),
      );
    }

    this.#resourcePresenceIndex = upsertResourceUsers(
      this.#resourcePresenceIndex,
      snapshot.resource,
      collaborators,
    );

    if (
      this.#currentResourceKey &&
      snapshot.resource.resourceKey.toLowerCase() === this.#currentResourceKey.toLowerCase()
    ) {
      this.#currentResourceLabel = label;
      this.#currentResourceCollaborators = collaborators;
      this.#notifyAwareness();
    }

    this.#notifyLocations();
    this.#notifyResourcePresence();
  }

  #applyActivityChange(change: ResourceActivityChangeDto): void {
    if (!change?.resource || !change.user) {
      return;
    }

    const label = change.resource.displayName || change.resource.resourceKey;
    const collaborators = (change.collaborators ?? [])
      .map(mapCollaborator)
      .filter((c): c is ResourceCollaborator => c !== undefined);

    if (change.changeType === "ActivityCleared") {
      const stillPresent = collaborators.some((c) => c.userKey === change.user.userKey);
      if (!stillPresent) {
        const current = this.#locations.get(change.user.userKey);
        if (current?.startsWith(label)) {
          this.#locations.delete(change.user.userKey);
        }
      } else {
        for (const collaborator of collaborators) {
          this.#locations.set(
            collaborator.userKey,
            formatLocation(label, collaborator.activity),
          );
        }
      }
    } else {
      const mapped = mapCollaborator(change.user);
      if (mapped) {
        this.#locations.set(mapped.userKey, formatLocation(label, mapped.activity));
      }
      for (const collaborator of collaborators) {
        this.#locations.set(
          collaborator.userKey,
          formatLocation(label, collaborator.activity),
        );
      }
    }

    this.#resourcePresenceIndex = upsertResourceUsers(
      this.#resourcePresenceIndex,
      change.resource,
      collaborators,
    );

    if (
      this.#currentResourceKey &&
      change.resource.resourceKey.toLowerCase() === this.#currentResourceKey.toLowerCase()
    ) {
      this.#currentResourceCollaborators = collaborators;
      this.#notifyAwareness();
    }

    this.#notifyLocations();
    this.#notifyResourcePresence();
  }

  #applyChangeNotification(dto: ChangeNotificationDto): void {
    const mapped = mapChangeNotification(dto);
    if (!mapped) {
      return;
    }

    // An authenticated actor is a user, not a tab. A same-account save in
    // another tab must not mark this workspace as freshly persisted.
    if (mapped.resourceKey === this.#currentResourceKey &&
        (mapped.actorKind !== "User" || mapped.actorKey?.toLowerCase() !== this.#authenticatedUserKey?.toLowerCase())) {
      this.#ownPersistGraceUntil = 0;
      this.#ownPersistResourceKey = undefined;
    }

    for (const listener of this.#changeListeners) {
      listener(mapped);
    }
  }

  #applyConflictState(dto: ConflictStateDto): void {
    const mapped = mapConflictState(dto);
    const previous = this.#currentConflict;
    this.#currentConflict = mapped;

    // Re-show UI when state escalates or latest revision advances after a dismiss.
    if (
      this.#conflictUiDismissed &&
      mapped &&
      (mapped.state === "ConflictRisk" ||
        mapped.state !== previous?.state ||
        mapped.latestRevision !== previous?.latestRevision)
    ) {
      if (mapped.state !== "None" || !mapped.detectionAvailable) {
        this.#conflictUiDismissed = false;
      }
    }

    this.#notifyConflict();
  }

  #notifyPresence(): void {
    const users = this.onlineUsers;
    for (const listener of this.#presenceListeners) {
      listener(users);
    }
  }

  #notifyLocations(): void {
    for (const listener of this.#locationListeners) {
      listener(this.#locations);
    }
  }

  #notifyResourcePresence(): void {
    for (const listener of this.#resourcePresenceListeners) {
      listener(this.#resourcePresenceIndex);
    }
  }

  #notifyAwareness(): void {
    for (const listener of this.#awarenessListeners) {
      listener(this.#currentResourceCollaborators);
    }
  }

  #notifyConflict(): void {
    const visible = this.visibleConflict;
    for (const listener of this.#conflictListeners) {
      listener(visible);
    }
  }

  #setState(state: CollaborationTransportClientState): void {
    this.#state = state;
    for (const listener of this.#listeners) {
      listener(state);
    }
  }
}

function mapPresenceUser(dto: PresenceUserDto): PresenceUser | undefined {
  if (!dto?.userKey) {
    return undefined;
  }

  const status = normalizeStatus(dto.status);
  return {
    userKey: dto.userKey,
    displayName: dto.displayName || "Backoffice user",
    status,
    lastSeenAt: dto.lastSeenAt,
    lastActiveAt: dto.lastActiveAt,
    activeSessionCount: dto.activeSessionCount ?? 0,
  };
}

function mapCollaborator(dto: ResourceCollaboratorDto): ResourceCollaborator | undefined {
  if (!dto?.userKey) {
    return undefined;
  }

  return {
    userKey: dto.userKey,
    displayName: dto.displayName || "Backoffice user",
    status: dto.status || "Online",
    activity: normalizeActivity(dto.activity),
    hasUnsavedChanges: Boolean(dto.hasUnsavedChanges),
    sessionCount: dto.sessionCount ?? 0,
  };
}

function normalizeStatus(status: string): UserPresenceStatus {
  if (status === "Away" || status === "Offline" || status === "Online") {
    return status;
  }
  return "Online";
}

function normalizeActivity(activity: string): ResourceActivity {
  if (activity === "Editing" || activity === "UnsavedChanges" || activity === "Viewing") {
    return activity;
  }
  return "Viewing";
}

function formatLocation(label: string, activity: ResourceActivity): string {
  const activityLabel =
    activity === "UnsavedChanges"
      ? "Unsaved changes"
      : activity === "Editing"
        ? "Editing"
        : "Viewing";
  return `${label} · ${activityLabel}`;
}

function mapChangeNotification(
  dto: ChangeNotificationDto,
): CollaborationChangeNotification | undefined {
  if (!dto?.eventId || !dto.resource?.resourceKey) {
    return undefined;
  }

  const changeType =
    dto.changeType === "Published" ? "Published" : dto.changeType === "Saved" ? "Saved" : undefined;
  if (!changeType) {
    return undefined;
  }

  return {
    eventId: dto.eventId,
    resourceKey: dto.resource.resourceKey,
    resourceType: dto.resource.resourceType,
    resourceId: dto.resource.resourceId,
    displayName: dto.resource.displayName || dto.resource.resourceKey,
    changeType,
    actorKind: dto.actor?.kind === "User" ? "User" : "System",
    actorKey: dto.actor?.actorKey,
    actorDisplayName: dto.actor?.displayName || "System",
    occurredAt: dto.occurredAt,
    culture: dto.culture,
    revision: dto.revision,
  };
}

function mapConflictState(dto: ConflictStateDto): CollaborationConflictInfo | undefined {
  if (!dto) {
    return undefined;
  }

  const state =
    dto.state === "ConflictRisk"
      ? "ConflictRisk"
      : dto.state === "RemoteChangeAvailable"
        ? "RemoteChangeAvailable"
        : "None";

  return {
    state,
    detectionAvailable: Boolean(dto.detectionAvailable),
    resourceKey: dto.resource?.resourceKey,
    displayName: dto.resource?.displayName || dto.resource?.resourceKey,
    baselineRevision: dto.baselineRevision,
    latestRevision: dto.latestRevision,
    hasUnsavedChanges: Boolean(dto.hasUnsavedChanges),
    serverUtc: dto.serverUtc,
  };
}

export function formatChangeNotificationMessage(
  notification: CollaborationChangeNotification,
): string {
  const verb = notification.changeType === "Published" ? "published" : "saved";
  const name = notification.displayName || "This page";
  return `${notification.actorDisplayName} ${verb} “${name}”.`;
}

export function formatConflictMessage(
  conflict: CollaborationConflictInfo,
): string | undefined {
  if (!conflict.detectionAvailable) {
    return "Unable to verify the latest version of this page.";
  }

  if (conflict.state === "ConflictRisk") {
    return "This page changed while you were editing. Your unsaved changes are still here.";
  }

  if (conflict.state === "RemoteChangeAvailable") {
    return "A newer version of this page is available.";
  }

  return undefined;
}

/** Cross-tab dedupe so one user-facing toast is shown per event id. */
export function claimChangeNotificationPresentation(eventId: string): boolean {
  if (typeof localStorage === "undefined") {
    return true;
  }

  const key = `umbfy.collaboration.change.${eventId}`;
  try {
    if (localStorage.getItem(key)) {
      return false;
    }
    localStorage.setItem(key, String(Date.now()));
    return true;
  } catch {
    return true;
  }
}

export const collaborationRealtimeClient = new CollaborationRealtimeClient();

/**
 * Host controller that starts/stops the shared transport when backoffice auth changes.
 */
export class CollaborationRealtimeController extends UmbControllerBase {
  #retryTimer?: ReturnType<typeof setTimeout>;
  #retryAttempt = 0;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
      this.consumeContext(UMB_SERVER_CONTEXT, (server) => {
        if (!auth || !server) {
          return;
        }

        this.observe(auth.isAuthorized, (isAuthorized) => {
          void this.#onAuthorizedChanged(Boolean(isAuthorized), auth, server);
        });
      });
    });
  }

  hostDisconnected(): void {
    this.#clearRetry();
    void collaborationRealtimeClient.stop();
    super.hostDisconnected();
  }

  #clearRetry(): void {
    if (this.#retryTimer !== undefined) {
      clearTimeout(this.#retryTimer);
      this.#retryTimer = undefined;
    }
  }

  #scheduleRetry(
    auth: { getLatestToken: () => Promise<string> },
    server: { getServerUrl: () => string | undefined },
  ): void {
    this.#clearRetry();
    // Fast first retries for post-login token race (500ms, 1s, 2s, … cap 30s).
    const delayMs = Math.min(30_000, 500 * 2 ** this.#retryAttempt);
    this.#retryAttempt += 1;
    this.#retryTimer = setTimeout(() => {
      this.#retryTimer = undefined;
      void this.#onAuthorizedChanged(true, auth, server);
    }, delayMs);
  }

  async #onAuthorizedChanged(
    isAuthorized: boolean,
    auth: { getLatestToken: () => Promise<string> },
    server: { getServerUrl: () => string | undefined },
  ): Promise<void> {
    if (!isAuthorized) {
      this.#clearRetry();
      this.#retryAttempt = 0;
      await collaborationRealtimeClient.stop();
      return;
    }

    if (collaborationRealtimeClient.state === "Connected") {
      this.#clearRetry();
      this.#retryAttempt = 0;
      return;
    }

    // In-flight connect may be abandoned by a concurrent attempt or fail after
    // this caller returned. Keep a quiet retry armed so we never stay
    // Disconnected until a full page refresh.
    if (
      collaborationRealtimeClient.state === "Connecting" ||
      collaborationRealtimeClient.isStarting
    ) {
      this.#scheduleRetry(auth, server);
      return;
    }

    // Wait for a usable token before negotiating SignalR (avoids first-load 401).
    try {
      const token = await auth.getLatestToken();
      if (!token || !String(token).trim()) {
        this.#scheduleRetry(auth, server);
        return;
      }
    } catch {
      this.#scheduleRetry(auth, server);
      return;
    }

    // Re-check after the token await — another observer may have started us.
    // Cast: prior early-returns narrow the getter; state may have changed during await.
    const stateAfterToken =
      collaborationRealtimeClient.state as CollaborationTransportClientState;
    if (
      stateAfterToken === "Connected" ||
      stateAfterToken === "Connecting" ||
      collaborationRealtimeClient.isStarting
    ) {
      if (stateAfterToken !== "Connected") {
        this.#scheduleRetry(auth, server);
      } else {
        this.#clearRetry();
        this.#retryAttempt = 0;
      }
      return;
    }

    const serverUrl = server.getServerUrl() || window.location.origin;
    await collaborationRealtimeClient.start({
      serverUrl,
      accessTokenFactory: () => auth.getLatestToken(),
    });

    const stateAfterStart = collaborationRealtimeClient.state as CollaborationTransportClientState;
    if (stateAfterStart === "Connected") {
      this.#clearRetry();
      this.#retryAttempt = 0;
      return;
    }

    // Initial connect can fail (token race / transient network). Keep Umbraco usable and retry quietly.
    this.#scheduleRetry(auth, server);
  }
}
