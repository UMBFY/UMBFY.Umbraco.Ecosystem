import { describe, expect, it, vi } from "vitest";
import type { ContentRequestState, ContentRequestView } from "../../api/content-studio-requests.api.js";

vi.mock("@umbraco-cms/backoffice/auth", () => ({ UMB_AUTH_CONTEXT: "auth" }));

const { announceRequestChange, documentTabFromHash, endedSince, languageName, onRequestChange, openCulture, summarize } = await import(
  "./content-requests.shared.js"
);

const request = (jobId: string, state: ContentRequestState): ContentRequestView => ({
  jobId,
  state,
  kind: "improve",
  contentKey: "page",
  pageName: "Page",
  culture: "",
  highPriority: false,
  background: true,
  stopping: false,
  mine: true,
  proposalId: "p",
  createdUtc: "2026-01-01T00:00:00Z",
});

describe("content requests", () => {
  it("reports only work that was seen open and then ended", () => {
    const before = [request("a", "waiting"), request("b", "working"), request("c", "ready"), request("d", "waiting"), request("e", "working")];
    const now = [request("a", "ready"), request("b", "failed"), request("c", "ready"), request("d", "working"), request("e", "cancelled"), request("new", "ready")];
    expect(endedSince(before, now).map((r) => r.jobId)).toEqual(["a", "b"]);
    expect(endedSince([], now)).toEqual([]);
  });

  it("opens the tab that a link asks for", () => {
    expect(documentTabFromHash("#check")).toBe("check");
    expect(documentTabFromHash("#write")).toBe("write");
    expect(documentTabFromHash("")).toBe("requests");
    expect(documentTabFromHash("#other")).toBe("requests");
  });

  it("finds the language that is open in the editor", () => {
    const base = "/umbraco/section/content/workspace/document/edit/key";
    expect(openCulture(`${base}/da-DK/view/content-studio`)).toBe("da-DK");
    expect(openCulture(`${base}/en-US_&_da-DK/view/content-studio`)).toBe("en-US");
    expect(openCulture(`${base}/invariant/view/content-studio`)).toBe("");
    expect(openCulture("/umbraco/section/content")).toBe("");
  });

  it("lists a page once with its languages, and a reason once with its pages", () => {
    const item = (pageName: string, culture: string, skippedReason?: string) => ({ contentKey: pageName, pageName, culture, estimatedUsage: 1, skippedReason });
    const { included, skipped } = summarize(
      [item("A", "Danish"), item("A", "German"), item("B", "", "no"), item("C", "Danish", "no"), item("C", "German", "no"), item("D", "Danish", "why")],
      (culture) => culture,
    );
    expect(included).toEqual([{ name: "A", languages: "Danish, German" }]);
    expect(skipped).toEqual([
      { reason: "no", pages: "B, C (Danish, German)" },
      { reason: "why", pages: "D (Danish)" },
    ]);
  });

  it("names a language, and keeps a code it does not know", () => {
    expect(languageName("da-DK", "en")).toBe("Danish (Denmark)");
    expect(languageName("", "en")).toBe("");
    expect(languageName("not a language", "en")).toBe("not a language");
  });

  it("stops telling a list that has gone", () => {
    const listener = vi.fn();
    const stop = onRequestChange(listener);
    announceRequestChange();
    stop();
    announceRequestChange();
    expect(listener).toHaveBeenCalledTimes(1);
  });
});
