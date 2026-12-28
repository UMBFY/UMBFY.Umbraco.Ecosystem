/**
 * Applies property rules to one property data owner: a document workspace, or one side
 * (content or settings) of one block instance.
 *
 * Everything here goes through Umbraco's own extension points, verified against
 * `@umbraco-cms/backoffice` 17.6.2 (ADR-0019 D2):
 *
 * - visibility and editability through `propertyViewGuard` / `propertyWriteGuard`
 *   (`UmbVariantPropertyGuardManager`);
 * - conditional requirements through the owner's `UmbValidationController`, addressed by
 *   the same JSON data path Umbraco uses for property values;
 * - values observed through the owner's own `values` observable.
 *
 * No DOM is read or written, no CSS selector targets a native editor, nothing polls and no
 * property editor is wrapped or replaced.
 *
 * One instance of this class serves one owner, so two blocks of the same Element Type keep
 * independent state without any bookkeeping of ours: Umbraco instantiates a
 * `workspaceContext` extension per block workspace, including for inline-edited blocks.
 */

import { UmbControllerBase } from "@umbraco-cms/backoffice/class-api";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { UmbDataPathPropertyValueQuery } from "@umbraco-cms/backoffice/validation";
import { UmbVariantId } from "@umbraco-cms/backoffice/variant";
import type { Observable } from "@umbraco-cms/backoffice/external/rxjs";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import type { UmbPropertyTypeModel } from "@umbraco-cms/backoffice/content-type";
import type { UmbValidationController } from "@umbraco-cms/backoffice/validation";
import type { UmbVariantPropertyGuardManager } from "@umbraco-cms/backoffice/property";

import {
  UMBFY_PROPERTY_RULES_GUARD_PREFIX,
  UMBFY_PROPERTY_RULES_VALIDATION_TYPE,
} from "../constants.js";
import { getRulesForContentType } from "../api/rule-repository.js";
import { isValueEmptyForEditor } from "../evaluation/emptiness.js";
import type { UmbfyApiConfigurationProvider } from "../api/http.js";
import { relevantProperties, resolveRules, type PropertyValueLookup } from "../evaluation/resolve.js";
import type { PropertyReference, PropertyRule, ResolvedPropertyState } from "../evaluation/types.js";

/** One property value row, as an owner's `values` observable emits them. */
export interface OwnerPropertyValue {
  readonly alias: string;
  readonly value?: unknown;
  readonly culture?: string | null;
  readonly segment?: string | null;
}

/**
 * The part of `UmbContentWorkspaceContext` and `UmbBlockElementManager` this runtime needs.
 *
 * Both satisfy it structurally. Note that `propertyViewGuard` and `propertyWriteGuard` are
 * *not* declared on the shared `UmbElementPropertyDataOwner` interface — each of the two
 * concrete types declares its own pair — so this local interface is what unifies them.
 */
export interface PropertyRuleDataOwner {
  readonly structure: {
    readonly contentTypeUniques: Observable<string[]>;
    readonly contentTypeProperties: Observable<UmbPropertyTypeModel[]>;
  };
  readonly values: Observable<readonly OwnerPropertyValue[] | undefined>;
  readonly propertyViewGuard: UmbVariantPropertyGuardManager;
  readonly propertyWriteGuard: UmbVariantPropertyGuardManager;
}

/** How the runtime reaches the pieces that differ between a document and a block. */
export interface PropertyRuleOwnerContext {
  /** The owner whose properties are governed. */
  readonly owner: PropertyRuleDataOwner;

  /**
   * The owner whose values `currentBlockSettings`-scoped conditions read. Undefined outside
   * a block, in which case such conditions resolve as empty.
   */
  readonly settingsOwner?: PropertyRuleDataOwner;

  /** The dataset variants currently in play. A document in split view has more than one. */
  readonly datasetVariantIds: Observable<readonly UmbVariantId[]>;

  /** The validation controller for a dataset variant, if the owner has one. */
  readonly validationFor: (variantId: UmbVariantId) => UmbValidationController | undefined;

  /** Supplies the Management API configuration. */
  readonly configuration: UmbfyApiConfigurationProvider;

  /**
   * Loads the rules for a set of content type keys. Defaults to the Management API
   * repository; injectable so the runtime's guard and validation behaviour can be tested
   * without a server, and so a future caller can supply an already-loaded set.
   */
  readonly loadRules?: (contentTypeKeys: readonly string[]) => Promise<readonly PropertyRule[]>;

  /**
   * Property editor schema alias per property key, lower-cased. Supplied by the runtime
   * feed in production; a test can pass it alongside `loadRules`.
   */
  readonly editorAliases?: ReadonlyMap<string, string>;

  /** A label for diagnostics. Never carries a content value. */
  readonly scopeLabel: string;
}

interface PropertyMeta {
  readonly unique: string;
  readonly alias: string;
  readonly variesByCulture: boolean;
  readonly variesBySegment: boolean;
  /**
   * Property editor schema alias, or null when the runtime feed did not carry one.
   * Umbraco's own property model has only `dataType.unique`, so this comes from the
   * package's runtime endpoint; without it the client could not tell that an empty Multi
   * URL Picker persists as `"[]"`.
   */
  readonly editorAlias: string | null;
}

/** Guard axis, used to build a rule unique. */
type GuardAxis = "view" | "write";

function guardUnique(axis: GuardAxis, propertyKey: string, variantId: UmbVariantId): string {
  return `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}:${axis}:${propertyKey}:${variantId.toString()}`;
}

function messageKey(propertyKey: string, variantId: UmbVariantId): string {
  return `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}:required:${propertyKey}:${variantId.toString()}`;
}

export class UmbfyPropertyRuleOwnerRuntime extends UmbControllerBase {
  #context: PropertyRuleOwnerContext;
  #rules: readonly PropertyRule[] = [];
  #properties = new Map<string, PropertyMeta>();
  #settingsProperties = new Map<string, PropertyMeta>();
  #editorAliases: ReadonlyMap<string, string> = new Map();
  #values: readonly OwnerPropertyValue[] = [];
  #settingsValues: readonly OwnerPropertyValue[] = [];
  #variantIds: readonly UmbVariantId[] = [UmbVariantId.CreateInvariant()];
  #contentTypeKeys: readonly string[] = [];

  /** Guard uniques and message keys this runtime currently owns, so it removes only its own. */
  #appliedGuardUniques = new Set<string>();
  #appliedMessageKeys = new Set<string>();

  /**
   * Last seen values of the properties that can change the outcome: every condition source
   * and every conditionally-required target. Used to skip re-evaluation entirely when an
   * unrelated property changed.
   */
  #observedSnapshot = new Map<string, unknown>();

  #markReady!: () => void;

  /**
   * Localizes a message before it is handed to the validation controller. Umbraco does not
   * reliably localize a message body — its own hint manager does not render the body at all
   * — so an untranslated key would reach the editor verbatim. Resolving it here also means
   * an administrator's own message is passed through unchanged, because `string()` only
   * substitutes a value that starts with `#`.
   */
  #localize: UmbLocalizationController;

  /**
   * Resolves once the first rule load has been applied. The editor does not wait on this —
   * properties stay as Umbraco configured them until the rules arrive — but a test can.
   */
  readonly ready: Promise<void>;

  constructor(host: UmbControllerHost, context: PropertyRuleOwnerContext) {
    super(host);
    this.#context = context;
    this.#localize = new UmbLocalizationController(this);
    this.ready = new Promise<void>((resolve) => {
      this.#markReady = resolve;
    });

    this.observe(
      context.owner.structure.contentTypeUniques,
      (uniques) => void this.#onContentTypesChanged(uniques ?? []),
      `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-contentTypes-${context.scopeLabel}`,
    );

    this.observe(
      context.owner.structure.contentTypeProperties,
      (properties) => {
        this.#properties = toPropertyMap(properties ?? [], this.#editorAliases);
        this.#reevaluate({ force: true });
      },
      `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-properties-${context.scopeLabel}`,
    );

    this.observe(
      context.owner.values,
      (values) => {
        this.#values = values ?? [];
        this.#reevaluate();
      },
      `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-values-${context.scopeLabel}`,
    );

    this.observe(
      context.datasetVariantIds,
      (variantIds) => {
        this.#variantIds =
          variantIds === undefined || variantIds.length === 0
            ? [UmbVariantId.CreateInvariant()]
            : variantIds;
        this.#reevaluate({ force: true });
      },
      `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-variants-${context.scopeLabel}`,
    );

    if (context.settingsOwner !== undefined) {
      this.observe(
        context.settingsOwner.structure.contentTypeProperties,
        (properties) => {
          this.#settingsProperties = toPropertyMap(properties ?? [], this.#editorAliases);
          this.#reevaluate({ force: true });
        },
        `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-settingsProperties-${context.scopeLabel}`,
      );

      this.observe(
        context.settingsOwner.values,
        (values) => {
          this.#settingsValues = values ?? [];
          this.#reevaluate();
        },
        `${UMBFY_PROPERTY_RULES_GUARD_PREFIX}-settingsValues-${context.scopeLabel}`,
      );
    }
  }

  async #onContentTypesChanged(uniques: readonly string[]): Promise<void> {
    // The structure holds the owner content type and every composition, so a rule authored
    // on a composition applies to each content type that inherits it.
    if (sameKeys(this.#contentTypeKeys, uniques)) {
      return;
    }

    this.#contentTypeKeys = [...uniques];

    let rules: readonly PropertyRule[];
    let editorAliases: ReadonlyMap<string, string>;

    if (this.#context.loadRules !== undefined) {
      rules = await this.#context.loadRules(this.#contentTypeKeys);
      editorAliases = this.#context.editorAliases ?? new Map();
    } else {
      const sets = await Promise.all(
        this.#contentTypeKeys.map((key) =>
          getRulesForContentType(this.#context.configuration, key, {
            onError: (error) => this.#reportLoadFailure(error),
          }),
        ),
      );

      // The owner content type and its compositions each return their own properties;
      // merging them is safe because a property key identifies a property globally.
      const merged = new Map<string, string>();
      for (const set of sets) {
        for (const [key, alias] of set.editorAliases) {
          merged.set(key, alias);
        }
      }

      rules = sets.flatMap((set) => set.rules);
      editorAliases = merged;
    }

    // A later emission may have superseded this load while it was in flight.
    if (!sameKeys(this.#contentTypeKeys, uniques)) {
      return;
    }

    this.#editorAliases = editorAliases;
    this.#properties = toPropertyMap([...this.#properties.values()], editorAliases);
    this.#settingsProperties = toPropertyMap([...this.#settingsProperties.values()], editorAliases);
    this.#rules = rules;
    this.#reevaluate({ force: true });
    this.#markReady();
  }

  #reportLoadFailure(error: unknown): void {
    // Diagnostics carry the scope label and the error only: never a property value.
    // Nothing is transmitted anywhere.
    console.warn(
      `[UMBFY Property Rules] Could not load rules for ${this.#context.scopeLabel}; `
        + "properties are left as Umbraco configured them.",
      error,
    );
  }

  /**
   * Re-resolves and re-applies. Skipped when no property any rule observes has changed,
   * which is what keeps typing in an unrelated field from churning the guards.
   */
  #reevaluate(options: { readonly force?: boolean } = {}): void {
    if (this.#rules.length === 0) {
      if (this.#appliedGuardUniques.size > 0 || this.#appliedMessageKeys.size > 0) {
        this.#removeAll();
      }
      return;
    }

    const relevant = relevantProperties(this.#rules);
    const snapshot = this.#snapshotObserved(relevant);

    if (options.force !== true && sameSnapshot(this.#observedSnapshot, snapshot)) {
      return;
    }

    this.#observedSnapshot = snapshot;

    const keepGuards = new Set<string>();
    const keepMessages = new Set<string>();

    for (const datasetVariantId of this.#variantIds) {
      const states = resolveRules(this.#rules, this.#lookupFor(datasetVariantId));

      for (const state of states.values()) {
        this.#applyState(state, datasetVariantId, keepGuards, keepMessages);
      }
    }

    // Remove only what this runtime added and no longer wants. Core's own rules, and other
    // packages', are never touched: nothing here calls clearRules().
    for (const unique of this.#appliedGuardUniques) {
      if (!keepGuards.has(unique)) {
        this.#context.owner.propertyViewGuard.removeRule(unique);
        this.#context.owner.propertyWriteGuard.removeRule(unique);
      }
    }

    for (const [variantKey, controller] of this.#validationControllers()) {
      for (const key of this.#appliedMessageKeys) {
        if (!keepMessages.has(key) && key.endsWith(variantKey)) {
          controller.messages.removeMessageByKey(key);
        }
      }
    }

    this.#appliedGuardUniques = keepGuards;
    this.#appliedMessageKeys = keepMessages;
  }

  #applyState(
    state: ResolvedPropertyState,
    datasetVariantId: UmbVariantId,
    keepGuards: Set<string>,
    keepMessages: Set<string>,
  ): void {
    const meta = this.#properties.get(state.propertyKey);
    if (meta === undefined) {
      // The rule names a property this content type no longer has. Reported as a
      // diagnostic by the configuration UI; silently inert here.
      return;
    }

    const propertyVariantId = datasetVariantId.toVariant(meta.variesByCulture, meta.variesBySegment);
    const propertyType = { unique: state.propertyKey };

    const viewUnique = guardUnique("view", state.propertyKey, datasetVariantId);
    const writeUnique = guardUnique("write", state.propertyKey, datasetVariantId);

    if (state.hidden) {
      // Deny-only. A `permitted: true` rule would override the fallback another extension
      // set with fallbackToNotPermitted() — Umbraco's own document property-value user
      // permissions do exactly that — and would hand an editor a property their user
      // permissions deny. Showing a property therefore only ever means removing our own
      // deny rule, never granting anything.
      this.#context.owner.propertyViewGuard.addRule({
        unique: viewUnique,
        permitted: false,
        propertyType,
        variantId: propertyVariantId,
        datasetVariantId,
      });
      keepGuards.add(viewUnique);
    } else {
      this.#context.owner.propertyViewGuard.removeRule(viewUnique);
    }

    if (state.writeDenied) {
      this.#context.owner.propertyWriteGuard.addRule({
        unique: writeUnique,
        permitted: false,
        propertyType,
        variantId: propertyVariantId,
        datasetVariantId,
      });
      keepGuards.add(writeUnique);
    } else {
      this.#context.owner.propertyWriteGuard.removeRule(writeUnique);
    }

    this.#applyRequirement(state, meta, datasetVariantId, propertyVariantId, keepMessages);
  }

  #applyRequirement(
    state: ResolvedPropertyState,
    meta: PropertyMeta,
    datasetVariantId: UmbVariantId,
    propertyVariantId: UmbVariantId,
    keepMessages: Set<string>,
  ): void {
    const controller = this.#context.validationFor(datasetVariantId);
    if (controller === undefined) {
      return;
    }

    const key = messageKey(state.propertyKey, datasetVariantId);

    // A hidden property is never required: the engine already downgraded that, but a
    // message would be unreachable even if it had not.
    const unmet =
      state.required
      && !state.hidden
      && isValueEmptyForEditor(
        meta.editorAlias,
        this.#rawValue(this.#values, meta, propertyVariantId),
      );

    if (!unmet) {
      controller.messages.removeMessageByKey(key);
      return;
    }

    const path = `$.values[${UmbDataPathPropertyValueQuery({
      alias: meta.alias,
      culture: meta.variesByCulture ? propertyVariantId.culture : null,
      segment: meta.variesBySegment ? propertyVariantId.segment : null,
    })}].value`;

    const body = this.#localize.string(
      state.validationMessage ?? "#umbfyPropertyRules_conditionalRequired",
    );

    controller.messages.addMessage(UMBFY_PROPERTY_RULES_VALIDATION_TYPE, path, body, key);
    keepMessages.add(key);
  }

  #validationControllers(): Map<string, UmbValidationController> {
    const controllers = new Map<string, UmbValidationController>();

    for (const variantId of this.#variantIds) {
      const controller = this.#context.validationFor(variantId);
      if (controller !== undefined) {
        controllers.set(variantId.toString(), controller);
      }
    }

    return controllers;
  }

  /** Builds the value lookup for one dataset variant, across both datasets of a block. */
  #lookupFor(datasetVariantId: UmbVariantId): PropertyValueLookup {
    return (reference: PropertyReference) => {
      const settingsScoped = reference.scope === "currentBlockSettings";
      const map = settingsScoped ? this.#settingsProperties : this.#properties;
      const rows = settingsScoped ? this.#settingsValues : this.#values;

      const meta = map.get(reference.propertyKey);
      if (meta === undefined) {
        // A deleted or out-of-scope source reads as empty, which the fixtures pin down as
        // "does not match" rather than an error.
        return undefined;
      }

      return this.#rawValue(
        rows,
        meta,
        datasetVariantId.toVariant(meta.variesByCulture, meta.variesBySegment),
      );
    };
  }

  #rawValue(
    rows: readonly OwnerPropertyValue[],
    meta: PropertyMeta,
    propertyVariantId: UmbVariantId,
  ): unknown {
    const culture = meta.variesByCulture ? propertyVariantId.culture : null;
    const segment = meta.variesBySegment ? propertyVariantId.segment : null;

    const match = rows.find(
      (row) =>
        row.alias === meta.alias
        && (row.culture ?? null) === culture
        && (row.segment ?? null) === segment,
    );

    if (match !== undefined) {
      return match.value;
    }

    // Fall back to the invariant row: a property that has only ever been saved invariantly
    // still has a value an editor can see.
    return rows.find((row) => row.alias === meta.alias && (row.culture ?? null) === null)?.value;
  }

  #snapshotObserved(observed: ReadonlySet<string>): Map<string, unknown> {
    const snapshot = new Map<string, unknown>();

    for (const datasetVariantId of this.#variantIds) {
      const lookup = this.#lookupFor(datasetVariantId);

      for (const propertyKey of observed) {
        for (const scope of ["currentElement", "currentBlockSettings"] as const) {
          const value = lookup({ propertyKey, alias: "", scope });
          if (value !== undefined) {
            snapshot.set(`${datasetVariantId.toString()}|${scope}|${propertyKey}`, value);
          }
        }
      }
    }

    return snapshot;
  }

  /** Removes every guard rule and message this runtime added. */
  #removeAll(): void {
    for (const unique of this.#appliedGuardUniques) {
      this.#context.owner.propertyViewGuard.removeRule(unique);
      this.#context.owner.propertyWriteGuard.removeRule(unique);
    }
    this.#appliedGuardUniques = new Set();

    for (const [, controller] of this.#validationControllers()) {
      for (const key of this.#appliedMessageKeys) {
        controller.messages.removeMessageByKey(key);
      }
    }
    this.#appliedMessageKeys = new Set();
    this.#observedSnapshot = new Map();
  }

  override destroy(): void {
    // Leaving a deny rule behind would hide a property for the rest of the session.
    this.#removeAll();
    super.destroy();
  }
}

function toPropertyMap(
  properties: readonly (UmbPropertyTypeModel | PropertyMeta)[],
  editorAliases: ReadonlyMap<string, string>,
): Map<string, PropertyMeta> {
  const map = new Map<string, PropertyMeta>();

  for (const property of properties) {
    map.set(property.unique, {
      unique: property.unique,
      alias: property.alias,
      variesByCulture: property.variesByCulture === true,
      variesBySegment: property.variesBySegment === true,
      editorAlias: editorAliases.get(property.unique.toLowerCase()) ?? null,
    });
  }

  return map;
}

function sameKeys(left: readonly string[], right: readonly string[]): boolean {
  return left.length === right.length && left.every((key, index) => key === right[index]);
}

function sameSnapshot(left: ReadonlyMap<string, unknown>, right: ReadonlyMap<string, unknown>): boolean {
  if (left.size !== right.size) {
    return false;
  }

  for (const [key, value] of left) {
    if (!right.has(key) || right.get(key) !== value) {
      return false;
    }
  }

  return true;
}
