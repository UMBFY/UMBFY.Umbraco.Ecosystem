/** Localization term keys for known Content Mapping / semantic role ids. */
const ROLE_TERM_KEYS: Record<string, string> = {
  pageHeading: "contentStudio_rolePageHeading",
  supportingHeading: "contentStudio_roleSupportingHeading",
  mainContent: "contentStudio_roleMainContent",
  seoTitle: "contentStudio_roleSeoTitle",
  seoDescription: "contentStudio_roleSeoDescription",
  canonicalUrl: "contentStudio_roleCanonicalUrl",
  robots: "contentStudio_roleRobots",
  socialImage: "contentStudio_roleSocialImage",
  socialTitle: "contentStudio_roleSocialTitle",
  socialDescription: "contentStudio_roleSocialDescription",
  imageAltText: "contentStudio_roleImageAltText",
  ctaText: "contentStudio_roleCtaText",
  ctaDestination: "contentStudio_roleCtaDestination",
  componentPurpose: "contentStudio_roleComponentPurpose",
};

export function semanticRoleTermKey(role: string | null | undefined): string | undefined {
  const key = (role ?? "").trim();
  return key ? ROLE_TERM_KEYS[key] : undefined;
}

/** Human-readable role label; falls back to the raw role id when unknown. */
export function semanticRoleLabel(
  localizeTerm: (key: string) => string,
  role: string | null | undefined,
): string {
  const raw = (role ?? "").trim();
  if (!raw) return "—";
  const termKey = ROLE_TERM_KEYS[raw];
  return termKey ? localizeTerm(termKey) : raw;
}
