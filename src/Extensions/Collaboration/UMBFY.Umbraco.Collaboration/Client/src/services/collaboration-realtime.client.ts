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

export type CollaborationTransportClientState =
  | "Disconnected"
  | "Connecting"
  | "Connected"
  | "Reconnecting";

export type CollaborationTransportStateListener = (
  state: CollaborationTransportClientState,
) => void;

export const COLLABORATION_HUB_PATH = "/umbraco/collaborationHub";

/**
 * Shared transport client. Prevents duplicate connections from repeated
 * initialization while allowing explicit start/stop and disposal.
 */
export class CollaborationRealtimeClient {
  #connection?: HubConnection;
  #startPromise?: Promise<void>;
  #state: CollaborationTransportClientState = "Disconnected";
  #listeners = new Set<CollaborationTransportStateListener>();
  #disposed = false;

  get state(): CollaborationTransportClientState {
    return this.#state;
  }

  onStateChange(listener: CollaborationTransportStateListener): () => void {
    this.#listeners.add(listener);
    listener(this.#state);
    return () => this.#listeners.delete(listener);
  }

  async start(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    if (this.#disposed) {
      throw new Error("Collaboration realtime client has been disposed.");
    }

    if (this.#connection?.state === HubConnectionState.Connected) {
      return;
    }

    if (this.#startPromise) {
      return this.#startPromise;
    }

    this.#startPromise = this.#connect(options);
    try {
      await this.#startPromise;
    } finally {
      this.#startPromise = undefined;
    }
  }

  async stop(): Promise<void> {
    this.#startPromise = undefined;
    const connection = this.#connection;
    this.#connection = undefined;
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
    await this.stop();
  }

  /** Test helper to restore a fresh client instance state. */
  resetForTests(): void {
    this.#disposed = false;
    this.#connection = undefined;
    this.#startPromise = undefined;
    this.#listeners.clear();
    this.#setState("Disconnected");
  }

  /** Exposes in-flight start promise for duplicate-init tests. */
  get isStarting(): boolean {
    return this.#startPromise !== undefined;
  }

  async #connect(options: {
    serverUrl: string;
    accessTokenFactory: () => string | Promise<string>;
  }): Promise<void> {
    await this.stop();
    this.#setState("Connecting");

    const hubUrl = `${options.serverUrl.replace(/\/$/, "")}${COLLABORATION_HUB_PATH}`;
    const connection = new HubConnectionBuilder()
      .withUrl(hubUrl, {
        accessTokenFactory: options.accessTokenFactory,
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.onreconnecting(() => this.#setState("Reconnecting"));
    connection.onreconnected(() => this.#setState("Connected"));
    connection.onclose(() => {
      if (this.#connection === connection) {
        this.#connection = undefined;
        this.#setState("Disconnected");
      }
    });

    this.#connection = connection;

    try {
      await connection.start();
      if (this.#connection !== connection) {
        await connection.stop();
        return;
      }
      this.#setState("Connected");
    } catch {
      if (this.#connection === connection) {
        this.#connection = undefined;
      }
      this.#setState("Disconnected");
    }
  }

  #setState(state: CollaborationTransportClientState): void {
    this.#state = state;
    for (const listener of this.#listeners) {
      listener(state);
    }
  }
}

export const collaborationRealtimeClient = new CollaborationRealtimeClient();

/**
 * Host controller that starts/stops the shared transport when backoffice auth changes.
 */
export class CollaborationRealtimeController extends UmbControllerBase {
  #started = false;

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
    void collaborationRealtimeClient.stop();
    this.#started = false;
    super.hostDisconnected();
  }

  async #onAuthorizedChanged(
    isAuthorized: boolean,
    auth: { getLatestToken: () => Promise<string> },
    server: { getServerUrl: () => string | undefined },
  ): Promise<void> {
    if (!isAuthorized) {
      await collaborationRealtimeClient.stop();
      return;
    }

    if (this.#started && collaborationRealtimeClient.state === "Connected") {
      return;
    }

    this.#started = true;
    const serverUrl = server.getServerUrl() || window.location.origin;
    await collaborationRealtimeClient.start({
      serverUrl,
      accessTokenFactory: () => auth.getLatestToken(),
    });
  }
}
