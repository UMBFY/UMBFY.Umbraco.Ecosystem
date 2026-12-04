import { describe, expect, it, vi } from "vitest";
import { pollGenerationJobUntilTerminal } from "./job-polling.js";

describe("job-polling", () => {
  it("polls until a terminal state without inventing percentages", async () => {
    const responses = [
      { state: "Queued" },
      { state: "Running" },
      { state: "Completed", proposalId: "11111111-1111-1111-1111-111111111111" },
    ];
    let call = 0;
    const updates: string[] = [];
    const fetchImpl = vi.fn(async () => {
      const state = responses[Math.min(call, responses.length - 1)]!;
      call += 1;
      return new Response(
        JSON.stringify({
          id: "job-1",
          state: state.state,
          revision: call,
          siteRootKey: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0001",
          contentKey: "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0001",
          culture: "en",
          scopeKind: "Improve",
          jobType: "generate-fields",
          requestedRoles: [],
          requestedByPrincipalKey: "cccccccc-cccc-cccc-cccc-cccccccc0001",
          providerConnectionId: "dddddddd-dddd-dddd-dddd-dddddddd0001",
          providerId: "fake",
          modelId: "demo",
          idempotencyKey: "k",
          attemptCount: 1,
          maxAttempts: 3,
          cancelRequested: false,
          estimatedUsage: 1,
          actualUsage: 1,
          usageEstimated: false,
          correlationId: "eeeeeeee-eeee-eeee-eeee-eeeeeeee0001",
          proposalId: state.proposalId ?? "00000000-0000-0000-0000-000000000000",
          createdUtc: "2026-12-04T00:00:00Z",
          expiresUtc: "2026-12-34T00:00:00Z",
        }),
        { status: 200 },
      );
    });

    const terminal = await pollGenerationJobUntilTerminal(
      async () => ({ token: async () => "t" }),
      "job-1",
      {
        initialDelayMs: 1,
        maxDelayMs: 2,
        maxAttempts: 10,
        onUpdate: (job) => updates.push(job.state),
      },
      fetchImpl as unknown as typeof fetch,
    );

    expect(terminal.state).toBe("Completed");
    expect(updates).toEqual(["Queued", "Running", "Completed"]);
    expect(JSON.stringify(terminal)).not.toMatch(/%|percent/i);
  });
});
