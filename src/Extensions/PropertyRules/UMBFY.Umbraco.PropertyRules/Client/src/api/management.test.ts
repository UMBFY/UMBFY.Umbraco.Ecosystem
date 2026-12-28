/**
 * The request each endpoint actually makes.
 *
 * These exist because a wrong path type-checks perfectly and passes every other test: the
 * client once addressed the configuration endpoints without the controller's own `rules`
 * segment, and only a call against a running Umbraco revealed it as a 404. The URLs below
 * mirror the `[VersionedApiBackOfficeRoute]` and `[Http*]` attributes on
 * `PropertyRulesController` and `PropertyRulesRuntimeController`.
 */

import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import {
  createRule,
  deleteRule,
  duplicateRule,
  getContentTypeSchema,
  getDiagnostics,
  getRule,
  listRules,
  setRuleEnabled,
  updateRule,
  validateRule,
} from "./management.js";
import { getRulesForContentType, invalidateRuleCache } from "./rule-repository.js";
import type { UmbfyApiConfigurationProvider } from "./http.js";

const ROOT = "/umbraco/management/api/v1/umbfy/property-rules";
const ID = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa";
const CONTENT_TYPE = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";

const configuration: UmbfyApiConfigurationProvider = () => ({ base: "", token: () => "token" });

let calls: Array<{ url: string; method: string }>;

beforeEach(() => {
  calls = [];
  vi.stubGlobal("fetch", (url: string, init?: { method?: string }) => {
    calls.push({ url: String(url), method: init?.method ?? "GET" });
    return Promise.resolve({
      ok: true,
      status: 200,
      json: () => Promise.resolve({ items: [], total: 0 }),
    } as unknown as Response);
  });
});

afterEach(() => {
  vi.unstubAllGlobals();
  invalidateRuleCache();
});

describe("configuration endpoints", () => {
  it("address the rules controller", async () => {
    await listRules(configuration);
    await getRule(configuration, ID);
    await createRule(configuration, {});
    await updateRule(configuration, ID, {});
    await deleteRule(configuration, ID);
    await duplicateRule(configuration, ID);
    await setRuleEnabled(configuration, ID, true);
    await validateRule(configuration, {});
    await getDiagnostics(configuration);
    await getContentTypeSchema(configuration, CONTENT_TYPE);

    expect(calls).toEqual([
      { url: `${ROOT}/rules`, method: "GET" },
      { url: `${ROOT}/rules/${ID}`, method: "GET" },
      { url: `${ROOT}/rules`, method: "POST" },
      { url: `${ROOT}/rules/${ID}`, method: "PUT" },
      { url: `${ROOT}/rules/${ID}`, method: "DELETE" },
      { url: `${ROOT}/rules/${ID}/duplicate`, method: "POST" },
      { url: `${ROOT}/rules/${ID}/enabled`, method: "PUT" },
      { url: `${ROOT}/rules/validate`, method: "POST" },
      { url: `${ROOT}/rules/diagnostics`, method: "GET" },
      { url: `${ROOT}/rules/schema/${CONTENT_TYPE}`, method: "GET" },
    ]);
  });
});

describe("the runtime feed", () => {
  it("is a separate controller, addressed by content type", async () => {
    await getRulesForContentType(configuration, CONTENT_TYPE);

    expect(calls).toEqual([{ url: `${ROOT}/runtime/${CONTENT_TYPE}`, method: "GET" }]);
  });
});
