import {
  emptyBrandDocument,
  emptyBusinessDocument,
  type BrandDocument,
  type BusinessDocument,
} from "../../api/content-studio-business-profiles.api.js";

/** What a person fills in: one line, a longer text, short words, sentences, named things, colours or logos. */
export type ProfileFieldKind = "line" | "text" | "words" | "sentences" | "named" | "claims" | "colours" | "logos";

export interface ProfileField {
  /** Where the value is stored, the same path the AI suggestions use. */
  path: string;
  kind: ProfileFieldKind;
  /** Localization keys, all below `contentStudio_`. */
  label: string;
  help: string;
  example?: string;
  /** Second box of a named thing or a claim. */
  detail?: string;
  detailExample?: string;
  /** Longer examples from different kinds of business: "Bakery: …|Law firm: …". */
  examples?: string;
  /** Ready-made answers, separated by "|", for people who do not know what to write. */
  ideas?: string;
}

export interface ProfileGroup {
  title?: string;
  intro?: string;
  fields: ProfileField[];
}

export type ProfileFormStepId = "company" | "offer" | "audience" | "facts" | "brand" | "tone";
export type ProfileStepId = "overview" | ProfileFormStepId | "languages" | "ai" | "knowledge";

export interface ProfileFormStep {
  id: ProfileFormStepId;
  title: string;
  intro: string;
  /** What AI writes without and with the answers of this step. */
  without: string;
  with: string;
  groups: ProfileGroup[];
}

/**
 * The whole business profile, described once: every field has a label, a sentence that says what it is for and an example.
 * The form, the progress and the check of the language file all read this list, so a field cannot appear without its help.
 */
export const PROFILE_STEPS: readonly ProfileFormStep[] = [
  {
    id: "company",
    title: "bpStepCompany",
    intro: "bpStepCompanyIntro",
    without: "bpStepCompanyWithout",
    with: "bpStepCompanyWith",
    groups: [
      {
        fields: [
          { path: "business.company.companyName", kind: "line", label: "biFieldCompanyName", help: "bpCompanyNameHelp", example: "bpCompanyNameExample" },
          { path: "business.company.description", kind: "text", label: "bpDescription", help: "bpDescriptionHelp", example: "bpDescriptionExample", examples: "bpDescriptionMore" },
          { path: "business.company.industry", kind: "line", label: "biFieldIndustry", help: "bpIndustryHelp", example: "bpIndustryExample" },
          { path: "business.company.categories", kind: "words", label: "bpCategories", help: "bpCategoriesHelp", example: "bpCategoriesExample", examples: "bpCategoriesMore" },
        ],
      },
      {
        title: "bpGroupPurpose",
        intro: "bpGroupPurposeIntro",
        fields: [
          { path: "business.company.mission", kind: "text", label: "biFieldMission", help: "bpMissionHelp", example: "bpMissionExample", examples: "bpMissionMore" },
          { path: "business.company.vision", kind: "text", label: "biFieldVision", help: "bpVisionHelp", example: "bpVisionExample", examples: "bpVisionMore" },
        ],
      },
      {
        title: "biFieldContact",
        intro: "bpGroupContactIntro",
        fields: [
          { path: "business.company.contact.email", kind: "line", label: "biFieldEmail", help: "bpEmailHelp", example: "bpEmailExample" },
          { path: "business.company.contact.phone", kind: "line", label: "biFieldPhone", help: "bpPhoneHelp", example: "bpPhoneExample" },
          { path: "business.company.contact.websiteUrl", kind: "line", label: "bpWebsite", help: "bpWebsiteHelp", example: "bpWebsiteExample" },
          { path: "business.company.contact.address", kind: "line", label: "biFieldAddress", help: "bpAddressHelp", example: "bpAddressExample" },
          { path: "business.company.legalName", kind: "line", label: "biFieldLegalName", help: "bpLegalNameHelp", example: "bpLegalNameExample" },
        ],
      },
    ],
  },
  {
    id: "offer",
    title: "bpStepOffer",
    intro: "bpStepOfferIntro",
    without: "bpStepOfferWithout",
    with: "bpStepOfferWith",
    groups: [
      {
        fields: [
          { path: "business.offerings.products", kind: "named", label: "biFieldProducts", help: "bpProductsHelp", example: "bpProductsExample", examples: "bpProductsMore", detail: "bpNamedDetail", detailExample: "bpProductsDetailExample" },
          { path: "business.offerings.services", kind: "named", label: "biFieldServices", help: "bpServicesHelp", example: "bpServicesExample", examples: "bpServicesMore", detail: "bpNamedDetail", detailExample: "bpServicesDetailExample" },
          { path: "business.positioning.differentiators", kind: "sentences", label: "bpDifferent", help: "bpDifferentHelp", example: "bpDifferentExample", examples: "bpDifferentMore" },
          { path: "business.offerings.expertise", kind: "words", label: "biFieldExpertise", help: "bpExpertiseHelp", example: "bpExpertiseExample", examples: "bpExpertiseMore" },
        ],
      },
    ],
  },
  {
    id: "audience",
    title: "bpStepAudience",
    intro: "bpStepAudienceIntro",
    without: "bpStepAudienceWithout",
    with: "bpStepAudienceWith",
    groups: [
      {
        fields: [
          { path: "business.audiences.targetAudiences", kind: "named", label: "bpAudiences", help: "bpAudiencesHelp", example: "bpAudiencesExample", examples: "bpAudiencesMore", detail: "bpAudiencesDetail", detailExample: "bpAudiencesDetailExample" },
          { path: "business.audiences.industriesServed", kind: "words", label: "bpIndustriesServed", help: "bpIndustriesServedHelp", example: "bpIndustriesServedExample", examples: "bpIndustriesServedMore" },
          { path: "business.markets.countries", kind: "words", label: "bpCountries", help: "bpCountriesHelp", example: "bpCountriesExample" },
          { path: "business.markets.regions", kind: "words", label: "bpRegions", help: "bpRegionsHelp", example: "bpRegionsExample", examples: "bpRegionsMore" },
        ],
      },
      {
        title: "bpGroupGoals",
        intro: "bpGroupGoalsIntro",
        fields: [
          { path: "business.positioning.businessObjectives", kind: "sentences", label: "bpBusinessGoals", help: "bpBusinessGoalsHelp", example: "bpBusinessGoalsExample", examples: "bpBusinessGoalsMore" },
          { path: "business.positioning.marketingObjectives", kind: "sentences", label: "bpWebsiteGoals", help: "bpWebsiteGoalsHelp", example: "bpWebsiteGoalsExample", examples: "bpWebsiteGoalsMore" },
        ],
      },
    ],
  },
  {
    id: "facts",
    title: "bpStepFacts",
    intro: "bpStepFactsIntro",
    without: "bpStepFactsWithout",
    with: "bpStepFactsWith",
    groups: [
      {
        fields: [
          { path: "business.claims.verifiedFacts", kind: "claims", label: "bpFacts", help: "bpFactsHelp", example: "bpFactsExample", examples: "bpFactsMore", detail: "bpClaimNote", detailExample: "bpFactsNoteExample" },
          { path: "business.claims.approvedClaims", kind: "claims", label: "bpClaims", help: "bpClaimsHelp", example: "bpClaimsExample", examples: "bpClaimsMore", detail: "bpClaimNote", detailExample: "bpClaimsNoteExample" },
          { path: "business.claims.prohibitedClaims", kind: "claims", label: "bpNeverSay", help: "bpNeverSayHelp", example: "bpNeverSayExample", examples: "bpNeverSayMore", detail: "bpClaimNote", detailExample: "bpNeverSayNoteExample" },
        ],
      },
    ],
  },
  {
    id: "brand",
    title: "bpStepBrand",
    intro: "bpStepBrandIntro",
    without: "bpStepBrandWithout",
    with: "bpStepBrandWith",
    groups: [
      {
        fields: [
          { path: "brand.identity.brandName", kind: "line", label: "biFieldBrandName", help: "bpBrandNameHelp", example: "bpBrandNameExample" },
          { path: "brand.identity.tagline", kind: "line", label: "bpTagline", help: "bpTaglineHelp", example: "bpTaglineExample", examples: "bpTaglineMore" },
        ],
      },
      {
        title: "bpGroupLook",
        intro: "bpGroupLookIntro",
        fields: [
          { path: "brand.identity.logoMediaKeys", kind: "logos", label: "bpLogos", help: "bpLogosHelp" },
          { path: "brand.visual.primaryColors", kind: "colours", label: "biFieldPrimaryColors", help: "bpPrimaryColoursHelp" },
          { path: "brand.visual.secondaryColors", kind: "colours", label: "biFieldSecondaryColors", help: "bpSecondaryColoursHelp" },
          { path: "brand.visual.typographyGuidelines", kind: "text", label: "bpFonts", help: "bpFontsHelp", example: "bpFontsExample", examples: "bpFontsMore" },
        ],
      },
    ],
  },
  {
    id: "tone",
    title: "bpStepTone",
    intro: "bpStepToneIntro",
    without: "bpStepToneWithout",
    with: "bpStepToneWith",
    groups: [
      {
        fields: [
          { path: "brand.voice.toneOfVoice", kind: "line", label: "biFieldTone", help: "bpToneHelp", example: "bpToneExample", examples: "bpToneMore", ideas: "bpToneIdeas" },
          { path: "brand.voice.personality", kind: "words", label: "biFieldVoice", help: "bpPersonalityHelp", example: "bpPersonalityExample", examples: "bpPersonalityMore", ideas: "bpPersonalityIdeas" },
          { path: "brand.voice.writingStyle", kind: "text", label: "biFieldWritingStyle", help: "bpWritingStyleHelp", example: "bpWritingStyleExample", examples: "bpWritingStyleMore" },
        ],
      },
      {
        title: "bpGroupWords",
        intro: "bpGroupWordsIntro",
        fields: [
          { path: "brand.voice.preferredTerminology", kind: "words", label: "bpUseWords", help: "bpUseWordsHelp", example: "bpUseWordsExample", examples: "bpUseWordsMore" },
          { path: "brand.voice.restrictedTerminology", kind: "words", label: "bpAvoidWords", help: "bpAvoidWordsHelp", example: "bpAvoidWordsExample", examples: "bpAvoidWordsMore" },
          { path: "brand.guidelines.callsToAction", kind: "words", label: "bpButtons", help: "bpButtonsHelp", example: "bpButtonsExample", examples: "bpButtonsMore", ideas: "bpButtonsIdeas" },
        ],
      },
      {
        title: "bpGroupRules",
        intro: "bpGroupRulesIntro",
        fields: [
          { path: "brand.guidelines.contentLengthPreferences", kind: "line", label: "bpLength", help: "bpLengthHelp", example: "bpLengthExample", examples: "bpLengthMore", ideas: "bpLengthIdeas" },
          { path: "brand.guidelines.seoGuidelines", kind: "text", label: "bpSeo", help: "bpSeoHelp", example: "bpSeoExample", examples: "bpSeoMore" },
          { path: "brand.guidelines.audienceWritingGuidelines", kind: "named", label: "bpPerAudience", help: "bpPerAudienceHelp", example: "bpPerAudienceExample", examples: "bpPerAudienceMore", detail: "bpPerAudienceDetail", detailExample: "bpPerAudienceDetailExample" },
          { path: "brand.guidelines.exampleApprovedContent", kind: "sentences", label: "bpExamples", help: "bpExamplesHelp", example: "bpExamplesExample", examples: "bpExamplesMore" },
        ],
      },
    ],
  },
];

/** The few answers that make the biggest difference. Everything else is optional. */
export interface ProfileEssential {
  id: string;
  step: ProfileFormStepId | "overview";
  label: string;
  why: string;
  /** One filled path is enough. */
  paths: string[];
}

export const PROFILE_ESSENTIALS: readonly ProfileEssential[] = [
  { id: "name", step: "company", label: "biFieldCompanyName", why: "bpWhyName", paths: ["business.company.companyName"] },
  { id: "description", step: "company", label: "bpDescription", why: "bpWhyDescription", paths: ["business.company.description"] },
  { id: "offer", step: "offer", label: "bpEssentialOffer", why: "bpWhyOffer", paths: ["business.offerings.products", "business.offerings.services"] },
  { id: "audience", step: "audience", label: "bpAudiences", why: "bpWhyAudience", paths: ["business.audiences.targetAudiences"] },
  { id: "brand", step: "brand", label: "biFieldBrandName", why: "bpWhyBrand", paths: ["brand.identity.brandName"] },
  { id: "tone", step: "tone", label: "biFieldTone", why: "bpWhyTone", paths: ["brand.voice.toneOfVoice"] },
];

/** Texts that may differ per language. All other answers count for every language. */
export const LANGUAGE_FIELDS: readonly ProfileField[] = [
  "business.company.companyName",
  "business.company.description",
  "business.company.mission",
  "brand.identity.brandName",
  "brand.identity.tagline",
  "brand.voice.toneOfVoice",
].map((path) => profileField(path)!);

export interface ProfileDocuments {
  business: BusinessDocument;
  brand: BrandDocument;
}

export function profileField(path: string): ProfileField | undefined {
  return PROFILE_STEPS.flatMap((step) => step.groups.flatMap((group) => group.fields)).find((f) => f.path === path);
}

export function stepFields(step: ProfileFormStep): ProfileField[] {
  return step.groups.flatMap((group) => group.fields);
}

export function isEssential(path: string): boolean {
  return PROFILE_ESSENTIALS.some((e) => e.paths.includes(path));
}

export function readValue(documents: Partial<Record<"business" | "brand", unknown>>, path: string): unknown {
  return path
    .split(".")
    .reduce<unknown>((at, key) => (at && typeof at === "object" ? (at as Record<string, unknown>)[key] : undefined), documents);
}

/** A copy with one value changed. The original stays as it is, so "undo" and the check for changes can trust it. */
export function writeValue<T extends object>(documents: T, path: string, value: unknown): T {
  const [key, ...rest] = path.split(".");
  const current = (documents as Record<string, unknown>)[key];
  const next = rest.length ? writeValue((current as object | null | undefined) ?? {}, rest.join("."), value) : value;
  return { ...documents, [key]: next };
}

export function isFilled(value: unknown): boolean {
  if (typeof value === "string") return value.trim().length > 0;
  if (Array.isArray(value)) return value.some(isFilled);
  if (value && typeof value === "object") {
    const { name, text } = value as { name?: unknown; text?: unknown };
    return isFilled(name ?? text);
  }
  return false;
}

/** Removes empty rows and spaces around texts, so a row that was added but not used is never stored or sent to AI. */
export function tidyValue(value: unknown): unknown {
  if (typeof value === "string") return value.trim() || null;
  if (Array.isArray(value)) return value.filter(isFilled).map((entry) => (typeof entry === "string" ? entry.trim() : tidyRow(entry)));
  return value;
}

function tidyRow(row: unknown): unknown {
  if (!row || typeof row !== "object") return row;
  return Object.fromEntries(Object.entries(row).map(([key, value]) => [key, typeof value === "string" ? value.trim() || null : value]));
}

export function tidyDocuments(documents: ProfileDocuments): ProfileDocuments {
  let next = documents;
  for (const step of PROFILE_STEPS) {
    for (const field of stepFields(step)) {
      const value = readValue(next, field.path);
      if (value !== undefined) next = writeValue(next, field.path, tidyValue(value));
    }
  }
  return next;
}

/** Compares what would be stored; an empty row or a missing list is not a change. */
export function changedDocuments(before: ProfileDocuments, now: ProfileDocuments): Set<"business" | "brand"> {
  const changed = new Set<"business" | "brand">();
  for (const step of PROFILE_STEPS) {
    for (const { path } of stepFields(step)) {
      const document = path.split(".")[0] as "business" | "brand";
      if (!changed.has(document) && comparable(readValue(before, path)) !== comparable(readValue(now, path))) changed.add(document);
    }
  }
  return changed;
}

function comparable(value: unknown): string {
  const tidy = tidyValue(value);
  if (!isFilled(tidy)) return "";
  return JSON.stringify(tidy, (_key, entry: unknown) =>
    entry && typeof entry === "object" && !Array.isArray(entry)
      ? Object.fromEntries(Object.entries(entry).filter(([, v]) => v !== null && v !== undefined).sort(([a], [b]) => a.localeCompare(b)))
      : entry,
  );
}

export function filledCount(documents: ProfileDocuments, step: ProfileFormStep): { filled: number; total: number } {
  const fields = stepFields(step);
  return { filled: fields.filter((f) => isFilled(readValue(documents, f.path))).length, total: fields.length };
}

export function essentialsState(documents: ProfileDocuments): { essential: ProfileEssential; done: boolean }[] {
  return PROFILE_ESSENTIALS.map((essential) => ({
    essential,
    done: essential.paths.some((path) => isFilled(readValue(documents, path))),
  }));
}

/** Several words at once: "bread, pastries" or a pasted list become separate entries, without doubles. */
export function addWords(current: readonly string[], typed: string): string[] {
  const next = [...current];
  for (const word of typed.split(/[,;\n]/).map((w) => w.trim()).filter(Boolean)) {
    if (!next.some((w) => w.toLocaleLowerCase() === word.toLocaleLowerCase())) next.push(word);
  }
  return next;
}

/** "#0a5" and "0A5" and "#00AA55" all become the six-digit form a colour box understands. */
export function normaliseColour(typed: string): string | undefined {
  const hex = typed.trim().replace(/^#/, "").toLowerCase();
  if (/^[0-9a-f]{6}$/.test(hex)) return `#${hex}`;
  if (/^[0-9a-f]{3}$/.test(hex)) return `#${[...hex].map((c) => c + c).join("")}`;
  return undefined;
}

/** Every field that has its own text in a language version, also ones that only the AI suggestions can add. */
export function ownLanguageFields(version: { business?: BusinessDocument | null; brand?: BrandDocument | null }): ProfileField[] {
  return PROFILE_STEPS.flatMap(stepFields).filter((field) => isFilled(readValue(version, field.path)));
}

/** What is stored for a language after some texts changed, or nothing when the language follows the profile again. */
export function languageDocuments(
  version: { business?: BusinessDocument | null; brand?: BrandDocument | null } | undefined,
  values: Record<string, unknown>,
): { business: BusinessDocument | null; brand: BrandDocument | null } | undefined {
  let next: { business: BusinessDocument; brand: BrandDocument } = { business: version?.business ?? {}, brand: version?.brand ?? {} };
  for (const [path, value] of Object.entries(values)) next = writeValue(next, path, tidyValue(value));
  const own = ownLanguageFields(next);
  if (!own.length) return undefined;
  return {
    business: own.some((f) => f.path.startsWith("business.")) ? next.business : null,
    brand: own.some((f) => f.path.startsWith("brand.")) ? next.brand : null,
  };
}

/** A new profile already knows the name, so nobody has to type it three times. */
export function startingDocuments(name: string): ProfileDocuments {
  return {
    business: writeValue(emptyBusinessDocument(), "company.companyName", name),
    brand: writeValue(emptyBrandDocument(), "identity.brandName", name),
  };
}
