/**
 * Runtime behaviour that the shared fixtures cannot cover: how resolved state becomes
 * guard rules and validation messages, and that nothing of ours outlives its owner.
 *
 * Exercised against Umbraco's real `UmbVariantPropertyGuardManager` and
 * `UmbValidationController`.
 */

import { beforeEach, describe, expect, it } from "vitest";

import { UmbValidationController } from "@umbraco-cms/backoffice/validation";
import { UmbVariantPropertyGuardManager } from "@umbraco-cms/backoffice/property";
import { UmbVariantId } from "@umbraco-cms/backoffice/variant";
import { BehaviorSubject } from "@umbraco-cms/backoffice/external/rxjs";

import { UmbfyPropertyRuleOwnerRuntime, type OwnerPropertyValue } from "./owner-runtime.js";
import { UmbfyTestControllerHost } from "./test-host.test-support.js";
import type { PropertyRule } from "../evaluation/types.js";

const DISPLAY_LINK = "11111111-1111-4111-8111-111111111111";
const LINK = "22222222-2222-4222-8222-222222222222";

/** The Journey Card rule from the specification's acceptance scenario. */
function displayLinkRule(): PropertyRule {
  return {
    id: "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa",
    contentTypeKey: "cccccccc-cccc-4ccc-8ccc-cccccccccccc",
    name: "Display Link Configuration",
    enabled: true,
    priority: 100,
    condition: {
      logic: "and",
      conditions: [
        {
          source: { propertyKey: DISPLAY_LINK, alias: "displayLink", scope: "currentElement" },
          operator: "isTrue",
          values: [],
        },
      ],
    },
    targets: [
      {
        property: { propertyKey: LINK, alias: "link", scope: "currentElement" },
        onMatch: { visibility: "show", validation: "required", editability: "editable" },
        onMismatch: { visibility: "hide", validation: "optional", editability: "disabled" },
      },
    ],
  };
}

interface Harness {
  readonly host: UmbfyTestControllerHost;
  readonly viewGuard: UmbVariantPropertyGuardManager;
  readonly writeGuard: UmbVariantPropertyGuardManager;
  readonly validation: UmbValidationController;
  readonly values: BehaviorSubject<readonly OwnerPropertyValue[] | undefined>;
  readonly runtime: UmbfyPropertyRuleOwnerRuntime;
  /** Whether the link property is currently visible, as a property editor would ask. */
  linkVisible(): boolean;
  linkWritable(): boolean;
  messageBodies(): string[];
}

const INVARIANT = UmbVariantId.CreateInvariant();

const CONTENT_TYPE = "cccccccc-cccc-4ccc-8ccc-cccccccccccc";

async function harness(
  rules: readonly PropertyRule[],
  displayLink: unknown,
  link: unknown,
  /**
   * Property editor of the `link` property, as the runtime feed supplies it. Left out by
   * most tests, which only care about visibility; set by the emptiness tests, because
   * whether `"[]"` counts as filled in depends on the editor.
   */
  linkEditorAlias?: string,
): Promise<Harness> {
  const host = new UmbfyTestControllerHost();
  const viewGuard = new UmbVariantPropertyGuardManager(host);
  const writeGuard = new UmbVariantPropertyGuardManager(host);
  const validation = new UmbValidationController(host);

  // Umbraco's own workspace and block-element owners do this; the defaults otherwise
  // deny everything and nothing would be visible even with no rules.
  viewGuard.fallbackToPermitted();
  writeGuard.fallbackToPermitted();

  const values = new BehaviorSubject<readonly OwnerPropertyValue[] | undefined>([
    { alias: "displayLink", value: displayLink },
    { alias: "link", value: link },
  ]);

  const owner = {
    structure: {
      contentTypeUniques: new BehaviorSubject<string[]>([CONTENT_TYPE]),
      contentTypeProperties: new BehaviorSubject([
        { unique: DISPLAY_LINK, alias: "displayLink", variesByCulture: false, variesBySegment: false },
        { unique: LINK, alias: "link", variesByCulture: false, variesBySegment: false },
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
      ] as any),
    },
    values,
    propertyViewGuard: viewGuard,
    propertyWriteGuard: writeGuard,
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
  } as any;

  const runtime = new UmbfyPropertyRuleOwnerRuntime(host, {
    owner,
    datasetVariantIds: new BehaviorSubject<readonly UmbVariantId[]>([INVARIANT]),
    validationFor: () => validation,
    configuration: () => ({}),
    // The rule set normally comes from the Management API; injected here so the test
    // exercises the guard and validation behaviour rather than the fetch.
    loadRules: async () => rules,
    editorAliases: linkEditorAlias === undefined
      ? new Map()
      : new Map([[LINK.toLowerCase(), linkEditorAlias]]),
    scopeLabel: "test",
  });

  await runtime.ready;

  return {
    host,
    viewGuard,
    writeGuard,
    validation,
    values,
    runtime,
    linkVisible: () =>
      viewGuard.getIsPermittedForVariantAndProperty(INVARIANT, { unique: LINK }, INVARIANT),
    linkWritable: () =>
      writeGuard.getIsPermittedForVariantAndProperty(INVARIANT, { unique: LINK }, INVARIANT),
    messageBodies: () => validation.messages.getMessages().map((message) => message.body),
  };
}

describe("UmbfyPropertyRuleOwnerRuntime", () => {
  let scenario: Harness;

  beforeEach(async () => {
    scenario = await harness([displayLinkRule()], false, "/kept/");
  });

  it("leaves everything permitted when there are no rules", async () => {
    const empty = await harness([], false, null);

    expect(empty.linkVisible()).toBe(true);
    expect(empty.linkWritable()).toBe(true);
    expect(empty.messageBodies()).toEqual([]);
  });

  it("hides and disables the target while the condition is false", () => {
    expect(scenario.linkVisible()).toBe(false);
    expect(scenario.linkWritable()).toBe(false);
  });

  it("does not require a hidden property, so the document stays publishable", () => {
    expect(scenario.messageBodies()).toEqual([]);
  });

  it("shows, enables and requires the target as soon as the condition turns true", () => {
    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: null },
    ]);

    expect(scenario.linkVisible()).toBe(true);
    expect(scenario.linkWritable()).toBe(true);
    expect(scenario.messageBodies()).toHaveLength(1);
  });

  it("preserves the existing value when the condition turns false again", () => {
    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: "/contact/" },
    ]);
    scenario.values.next([
      { alias: "displayLink", value: false },
      { alias: "link", value: "/contact/" },
    ]);

    expect(scenario.linkVisible()).toBe(false);

    // The runtime never writes a property value: hiding must not clear what the editor
    // typed, so it comes back unchanged when the condition flips back.
    const link = scenario.values.getValue()?.find((row) => row.alias === "link");
    expect(link?.value).toBe("/contact/");
  });

  it("clears the conditional requirement once the property is filled in", () => {
    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: null },
    ]);
    expect(scenario.messageBodies()).toHaveLength(1);

    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: "/contact/" },
    ]);
    expect(scenario.messageBodies()).toEqual([]);
  });

  it("adds only deny rules, so it can never grant what another extension denied", () => {
    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: null },
    ]);

    // "Show" must remove our rule rather than add permitted: true. A permit would
    // override a fallbackToNotPermitted() set by Umbraco's own property-value user
    // permissions and hand the editor a property they are not allowed to see.
    expect(scenario.viewGuard.getRules().every((rule) => rule.permitted === false)).toBe(true);
    expect(scenario.writeGuard.getRules().every((rule) => rule.permitted === false)).toBe(true);
  });

  it("respects a stricter fallback set by another extension", () => {
    scenario.viewGuard.fallbackToNotPermitted();
    scenario.values.next([
      { alias: "displayLink", value: true },
      { alias: "link", value: null },
    ]);

    // Our rule was removed, so the stricter fallback decides. The engine cannot reveal
    // what Umbraco itself hides.
    expect(scenario.linkVisible()).toBe(false);
  });

  it("removes every rule and message it added when the runtime is destroyed", () => {
    expect(scenario.viewGuard.getRules()).not.toHaveLength(0);

    scenario.runtime.destroy();

    expect(scenario.viewGuard.getRules()).toHaveLength(0);
    expect(scenario.writeGuard.getRules()).toHaveLength(0);
    expect(scenario.messageBodies()).toEqual([]);
  });

  it("keeps two instances of the same element type independent", async () => {
    const first = await harness([displayLinkRule()], true, null);
    const second = await harness([displayLinkRule()], false, null);

    expect(first.linkVisible()).toBe(true);
    expect(second.linkVisible()).toBe(false);

    // Each instance has its own guard managers, so changing one cannot move the other.
    first.values.next([
      { alias: "displayLink", value: false },
      { alias: "link", value: null },
    ]);

    expect(first.linkVisible()).toBe(false);
    expect(second.linkVisible()).toBe(false);
  });
});

describe("editor-aware emptiness", () => {
  // A Multi URL Picker with nothing chosen persists as the string "[]". Before the shared
  // emptiness contract this counted as filled in, so a conditional requirement on a link
  // picker passed with no link chosen — on the client and on the server.
  it("treats an empty Multi URL Picker as unfilled", async () => {
    const scenario = await harness([displayLinkRule()], true, "[]", "Umbraco.MultiUrlPicker");

    expect(scenario.linkVisible()).toBe(true);
    expect(scenario.messageBodies()).toHaveLength(1);
  });

  it("treats a picker item with no identity as unfilled", async () => {
    const scenario = await harness(
      [displayLinkRule()],
      true,
      '[{"url":"","name":""}]',
      "Umbraco.MultiUrlPicker",
    );

    expect(scenario.messageBodies()).toHaveLength(1);
  });

  it("accepts a chosen link", async () => {
    const scenario = await harness(
      [displayLinkRule()],
      true,
      '[{"name":"Docs","url":"https://umbraco.com"}]',
      "Umbraco.MultiUrlPicker",
    );

    expect(scenario.messageBodies()).toEqual([]);
  });

  it("treats cleared rich text markup as unfilled", async () => {
    const scenario = await harness([displayLinkRule()], true, "<p>&nbsp;</p>", "Umbraco.RichText");

    expect(scenario.messageBodies()).toHaveLength(1);
  });

  it("treats an emptied Block List as unfilled", async () => {
    const scenario = await harness(
      [displayLinkRule()],
      true,
      '{"layout":{"Umbraco.BlockList":[]},"contentData":[],"settingsData":[]}',
      "Umbraco.BlockList",
    );

    expect(scenario.messageBodies()).toHaveLength(1);
  });

  it("accepts a number of zero", async () => {
    const scenario = await harness([displayLinkRule()], true, 0, "Umbraco.Integer");

    expect(scenario.messageBodies()).toEqual([]);
  });
});
