/**
 * The Management API wire shapes, exactly as `UMBFY.Umbraco.PropertyRules.Api.Models` and
 * `Serialization.RuleSpecificationDocument` serialize them (camelCase).
 *
 * Deliberately separate from the evaluator's own model in `evaluation/types.ts`: the wire
 * shape is a storage and import/export contract that may only gain optional members, while
 * the evaluator model is free to change. `mapRule` bridges the two.
 */

/** One action set on one branch of a rule. */
export interface ActionSetDocument {
  readonly visibility?: string;
  readonly validation?: string;
  readonly editability?: string;
  readonly validationMessage?: string | null;
  readonly warningMessage?: string | null;
  readonly helpMessage?: string | null;
}

/** One target property and its two branches. */
export interface RuleTargetDocument {
  readonly propertyKey: string;
  readonly propertyAlias: string;
  readonly scope?: string;
  readonly onMatch?: ActionSetDocument;
  readonly onMismatch?: ActionSetDocument;
}

/** One leaf condition. */
export interface ConditionDocument {
  readonly propertyKey: string;
  readonly propertyAlias: string;
  readonly scope?: string;
  readonly operator: string;
  readonly values?: readonly string[];
}

/** A condition group, nestable. */
export interface ConditionGroupDocument {
  readonly logic?: string;
  readonly conditions?: readonly ConditionDocument[];
  readonly groups?: readonly ConditionGroupDocument[];
}

/** A rule's condition tree and targets. */
export interface RuleSpecificationDocument {
  readonly schemaVersion?: number;
  readonly condition?: ConditionGroupDocument;
  readonly targets?: readonly RuleTargetDocument[];
}

/** A rule as the API returns it. */
export interface PropertyRuleResponseModel {
  readonly id: string;
  readonly contentTypeKey: string;
  readonly contentTypeAlias: string;
  readonly name: string;
  readonly description?: string | null;
  readonly enabled: boolean;
  readonly priority: number;
  readonly schemaVersion: number;
  readonly specification: RuleSpecificationDocument;
  readonly createdUtc: string;
  readonly updatedUtc: string;
  readonly version: number;
  readonly conditionSummary: string;
  readonly targetAliases: readonly string[];
}

/** A page of rules. */
export interface PropertyRuleListResponseModel {
  readonly items: readonly PropertyRuleResponseModel[];
  readonly total: number;
}

/** One property as the content editor runtime needs to know it. */
export interface RuntimePropertyModel {
  readonly propertyKey: string;
  readonly alias: string;
  readonly editorAlias: string;
}

/**
 * The runtime feed: a content type's enabled rules plus the property editor of each of its
 * properties. The editor aliases are needed because Umbraco's own `UmbPropertyTypeModel`
 * carries only `dataType.unique`, so the client cannot otherwise tell that a property is a
 * Multi URL Picker and that `"[]"` therefore means empty.
 */
export interface RuntimeRuleSetResponseModel {
  readonly items: readonly PropertyRuleResponseModel[];
  readonly total: number;
  readonly properties?: readonly RuntimePropertyModel[];
}

/** One diagnostic from the validator. */
export interface RuleDiagnosticModel {
  readonly code: string;
  readonly severity: "info" | "warning" | "error" | string;
  readonly message: string;
  readonly ruleId?: string | null;
  readonly ruleName?: string | null;
  readonly contentTypeKey?: string | null;
  readonly propertyKey?: string | null;
  readonly propertyAlias?: string | null;
}

/** The result of a create or update. */
export interface PropertyRuleWriteResponseModel {
  readonly rule?: PropertyRuleResponseModel | null;
  readonly diagnostics: readonly RuleDiagnosticModel[];
}

/** One property of a content type, as the schema endpoint returns it. */
export interface PropertyDefinitionModel {
  readonly key: string;
  readonly alias: string;
  readonly name: string;
  readonly description?: string | null;
  readonly editorAlias: string;
  readonly editorUiAlias?: string | null;
  readonly groupName?: string | null;
  readonly sortOrder: number;
  readonly isMandatory: boolean;
  readonly variesByCulture: boolean;
  readonly isInherited: boolean;
  /** Operator wire names applicable to this property's editor. */
  readonly operators: readonly string[];
}

/** A content type's schema. */
export interface ContentTypeSchemaResponseModel {
  readonly key: string;
  readonly alias: string;
  readonly name: string;
  readonly icon?: string | null;
  readonly isElement: boolean;
  readonly variesByCulture: boolean;
  readonly properties: readonly PropertyDefinitionModel[];
}
