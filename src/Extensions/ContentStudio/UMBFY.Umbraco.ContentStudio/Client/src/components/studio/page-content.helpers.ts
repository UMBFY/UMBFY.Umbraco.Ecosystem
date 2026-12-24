import type { PageContentGapKind, PageContentSection } from "../../api/content-studio-page-content.api.js";

export const PAGE_CONTENT_GAP_TERMS: Record<PageContentGapKind, string> = {
  image: "contentStudio_pageContentGapImage",
  link: "contentStudio_pageContentGapLink",
  "content-reference": "contentStudio_pageContentGapReference",
  "custom-editor": "contentStudio_pageContentGapEditor",
  value: "contentStudio_pageContentGapValue",
};

/** The sections that will be on the page: not failed, not unticked, and inside a section that is itself included. */
export function includedSections(sections: PageContentSection[], excluded: ReadonlySet<string>): PageContentSection[] {
  const byId = new Map(sections.map((s) => [s.sectionId, s]));
  const included = (section: PageContentSection | undefined, depth = 0): boolean => {
    if (!section || section.state === "failed" || excluded.has(section.sectionId) || depth > sections.length) return false;
    return !section.parentSectionId || included(byId.get(section.parentSectionId), depth + 1);
  };
  return sections.filter((s) => included(s));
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
