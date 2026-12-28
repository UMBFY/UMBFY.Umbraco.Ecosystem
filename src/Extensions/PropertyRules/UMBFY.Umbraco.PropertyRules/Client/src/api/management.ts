/**
 * The configuration-side Management API calls: schema lookup and rule CRUD.
 *
 * Kept apart from `rule-repository.ts`, which serves the content editor runtime through a
 * different endpoint and a different authorization policy: configuring rules needs Document
 * Types access, applying them needs only Content access.
 */

import { requestJson, type UmbfyApiConfigurationProvider } from "./http.js";
import type {
  ContentTypeSchemaResponseModel,
  PropertyRuleListResponseModel,
  PropertyRuleResponseModel,
  PropertyRuleWriteResponseModel,
  RuleDiagnosticModel,
} from "./wire-types.js";

/**
 * The configuration controller's route. The runtime feed sits beside it under `runtime/`
 * and is reached by `rule-repository.ts`; everything here is the `rules` controller, whose
 * own route segment the client must spell out.
 */
function rules(suffix = ""): string {
  return suffix === "" ? "rules" : `rules/${suffix}`;
}

/** The schema of one content type, with the operators applicable to each property. */
export function getContentTypeSchema(
  configuration: UmbfyApiConfigurationProvider,
  contentTypeKey: string,
  signal?: AbortSignal,
): Promise<ContentTypeSchemaResponseModel> {
  return requestJson<ContentTypeSchemaResponseModel>(
    configuration,
    rules(`schema/${encodeURIComponent(contentTypeKey)}`),
    { signal },
  );
}

/** Every content type that can carry rules, for the central management view. */
export function getContentTypes(
  configuration: UmbfyApiConfigurationProvider,
  signal?: AbortSignal,
): Promise<readonly ContentTypeSchemaResponseModel[]> {
  return requestJson<readonly ContentTypeSchemaResponseModel[]>(configuration, rules("schema"), { signal });
}

/** Options for listing rules. */
export interface ListRulesOptions {
  readonly contentTypeKey?: string;
  readonly search?: string;
  readonly skip?: number;
  readonly take?: number;
  readonly signal?: AbortSignal;
}

/** A page of rules, for the management UI. */
export function listRules(
  configuration: UmbfyApiConfigurationProvider,
  options: ListRulesOptions = {},
): Promise<PropertyRuleListResponseModel> {
  return requestJson<PropertyRuleListResponseModel>(configuration, rules(), {
    query: {
      contentTypeKey: options.contentTypeKey,
      search: options.search,
      skip: options.skip?.toString(),
      take: options.take?.toString(),
    },
    signal: options.signal,
  });
}

/** One rule by id. */
export function getRule(
  configuration: UmbfyApiConfigurationProvider,
  id: string,
  signal?: AbortSignal,
): Promise<PropertyRuleResponseModel> {
  return requestJson<PropertyRuleResponseModel>(configuration, rules(encodeURIComponent(id)), { signal });
}

/** Creates a rule. The server always assigns a fresh id, so this cannot overwrite. */
export function createRule(
  configuration: UmbfyApiConfigurationProvider,
  body: unknown,
  signal?: AbortSignal,
): Promise<PropertyRuleWriteResponseModel> {
  return requestJson<PropertyRuleWriteResponseModel>(configuration, rules(), {
    method: "POST",
    body,
    signal,
  });
}

/**
 * Updates a rule. The body carries the version the edit started from; the server rejects a
 * stale one with 409 rather than clobbering a concurrent edit.
 */
export function updateRule(
  configuration: UmbfyApiConfigurationProvider,
  id: string,
  body: unknown,
  signal?: AbortSignal,
): Promise<PropertyRuleWriteResponseModel> {
  return requestJson<PropertyRuleWriteResponseModel>(configuration, rules(encodeURIComponent(id)), {
    method: "PUT",
    body,
    signal,
  });
}

/** Deletes a rule. */
export function deleteRule(
  configuration: UmbfyApiConfigurationProvider,
  id: string,
  signal?: AbortSignal,
): Promise<void> {
  return requestJson<void>(configuration, rules(encodeURIComponent(id)), { method: "DELETE", signal });
}

/** Copies a rule. The copy is created disabled, so a duplicate never takes effect by accident. */
export function duplicateRule(
  configuration: UmbfyApiConfigurationProvider,
  id: string,
  signal?: AbortSignal,
): Promise<PropertyRuleWriteResponseModel> {
  return requestJson<PropertyRuleWriteResponseModel>(
    configuration,
    rules(`${encodeURIComponent(id)}/duplicate`),
    { method: "POST", signal },
  );
}

/** Enables or disables a rule without reopening it. */
export function setRuleEnabled(
  configuration: UmbfyApiConfigurationProvider,
  id: string,
  enabled: boolean,
  signal?: AbortSignal,
): Promise<PropertyRuleWriteResponseModel> {
  return requestJson<PropertyRuleWriteResponseModel>(
    configuration,
    rules(`${encodeURIComponent(id)}/enabled`),
    { method: "PUT", body: { enabled }, signal },
  );
}

/** Validates a draft rule without saving it, so the editor can show problems as they appear. */
export function validateRule(
  configuration: UmbfyApiConfigurationProvider,
  body: unknown,
  signal?: AbortSignal,
): Promise<readonly RuleDiagnosticModel[]> {
  return requestJson<readonly RuleDiagnosticModel[]>(configuration, rules("validate"), {
    method: "POST",
    body,
    signal,
  });
}

/** Diagnostics across every stored rule, for the central management view. */
export function getDiagnostics(
  configuration: UmbfyApiConfigurationProvider,
  signal?: AbortSignal,
): Promise<readonly RuleDiagnosticModel[]> {
  return requestJson<readonly RuleDiagnosticModel[]>(configuration, rules("diagnostics"), { signal });
}
