import type {
  GeneratedPicture,
  PageContentGap,
  PageContentGapKind,
  PageContentLinkChoice,
  PageContentPictureChoice,
  PageContentSection,
  PageLinkSlot,
  PagePictureSlot,
  PageQualityFinding,
  PageQualityRule,
} from "../../api/content-studio-page-content.api.js";

export const PAGE_CONTENT_GAP_TERMS: Record<PageContentGapKind, string> = {
  image: "contentStudio_pageContentGapImage",
  link: "contentStudio_pageContentGapLink",
  "content-reference": "contentStudio_pageContentGapReference",
  "custom-editor": "contentStudio_pageContentGapEditor",
  value: "contentStudio_pageContentGapValue",
};

export const PAGE_QUALITY_TERMS: Record<PageQualityRule, string> = {
  "page-fields-not-mapped": "contentStudio_pageQualityFieldsNotMapped",
  "page-heading-missing": "contentStudio_pageQualityHeadingMissing",
  "seo-title-missing": "contentStudio_pageQualitySeoTitleMissing",
  "seo-title-length": "contentStudio_pageQualitySeoTitleLength",
  "seo-description-missing": "contentStudio_pageQualitySeoDescriptionMissing",
  "seo-description-length": "contentStudio_pageQualitySeoDescriptionLength",
  "intro-missing": "contentStudio_pageQualityIntroMissing",
  "heading-order": "contentStudio_pageQualityHeadingOrder",
  "long-paragraph": "contentStudio_pageQualityLongParagraph",
  "repeated-text": "contentStudio_pageQualityRepeatedText",
  "repeated-phrase": "contentStudio_pageQualityRepeatedPhrase",
  "placeholder-text": "contentStudio_pageQualityPlaceholder",
  "unverified-fact": "contentStudio_pageQualityUnverified",
  "no-link": "contentStudio_pageQualityNoLink",
  "number-changed": "contentStudio_pageQualityNumberChanged",
  "name-changed": "contentStudio_pageQualityNameChanged",
};

/** Findings for one section, or for the whole page when no id is given. Warnings come first. */
export function findingsFor(findings: PageQualityFinding[], sectionId?: string): PageQualityFinding[] {
  return findings
    .filter((f) => (f.sectionId ?? undefined) === sectionId)
    .sort((a, b) => Number(b.severity === "warning") - Number(a.severity === "warning"));
}

/** The sections that will be on the page: not failed, not unticked, and inside a section that is itself included. */
export function includedSections(sections: PageContentSection[], excluded: ReadonlySet<string>): PageContentSection[] {
  const byId = new Map(sections.map((s) => [s.sectionId, s]));
  const included = (section: PageContentSection | undefined, depth = 0): boolean => {
    if (!section || section.state === "failed" || excluded.has(section.sectionId) || depth > sections.length) return false;
    return !section.parentSectionId || included(byId.get(section.parentSectionId), depth + 1);
  };
  return sections.filter((s) => included(s));
}

export interface PictureChoice {
  mediaKey: string;
  altText: string;
}

/** Exactly one of `documentKey` and `url` is filled. */
export interface LinkChoice {
  documentKey: string;
  url: string;
  text: string;
}

export const pictureId = (slot: { sectionId: string; slot: string }): string => `${slot.sectionId}/${slot.slot}`;

/** The field's name, with a number when it belongs to an item in a list: "Icon (2)". */
export function slotName(slot: { slot: string; name: string }): string {
  const item = /\[(\d+)\]/.exec(slot.slot);
  return item ? `${slot.name} (${Number(item[1]) + 1})` : slot.name;
}

/** The unapproved pictures made for one place. */
export const generatedFor = (slot: { sectionId: string; slot: string }, pictures: GeneratedPicture[]): GeneratedPicture[] =>
  pictures.filter((p) => pictureId(p) === pictureId(slot));

/** The choices for places that still exist: a rewritten list can have fewer items than before. */
export function chosenPictures(
  slots: PagePictureSlot[],
  choices: ReadonlyMap<string, PictureChoice>,
): PageContentPictureChoice[] {
  return slots.flatMap((s) => {
    const choice = choices.get(pictureId(s));
    return choice ? [{ sectionId: s.sectionId, slot: s.slot, ...choice }] : [];
  });
}

/** The links for places that still exist. */
export function chosenLinks(slots: PageLinkSlot[], choices: ReadonlyMap<string, LinkChoice>): PageContentLinkChoice[] {
  return slots.flatMap((s) => {
    const choice = choices.get(pictureId(s));
    return choice
      ? [{ sectionId: s.sectionId, slot: s.slot, documentKey: choice.documentKey || null, url: choice.url || null, text: choice.text }]
      : [];
  });
}

/** What is left for the editor after the page exists. A picture or link that can be filled here has its own control. */
export function gapsWithoutControl(
  section: PageContentSection,
  pictures: PagePictureSlot[],
  links: PageLinkSlot[] = [],
): PageContentGap[] {
  const aliases = (slots: { sectionId: string; slot: string }[]) =>
    new Set(slots.filter((s) => s.sectionId === section.sectionId).map((s) => s.slot.replace(/\[\d+\]/, "")));
  const filled = { image: aliases(pictures), link: aliases(links) };
  return section.gaps.filter((g) => !filled[g.kind === "image" ? "image" : "link"].has(g.propertyAlias));
}

/** Shows generated rich text as plain text. The markup is parsed in an inert document and never added to the page. */
export function plainText(kind: string, value: string): string {
  if (kind !== "richText") return value;
  const body = new DOMParser().parseFromString(value, "text/html").body;
  body.querySelectorAll("br").forEach((br) => br.replaceWith("\n"));
  body.querySelectorAll("li").forEach((item) => item.prepend("• "));
  body.querySelectorAll("p,h1,h2,h3,h4,li").forEach((block) => block.append("\n"));
  return (body.textContent ?? "").replace(/\n{2,}/g, "\n").trim();
}
