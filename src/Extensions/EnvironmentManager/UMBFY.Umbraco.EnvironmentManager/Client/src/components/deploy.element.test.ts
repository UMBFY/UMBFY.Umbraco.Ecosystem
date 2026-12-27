import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const confirmModal = vi.fn();
vi.mock("@umbraco-cms/backoffice/modal", async (original) => ({
  ...(await original<object>()),
  umbConfirmModal: (...args: unknown[]) => confirmModal(...args),
}));

const { UmbfyEnvironmentManagerDeployElement } = await import("./deploy.element.js");

const environments = [
  { id: "local", name: "This site", type: "Local", isEnabled: true },
  { id: "live", name: "Live", type: "Production", isEnabled: true },
];

const difference = (name: string, state: string, kind = "DocumentType") => ({
  kind,
  state,
  name,
  stableKey: name,
  matchConfidence: "Key",
  fieldDifferences: [],
});

/** Answers by path; a list is answered one item per call. */
let answers: Record<string, unknown>;
let calls: Array<{ path: string; body?: Record<string, unknown> }>;

async function mount(): Promise<HTMLElement & { updateComplete: Promise<unknown> }> {
  const element = new UmbfyEnvironmentManagerDeployElement();
  Object.assign(element, {
    getContext: async () => ({ getOpenApiConfiguration: () => ({ token: async () => "token" }) }),
  });
  document.body.append(element);
  await settle(element);
  return element;
}

async function settle(element: HTMLElement & { updateComplete: Promise<unknown> }): Promise<void> {
  for (let i = 0; i < 10; i++) {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await element.updateComplete;
  }
}

const find = <T extends Element>(element: HTMLElement, selector: string) => element.shadowRoot!.querySelector<T>(selector);
const button = (element: HTMLElement) => find<HTMLElement & { disabled: boolean }>(element, "[data-testid=em-deploy-button]");

beforeEach(() => {
  calls = [];
  answers = {
    environments: { items: environments, total: 2 },
    "deploy/pending": [],
    "deploy/preview": {
      comparisonId: "comparison",
      rule: "Confirm",
      unchangedCount: 3,
      differences: [difference("News", "Added"), difference("Old", "Removed"), difference("Twin", "Conflict")],
    },
  };
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      const path = url.split("/environment-manager/")[1].split("?")[0];
      calls.push({ path, body: init?.body ? JSON.parse(init.body as string) : undefined });
      const answer = answers[path];
      return new Response(JSON.stringify(path === "deploy" ? (answer as unknown[]).shift() : answer), { status: 200 });
    }),
  );
});

afterEach(() => {
  document.body.replaceChildren();
  vi.unstubAllGlobals();
  confirmModal.mockReset();
});

describe("deploy screen", () => {
  it("compares by itself when there is only one place to deploy to", async () => {
    const element = await mount();

    expect(calls.find((c) => c.path === "deploy/preview")?.body).toEqual({
      sourceEnvironmentId: "local",
      targetEnvironmentId: "live",
    });
    expect(button(element)?.disabled).toBe(false);
  });

  it("registers this site first when nobody opened the overview yet", async () => {
    let registered = false;
    Object.defineProperty(answers, "environments", {
      get: () => ({ items: registered ? environments : environments.slice(1), total: 1 }),
    });
    Object.defineProperty(answers, "environments/ensure-local", {
      get: () => {
        registered = true;
        return environments[0];
      },
    });
    const element = await mount();

    expect(registered).toBe(true);
    expect(button(element)).not.toBeNull();
  });

  it("asks what the server wants confirmed, then deploys the same selection without the delete", async () => {
    answers.deploy = [
      { status: "ConfirmationRequired", message: "Check", reasons: ["Changes 1 item(s) on the target."] },
      { status: "Deployed", message: "Deployed, and checked on the target.", reasons: [], verification: { status: "Verified" } },
    ];
    confirmModal.mockResolvedValue(undefined);
    const element = await mount();

    button(element)!.click();
    await settle(element);

    expect(confirmModal).toHaveBeenCalledOnce();
    expect(calls.filter((c) => c.path === "deploy").map((c) => c.body)).toEqual([
      { comparisonId: "comparison", differenceKeys: ["News"], confirmed: false },
      { comparisonId: "comparison", differenceKeys: ["News"], confirmed: true },
    ]);
    expect(find(element, "[data-testid=em-deploy-outcome]")?.textContent).toContain("Deployed, and checked");
  });

  it("deploys nothing when the person says no", async () => {
    answers.deploy = [{ status: "ConfirmationRequired", message: "Check", reasons: [] }];
    confirmModal.mockRejectedValue(undefined);
    const element = await mount();

    button(element)!.click();
    await settle(element);

    expect(calls.filter((c) => c.path === "deploy")).toHaveLength(1);
    expect(button(element)?.disabled).toBe(false);
  });

  it("still shows the differences, but no way to deploy, when the target refuses deployments", async () => {
    (answers["deploy/preview"] as Record<string, unknown>).refusalReason = "Live only lets this site compare.";
    const element = await mount();

    expect(element.shadowRoot!.textContent).toContain("Live only lets this site compare.");
    expect(element.shadowRoot!.textContent).toContain("News");
    expect(button(element)?.disabled).toBe(true);
  });

  it("offers to approve what waits and to deploy what is approved", async () => {
    const pending = {
      approvalRequestId: "waiting",
      status: "Pending",
      sourceEnvironmentId: "local",
      targetEnvironmentId: "live",
      requestedBy: "editor",
      requestedUtc: "2026-12-27T10:00:00Z",
      minimumApprovals: 1,
      receivedApprovals: 0,
      destructiveAcknowledgementRequired: true,
      criticalAcknowledgementRequired: false,
      changes: ["Create News"],
    };
    answers["deploy/pending"] = [pending, { ...pending, approvalRequestId: "approved", status: "Approved" }];
    answers["approval-requests/waiting/approve"] = {};
    confirmModal.mockResolvedValue(undefined);
    const element = await mount();

    const buttons = [...element.shadowRoot!.querySelectorAll<HTMLElement>("[data-testid=em-deploy-pending] uui-button")];
    expect(buttons).toHaveLength(3);
    buttons[0].click();
    await settle(element);

    expect(calls.find((c) => c.path === "approval-requests/waiting/approve")?.body).toEqual({
      destructiveAcknowledged: true,
      criticalRiskAcknowledged: false,
    });
  });
});
