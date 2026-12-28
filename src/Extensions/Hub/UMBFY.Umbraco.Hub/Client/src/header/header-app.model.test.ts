import { describe, expect, it } from "vitest";
import type { HubAttentionItem } from "../api/dashboard.js";
import {
  HEADER_SEEN_STORAGE_KEY,
  badgeLabel,
  headerAppLabel,
  headerAppState,
  localSeenStore,
  notificationKey,
  notificationPath,
} from "./header-app.model.js";

const item = (over: Partial<HubAttentionItem> = {}): HubAttentionItem => ({
  id: "UMBFY.Umbraco.StarterKit:manual",
  tone: "warning",
  title: "UMBFY Starter Kit 2.0.0: manual changes required",
  detail: "1.4.0 → 2.0.0 has breaking changes.",
  packageId: "UMBFY.Umbraco.StarterKit",
  action: "details",
  ...over,
});

describe("headerAppState", () => {
  it("counts what needs a person and has not been seen", () => {
    const danger = item({ id: "a:security", tone: "danger", title: "Security update for A" });
    const warning = item();
    const connect = item({ id: "account", tone: "default", packageId: undefined, action: "connect" });

    const state = headerAppState([danger, warning, connect], new Set([notificationKey(warning)]));

    expect(state).toEqual({ unseen: 1, hasDanger: true, attention: 2 });
  });

  it("counts an item again when a newer version changes what it says", () => {
    const seen = new Set([notificationKey(item())]);
    const newer = item({ title: "UMBFY Starter Kit 2.1.0: manual changes required" });

    expect(headerAppState([newer], seen).unseen).toBe(1);
  });

  it("never counts the invitation to connect", () => {
    expect(headerAppState([item({ id: "account", tone: "default" })], new Set()).attention).toBe(0);
  });
});

describe("badgeLabel", () => {
  it("is empty at zero and caps at 9+", () => {
    expect(badgeLabel(0)).toBeUndefined();
    expect(badgeLabel(3)).toBe("3");
    expect(badgeLabel(12)).toBe("9+");
  });
});

describe("notificationPath", () => {
  it("opens the package on the dashboard, licences on the Licences page, and the dashboard otherwise", () => {
    expect(notificationPath(item())).toBe("section/umbfy/view/overview?package=UMBFY.Umbraco.StarterKit");
    expect(notificationPath(item({ id: "UMBFY.Umbraco.StarterKit:licence" }))).toBe("section/umbfy/view/licences");
    expect(notificationPath(item({ id: "account", packageId: undefined }))).toBe("section/umbfy/view/overview");
  });
});

describe("headerAppLabel", () => {
  it("says in words what the badge shows", () => {
    expect(headerAppLabel({ unseen: 0, hasDanger: false, attention: 0 })).toBe("UMBFY: nothing needs your attention");
    expect(headerAppLabel({ unseen: 1, hasDanger: false, attention: 2 })).toBe("UMBFY: 2 things need your attention, 1 new");
    expect(headerAppLabel({ unseen: 0, hasDanger: false, attention: 1 })).toBe("UMBFY: 1 thing needs your attention");
  });
});

describe("localSeenStore", () => {
  const memory = () => {
    const data = new Map<string, string>();
    return { getItem: (k: string) => data.get(k) ?? null, setItem: (k: string, v: string) => void data.set(k, v), data };
  };

  it("round-trips the seen keys", () => {
    const storage = memory();
    const store = localSeenStore(storage);
    store.write(["a", "b"]);
    expect([...store.read()]).toEqual(["a", "b"]);
    expect(storage.data.has(HEADER_SEEN_STORAGE_KEY)).toBe(true);
  });

  it("survives damaged storage", () => {
    const storage = memory();
    storage.setItem(HEADER_SEEN_STORAGE_KEY, "{not json");
    expect(localSeenStore(storage).read().size).toBe(0);
    expect(localSeenStore(undefined).read().size).toBe(0);
  });
});
