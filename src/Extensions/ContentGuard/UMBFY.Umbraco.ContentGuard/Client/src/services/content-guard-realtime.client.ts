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
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";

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
  | number;

export interface ContentGuardChangedEvent {
  eventId: string;
  kind: ContentGuardChangeKind;
  sourceKey?: string | null;
  targetKey?: string | null;
  resourceKind?: string | null;
  culture?: string | null;
  timestamp: string;
}

export type ContentGuardInvalidationListener = (
  event: ContentGuardChangedEvent,
) => void;

type TransportState = "Disconnected" | "Connecting" | "Connected" | "Reconnecting";

/**
 * Lightweight Content Guard invalidation client.
 * SignalR payloads are hints only — views must re-query Management APIs.
 */
export class ContentGuardRealtimeClient {
  #connection?: HubConnection;
  #state: TransportState = "Disconnected";
  #startPromise?: Promise<void>;
  #disposed = false;
  #listeners = new Set<ContentGuardInvalidationListener>();
  #debounceTimers = new Map<ContentGuardInvalidationListener, ReturnType<typeof setTimeout>>();
  #notificationContext?: {
    peek?: (data: { type: string; data: { message: string } }) => void;
  };

  get state(): TransportState {
    return this.#state;
  }

  setNotificationContext(ctx: {
    peek?: (data: { type: string; data: { message: string } }) => void;
  } | undefined): void {
    this.#notificationContext = ctx;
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
    this.#notificationContext = undefined;
    this.#setState("Disconnected");
  }

  /** Test helper: deliver an invalidation as if received from the hub. */
  emitForTests(event: ContentGuardChangedEvent): void {
    this.#dispatch(event);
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

    connection.on(CONTENT_GUARD_CHANGED_METHOD, (payload: ContentGuardChangedEvent) => {
      this.#dispatch(normalizeEvent(payload));
    });

    connection.onreconnecting(() => this.#setState("Reconnecting"));
    connection.onreconnected(() => {
      this.#setState("Connected");
      // Reconnect: one synthetic refresh so views catch up after downtime.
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

  #dispatch(event: ContentGuardChangedEvent): void {
    this.#maybeNotify(event);
    for (const listener of this.#listeners) {
      try {
        listener(event);
      } catch {
        // never break other listeners
      }
    }
  }

  #maybeNotify(event: ContentGuardChangedEvent): void {
    const kind = normalizeKind(event.kind);
    const peek = this.#notificationContext?.peek;
    if (!peek) {
      return;
    }
    if (kind === "IndexReady") {
      peek({
        type: "positive",
        data: { message: "Content Guard index rebuild completed." },
      });
      return;
    }
    if (kind === "IndexFailed") {
      peek({
        type: "danger",
        data: {
          message:
            "Content Guard index rebuild failed. Use diagnostics/rebuild to recover.",
        },
      });
    }
  }

  #setState(state: TransportState): void {
    this.#state = state;
  }
}

function normalizeKind(kind: ContentGuardChangeKind): string {
  if (typeof kind === "number") {
    const names = [
      "DependencyChanged",
      "ContentStateChanged",
      "MediaStateChanged",
      "IndexInitializing",
      "IndexRebuilding",
      "IndexReady",
      "IndexFailed",
      "HealthInvalidated",
    ];
    return names[kind] ?? String(kind);
  }
  return kind;
}

function normalizeEvent(payload: ContentGuardChangedEvent): ContentGuardChangedEvent {
  return {
    ...payload,
    kind: normalizeKind(payload.kind) as ContentGuardChangeKind,
    eventId: payload.eventId ?? crypto.randomUUID(),
    timestamp: payload.timestamp ?? new Date().toISOString(),
  };
}

export const contentGuardRealtimeClient = new ContentGuardRealtimeClient();

export class ContentGuardRealtimeController extends UmbControllerBase {
  #retryTimer?: ReturnType<typeof setTimeout>;

  constructor(host: UmbControllerHost) {
    super(host);

    this.consumeContext(UMB_NOTIFICATION_CONTEXT, (notifications) => {
      contentGuardRealtimeClient.setNotificationContext(notifications as never);
    });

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
