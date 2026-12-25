import type { BusinessClaimItem, NamedBusinessItem } from "../../api/content-studio-business-profiles.api.js";
import {
  essentialsState,
  isFilled,
  PROFILE_STEPS,
  readValue,
  stepFields,
  type ProfileDocuments,
  type ProfileFormStep,
  type ProfileFormStepId,
} from "./business-profile-steps.js";

/** `error` must be repaired before saving, `missing` makes AI texts weaker, `advice` is worth a look. */
export type ProfileProblemLevel = "error" | "missing" | "advice";

export interface ProfileProblem {
  step: ProfileFormStepId;
  path: string;
  level: ProfileProblemLevel;
  /** Localization key below `contentStudio_`, with its values. */
  text: string;
  values?: (string | number)[];
}

/** `problem` has an error, `todo` misses an important answer, `optional` is empty and may stay empty. */
export type ProfileStepStatus = "done" | "todo" | "problem" | "optional";

/** AI gets this many products, services or customer groups, and this many example texts (ContextIntelligenceDocumentText). */
const USED_ROWS = 12;
const USED_EXAMPLES = 3;
const SHORT_DESCRIPTION = 40;

const EMAIL = /^[^\s@,;]+@[^\s@,;]+\.[^\s@,;.]{2,}$/;
const PHONE = /^\+?[\d\s()./-]+$/;

export function isWebAddress(typed: string): boolean {
  const text = typed.trim();
  if (/\s/.test(text)) return false;
  try {
    const url = new URL(/^[a-z][a-z0-9+.-]*:/i.test(text) && !/^[^/]+:\d/.test(text) ? text : `https://${text}`);
    return /^https?:$/.test(url.protocol) && /^[^.]+(\.[^.]+)+$/.test(url.hostname);
  } catch {
    return false;
  }
}

/** Everything the form has to say about the answers, in the order of the steps. */
export function checkProfile(documents: ProfileDocuments): ProfileProblem[] {
  const missing = essentialsState(documents).filter((e) => !e.done);
  return PROFILE_STEPS.flatMap((step) =>
    stepFields(step).flatMap((field) => {
      const essential = missing.find((m) => m.essential.paths[0] === field.path)?.essential;
      const found = checkAnswer(documents, field.path, readValue(documents, field.path));
      const all: Omit<ProfileProblem, "step" | "path">[] = essential
        ? [...found, { level: "missing", text: `${essential.why}Missing` }]
        : found;
      return all.map((problem) => ({ step: step.id, path: field.path, ...problem }));
    }),
  );
}

function checkAnswer(documents: ProfileDocuments, path: string, value: unknown): Omit<ProfileProblem, "step" | "path">[] {
  if (Array.isArray(value)) {
    // A row without a name is not stored, so what stands in its second box would disappear without a word.
    const lost = value.some((row: NamedBusinessItem & BusinessClaimItem) => !isFilled(row) && (isFilled(row?.description) || isFilled(row?.notes)));
    if (lost) return [{ level: "error", text: "bpCheckRow" }];
  }
  if (!isFilled(value)) return [];
  switch (path) {
    case "business.company.contact.email":
      return EMAIL.test(String(value).trim()) ? [] : [{ level: "error", text: "bpCheckEmail" }];
    case "business.company.contact.websiteUrl":
      return isWebAddress(String(value)) ? [] : [{ level: "error", text: "bpCheckWebsite" }];
    case "business.company.contact.phone":
      return PHONE.test(String(value).trim()) && String(value).replace(/\D/g, "").length >= 5 ? [] : [{ level: "error", text: "bpCheckPhone" }];
    case "business.company.description":
      return String(value).trim().length < SHORT_DESCRIPTION ? [{ level: "advice", text: "bpCheckShort" }] : [];
    case "business.offerings.products":
    case "business.offerings.services":
    case "business.audiences.targetAudiences":
      return filledRows(value) > USED_ROWS ? [{ level: "advice", text: "bpCheckRows", values: [USED_ROWS] }] : [];
    case "brand.guidelines.exampleApprovedContent":
      return filledRows(value) > USED_EXAMPLES ? [{ level: "advice", text: "bpCheckRows", values: [USED_EXAMPLES] }] : [];
    case "brand.voice.restrictedTerminology":
      return contradiction(value, readValue(documents, "brand.voice.preferredTerminology"), "bpCheckWords");
    case "business.claims.prohibitedClaims":
      return contradiction(
        value,
        [
          ...list(readValue(documents, "business.claims.approvedClaims")),
          ...list(readValue(documents, "business.claims.verifiedFacts")),
        ],
        "bpCheckClaims",
      );
    default:
      return [];
  }
}

function list(value: unknown): unknown[] {
  return Array.isArray(value) ? value : [];
}

function filledRows(value: unknown): number {
  return list(value).filter(isFilled).length;
}

function words(value: unknown): string[] {
  return list(value)
    .map((entry) => (typeof entry === "string" ? entry : ((entry as BusinessClaimItem | null)?.text ?? "")).trim())
    .filter(Boolean);
}

function contradiction(value: unknown, other: unknown, text: string): Omit<ProfileProblem, "step" | "path">[] {
  const allowed = new Set(words(other).map((w) => w.toLocaleLowerCase()));
  const both = words(value).find((w) => allowed.has(w.toLocaleLowerCase()));
  return both ? [{ level: "error", text, values: [both] }] : [];
}

export function stepStatus(step: ProfileFormStep, documents: ProfileDocuments, problems: readonly ProfileProblem[]): ProfileStepStatus {
  const own = problems.filter((p) => p.step === step.id);
  if (own.some((p) => p.level === "error")) return "problem";
  if (own.some((p) => p.level === "missing")) return "todo";
  return stepFields(step).some((f) => isFilled(readValue(documents, f.path))) ? "done" : "optional";
}
