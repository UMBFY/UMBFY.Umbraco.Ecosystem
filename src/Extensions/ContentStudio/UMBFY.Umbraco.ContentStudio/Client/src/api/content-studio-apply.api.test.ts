import { describe, expect, it, vi } from "vitest";
import {
  applyProposal,
  createApplyIdempotencyKey,
  fetchApplyPreflight,
  fetchRevertAvailability,
  reconcileApplyBookkeeping,
  revertApply,
} from "./content-studio-apply.api.js";

const auth = async () => ({
  base: "https://example.test",
  token: async () => "token",
  credentials: "include" as const,
});

describe("content-studio-apply.api", () => {
  it("posts apply preflight and apply with expected revision", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            proposalId: "p1",
            proposalRevision: 2,
            contentKey: "c1",
            culture: "en",
            acceptedCount: 1,
            canApply: true,
            draftOnly: true,
            conflicts: [],
          }),
          { status: 200 },
        ),
      )
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            applyId: "a1",
            kind: "Apply",
            outcome: "Successful",
            proposalId: "p1",
            proposalRevision: 2,
            contentKey: "c1",
            culture: "en",
            beforeContentVersionId: "v1",
            afterContentVersionId: "v2",
            bookkeepingIncomplete: false,
            valuesRetained: true,
            revertAvailable: true,
            createdUtc: "2026-01-01T00:00:00Z",
            items: [],
            idempotentReplay: false,
          }),
          { status: 200 },
        ),
      );

    const preflight = await fetchApplyPreflight(auth, "p1", 2, undefined, fetchImpl);
    expect(preflight.canApply).toBe(true);
    expect(String(fetchImpl.mock.calls[0][0])).toContain("/ai/apply/proposals/p1/preflight");

    const outcome = await applyProposal(auth, "p1", 2, "idem-1", undefined, fetchImpl);
    expect(outcome.outcome).toBe("Successful");
    expect(fetchImpl.mock.calls[1][1]).toMatchObject({ method: "POST" });
    expect(JSON.parse(fetchImpl.mock.calls[1][1].body as string)).toEqual({
      expectedRevision: 2,
      idempotencyKey: "idem-1",
    });
  });

  it("posts reconcile-bookkeeping without a content payload", async () => {
    const fetchImpl = vi.fn().mockResolvedValueOnce(
      new Response(
        JSON.stringify({
          applyId: "a1",
          kind: "Apply",
          outcome: "Successful",
          proposalId: "p1",
          proposalRevision: 2,
          contentKey: "c1",
          culture: "en",
          beforeContentVersionId: "v1",
          afterContentVersionId: "v2",
          bookkeepingIncomplete: false,
          valuesRetained: true,
          revertAvailable: true,
          createdUtc: "2026-01-01T00:00:00Z",
          items: [],
          idempotentReplay: false,
        }),
        { status: 200 },
      ),
    );

    const outcome = await reconcileApplyBookkeeping(auth, "a1", undefined, fetchImpl);
    expect(outcome.outcome).toBe("Successful");
    expect(String(fetchImpl.mock.calls[0][0])).toContain("/ai/apply/a1/reconcile-bookkeeping");
    expect(fetchImpl.mock.calls[0][1]).toMatchObject({ method: "POST" });
  });

  it("loads revert availability and posts revert", async () => {
    const fetchImpl = vi
      .fn()
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            applyId: "a1",
            available: true,
            valuesRetained: true,
            eligibleCount: 1,
            conflictCount: 0,
            fields: [],
          }),
          { status: 200 },
        ),
      )
      .mockResolvedValueOnce(
        new Response(
          JSON.stringify({
            applyId: "r1",
            kind: "Revert",
            outcome: "Successful",
            proposalId: "p1",
            proposalRevision: 2,
            contentKey: "c1",
            culture: "en",
            beforeContentVersionId: "v2",
            afterContentVersionId: "v3",
            bookkeepingIncomplete: false,
            valuesRetained: true,
            revertAvailable: false,
            createdUtc: "2026-01-01T00:00:00Z",
            items: [],
            idempotentReplay: false,
          }),
          { status: 200 },
        ),
      );

    const availability = await fetchRevertAvailability(auth, "a1", undefined, fetchImpl);
    expect(availability.available).toBe(true);

    const reverted = await revertApply(auth, "a1", "rev-1", undefined, fetchImpl);
    expect(reverted.kind).toBe("Revert");
    expect(String(fetchImpl.mock.calls[1][0])).toContain("/ai/apply/a1/revert");
  });

  it("builds apply idempotency keys", () => {
    const key = createApplyIdempotencyKey("11111111-1111-1111-1111-111111111111", 3);
    expect(key).toMatch(/^apply:11111111111111111111111111111111:3:/);
  });
});
