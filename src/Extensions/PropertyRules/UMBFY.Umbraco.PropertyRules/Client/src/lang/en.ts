/**
 * English UI text.
 *
 * Every user-facing string in this package lives here or in `ar.ts`; none is inlined in a
 * component. `ar.completeness.test.ts` fails if a key exists here and not there, so a new
 * string cannot ship untranslated.
 */

export default {
  umbfyPropertyRules: {
    // Generic
    name: "Property Rules",
    description:
      "Show, hide, disable or conditionally require properties, based on the value of other properties. No code.",

    // Property picker
    properties: "Properties",
    searchProperties: "Search properties",
    searchPropertiesPlaceholder: "Name, alias or editor",
    noPropertiesMatch: "No property matches your search.",
    selectedCount: "%0% selected",
    selected: "Selected",
    ungrouped: "Other properties",
    mandatory: "Mandatory",
    mandatoryOnContentType: "This property is Mandatory on the content type itself.",
    variesByCulture: "Varies by culture",
    variesByCultureHint: "This property holds a separate value per language.",
    inherited: "Inherited",
    inheritedHint: "This property comes from a composition.",
    operatorNotSupportedHere:
      "This property's editor does not support the comparison this rule needs.",

    // Conditional validation, shown to content editors
    conditionalRequired: "This field is required by a property rule.",
  },
} as const;
