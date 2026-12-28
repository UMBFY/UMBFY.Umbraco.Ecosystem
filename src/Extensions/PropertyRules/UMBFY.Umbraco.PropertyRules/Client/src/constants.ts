/** Shared literals. Kept in one place so the C# and TypeScript sides cannot drift apart. */

/** App_Plugins folder this package is served from. Mirrors `PropertyRulesConstants.AppPluginsFolder`. */
export const UMBFY_PROPERTY_RULES_PLUGIN_ALIAS = "UMBFY.PropertyRules";

/** Management API route prefix. Mirrors `PropertyRulesConstants.ApiRoutePrefix`. */
export const UMBFY_PROPERTY_RULES_API_PREFIX = "umbfy/property-rules";

/** Extension alias prefix, so every manifest this package registers is identifiable. */
export const UMBFY_PROPERTY_RULES_EXTENSION_PREFIX = "Umbfy.PropertyRules";

/**
 * Prefix for every guard rule and validation message this package owns.
 *
 * Guard managers are shared with Umbraco core and with other packages, so rules are only
 * ever added and removed by a unique that starts with this prefix. Nothing here calls
 * `clearRules()`: that would discard core's own rules, including the document
 * property-value user permissions.
 */
export const UMBFY_PROPERTY_RULES_GUARD_PREFIX = "umbfyPropertyRules";

/**
 * Validation message type for the conditional requirements this package raises. A custom
 * type keeps them separable from Umbraco's own `client` and `server` messages, so clearing
 * ours never clears theirs.
 */
export const UMBFY_PROPERTY_RULES_VALIDATION_TYPE = "umbfyPropertyRules";

/** Localization key namespace. */
export const UMBFY_PROPERTY_RULES_LOCALIZATION_AREA = "umbfyPropertyRules";
