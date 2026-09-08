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

export const CONTENT_GUARD_HUB_PATH = "/umbraco/contentGuardHub";
export const CONTENT_GUARD_CHANGED_METHOD = "ContentGuardChanged";
export const CONTENT_GUARD_INVALIDATION_DEBOUNCE_MS = 250;

export type ContentGuardChangeKind =
  | "DependencyChanged"
  | "ContentStateChanged"
  | "MediaStateChanged"
  | "IndexInitializing"
  | "IndexRebuilding"
  | "IndexReady"
  | "IndexFailed"
  | "HealthInvalidated"
  | "IndexProgress"
  | number
  | string;

/** Optional index progress hint (invalidation only — API remains authoritative). */
export interface ContentGuardIndexProgressHint {
  state?: string;
  processedSources?: number;
  totalSources?: number | null;
  relationships?: number;
}

/**
 * Wire contract for ContentGuardChanged hub payloads.
 * Accepts camelCase (System.Text.Json) and PascalCase for resilience.
 */
export interface ContentGuardChangedEvent {
  eventId: string;
  kind: ContentGuardChangeKind;
  sourceKey?: string | null;
  targetKey?: string | null;
  resourceKind?: string | null;
  culture?: string | null;
  timestamp: string;
  index?: ContentGuardIndexProgressHint | null;
}

export type ContentGuardInvalidationListener = (
  event: ContentGuardChangedEvent,
) => void;

type TransportState = "Disconnected" | "Connecting" | "Connected" | "Reconnecting";

const KIND_BY_ORDINAL = [
  "DependencyChanged",
  "ContentStateChanged",
  "MediaStateChanged",
  "IndexInitializing",
  "IndexRebuilding",
  "IndexReady",
  "IndexFailed",
  "HealthInvalidated",
  "IndexProgress",
] as const;

/**
 * Lightweight Content Guard invalidation client.
 * SignalR payloads are hints only — views must re-query Management APIs.
 * Lifecycle toasts are owned by views after authoritative API refresh (not here).
 */
export class ContentGuardRealtimeClient {
  #connection?: HubConnection;
  #state: TransportState = "Disconnected";
  #startPromise?: Promise<void>;
  #disposed = false;
  #listeners = new Set<ContentGuardInvalidationListener>();
  #debounceTimers = new Map<ContentGuardInvalidationListener, ReturnType<typeof setTimeout>>();

  get state(): TransportState {
    return this.#state;
  }

  onInvalidation(listener: ContentGuardInvalidationListener): () => void {
    this.#listeners.add(listener);
    return () => {
      this.#listeners.delete(listener);
      const timer = this.#debounceTimers.get(listener);
      if (timer) {
        clearTimeout(timer);
        this.#debounceTimers.delete(listener);
      }
    };
  }

  /** Debounced subscription — latest-wins within the debounce window. */
  onInvalidationDebounced(
    listener: ContentGuardInvalidationListener,
    debounceMs = CONTENT_GUARD_INVALIDATION_DEBOUNCE_MS,
  ): () => void {
    let latest: ContentGuardChangedEvent | undefined;
    return this.onInvalidation((event) => {
      latest = event;
      const existing = this.#debounceTimers.get(listener);
      if (existing) {
        clearTimeout(existing);
      }
      this.#debounceTimers.set(
        listener,
        setTimeout(() => {
          this.#debounceTimers.delete(listener);
          if (latest) {
            listener(latest);
          }
        }, debounceMs),
      );
    });
  }

  start(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    if (this.#disposed) {
      return Promise.reject(new Error("Content Guard realtime client disposed."));
    }
    if (this.#connection?.state === HubConnectionState.Connected) {
      return Promise.resolve();
    }
    if (this.#startPromise) {
      return this.#startPromise;
    }

    this.#startPromise = this.#connect(options).finally(() => {
      this.#startPromise = undefined;
    });
    return this.#startPromise;
  }

  async stop(): Promise<void> {
    const connection = this.#connection;
    this.#connection = undefined;
    this.#setState("Disconnected");
    if (!connection) {
      return;
    }
    try {
      await connection.stop();
    } catch {
      // ignore
    }
  }

  resetForTests(): void {
    for (const timer of this.#debounceTimers.values()) {
      clearTimeout(timer);
    }
    this.#debounceTimers.clear();
    this.#listeners.clear();
    this.#connection = undefined;
    this.#startPromise = undefined;
    this.#disposed = false;
    this.#setState("Disconnected");
  }

  /** Test helper: deliver an invalidation as if received from the hub. */
  emitForTests(payload: unknown): void {
    this.#onHubPayload(payload);
  }

  attachConnectionForTests(connection: {
    state: HubConnectionState;
    on?: HubConnection["on"];
  }): void {
    this.#connection = connection as HubConnection;
    this.#setState(
      connection.state === HubConnectionState.Connected ? "Connected" : "Disconnected",
    );
  }

  async #connect(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    this.#setState("Connecting");
    const hubUrl = `${options.serverUrl.replace(/\/$/, "")}${CONTENT_GUARD_HUB_PATH}`;
    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl, { accessTokenFactory: options.accessTokenFactory })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on(CONTENT_GUARD_CHANGED_METHOD, (...args: unknown[]) => {
      try {
        this.#onHubPayload(args.length <= 1 ? args[0] : args[0]);
      } catch {
        // Never let SignalR tear down the subscription on a bad payload.
      }
    });

    connection.onreconnecting(() => this.#setState("Reconnecting"));
    connection.onreconnected(() => {
      this.#setState("Connected");
      this.#dispatch({
        eventId: `reconnect-${Date.now()}`,
        kind: "HealthInvalidated",
        timestamp: new Date().toISOString(),
      });
    });
    connection.onclose(() => this.#setState("Disconnected"));

    this.#connection = connection;
    try {
      await connection.start();
      this.#setState("Connected");
    } catch {
      this.#connection = undefined;
      this.#setState("Disconnected");
    }
  }

  #onHubPayload(payload: unknown): void {
    const event = parseContentGuardChangedEvent(payload);
    if (!event) {
      return;
    }
    this.#dispatch(event);
  }

  #dispatch(event: ContentGuardChangedEvent): void {
    for (const listener of this.#listeners) {
      try {
        listener(event);
      } catch {
        // never break other listeners
      }
    }
  }

  #setState(state: TransportState): void {
    this.#state = state;
  }
}

export function normalizeKind(kind: ContentGuardChangeKind | undefined | null): string {
  if (kind == null) {
    return "HealthInvalidated";
  }
  if (typeof kind === "number" && Number.isFinite(kind)) {
    return KIND_BY_ORDINAL[kind] ?? "HealthInvalidated";
  }
  const asString = String(kind);
  if ((KIND_BY_ORDINAL as readonly string[]).includes(asString)) {
    return asString;
  }
  return "HealthInvalidated";
}

/**
 * Validates/normalizes hub payloads. Returns null for malformed input (never throws).
 */
export function parseContentGuardChangedEvent(
  payload: unknown,
): ContentGuardChangedEvent | null {
  if (payload == null || typeof payload !== "object") {
    return null;
  }

  const raw = payload as Record<string, unknown>;
  const kindRaw = raw.kind ?? raw.Kind;
  const eventIdRaw = raw.eventId ?? raw.EventId;
  const timestampRaw = raw.timestamp ?? raw.Timestamp;
  const sourceKey = (raw.sourceKey ?? raw.SourceKey) as string | null | undefined;
  const targetKey = (raw.targetKey ?? raw.TargetKey) as string | null | undefined;
  const resourceKind = (raw.resourceKind ?? raw.ResourceKind) as string | null | undefined;
  const culture = (raw.culture ?? raw.Culture) as string | null | undefined;
  const indexRaw = (raw.index ?? raw.Index) as Record<string, unknown> | null | undefined;

  let index: ContentGuardIndexProgressHint | null | undefined;
  if (indexRaw && typeof indexRaw === "object") {
    index = {
      state: optionalString(indexRaw.state ?? indexRaw.State),
      processedSources: optionalNumber(indexRaw.processedSources ?? indexRaw.ProcessedSources),
      totalSources: optionalNumberOrNull(indexRaw.totalSources ?? indexRaw.TotalSources),
      relationships: optionalNumber(indexRaw.relationships ?? indexRaw.Relationships),
    };
  }

  return {
    eventId:
      typeof eventIdRaw === "string" && eventIdRaw.length > 0
        ? eventIdRaw
        : `cg-${Date.now()}`,
    kind: normalizeKind(kindRaw as ContentGuardChangeKind),
    sourceKey: typeof sourceKey === "string" ? sourceKey : sourceKey ?? null,
    targetKey: typeof targetKey === "string" ? targetKey : targetKey ?? null,
    resourceKind: typeof resourceKind === "string" ? resourceKind : resourceKind ?? null,
    culture: typeof culture === "string" ? culture : culture ?? null,
    timestamp:
      typeof timestampRaw === "string" && timestampRaw.length > 0
        ? timestampRaw
        : new Date().toISOString(),
    index,
  };
}

function optionalString(value: unknown): string | undefined {
  return typeof value === "string" ? value : undefined;
}

function optionalNumber(value: unknown): number | undefined {
  if (typeof value === "number" && Number.isFinite(value)) {
    return value;
  }
  if (typeof value === "string" && value.trim() !== "" && Number.isFinite(Number(value))) {
    return Number(value);
  }
  return undefined;
}

function optionalNumberOrNull(value: unknown): number | null | undefined {
  if (value === null) {
    return null;
  }
  return optionalNumber(value);
}

export const contentGuardRealtimeClient = new ContentGuardRealtimeClient();

export class ContentGuardRealtimeController extends UmbControllerBase {
  #retryTimer?: ReturnType<typeof setTimeout>;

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

  override hostDisconnected(): void {
    if (this.#retryTimer) {
      clearTimeout(this.#retryTimer);
      this.#retryTimer = undefined;
    }
    void contentGuardRealtimeClient.stop();
    super.hostDisconnected();
  }

  async #onAuthorizedChanged(
    isAuthorized: boolean,
    auth: { getLatestToken: () => Promise<string> },
    server: { getServerUrl: () => string | undefined },
  ): Promise<void> {
    if (!isAuthorized) {
      await contentGuardRealtimeClient.stop();
      return;
    }

    const serverUrl = server.getServerUrl()?.replace(/\/$/, "") ?? "";
    if (!serverUrl) {
      return;
    }

    try {
      await contentGuardRealtimeClient.start({
        serverUrl,
        accessTokenFactory: () => auth.getLatestToken(),
      });
    } catch {
      this.#retryTimer = setTimeout(() => {
        void this.#onAuthorizedChanged(true, auth, server);
      }, 5000);
    }
  }
}
