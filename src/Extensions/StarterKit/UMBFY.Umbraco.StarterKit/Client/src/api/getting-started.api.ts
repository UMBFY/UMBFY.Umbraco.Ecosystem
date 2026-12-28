import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

/** One item of a website's setup checklist (SK v1 #267). */
export interface GettingStartedStep {
  id: string;
  title: string;
  description: string;
  done: boolean;
  optional: boolean;
  hint?: string | null;
  actionLabel: string;
  /** `starter-sites` (the Starter Sites dashboard) or `document` (`targetKey`). */
  target: "starter-sites" | "document";
  targetKey?: string | null;
}

export interface GettingStartedWebsite {
  homeKey: string;
  name: string;
  completed: number;
  required: number;
  isComplete: boolean;
  steps: GettingStartedStep[];
}

export interface GettingStartedStatus {
  canCreateSites: boolean;
  websites: GettingStartedWebsite[];
  /** Set when there is no website yet. */
  createWebsite?: GettingStartedStep | null;
}

export const fetchGettingStarted = (getConfig: StarterKitAuthConfigProvider, signal?: AbortSignal) =>
  starterKitFetch<GettingStartedStatus>(getConfig, "getting-started", { signal });

/** Backoffice path a step's action opens (relative to the backoffice base URL). */
export function stepHref(step: GettingStartedStep): string | undefined {
  if (step.target === "starter-sites") return "section/content/dashboard/starter-sites";
  return step.targetKey ? `section/content/workspace/document/edit/${encodeURIComponent(step.targetKey)}` : undefined;
}

/** The step to work on next: the first required step not done, then the first optional one. */
export function nextStep(site: GettingStartedWebsite): GettingStartedStep | undefined {
  return site.steps.find((s) => !s.done && !s.optional) ?? site.steps.find((s) => !s.done);
}

/** "3 of 6 steps done" for screen readers and the progress label. */
export function progressLabel(site: GettingStartedWebsite): string {
  return site.isComplete ? "Ready: every step is done" : `${site.completed} of ${site.required} steps done`;
}

/** Percentage (0–100) of the required steps that are done. */
export function progressPercent(site: GettingStartedWebsite): number {
  return site.required === 0 ? 100 : Math.round((site.completed / site.required) * 100);
}

/** A topic of the Help guide: short, practical, and pointing at where in the backoffice to do it. */
export interface HelpTopic {
  id: string;
  title: string;
  summary: string;
  points: string[];
}

/**
 * The Help guide shown under Getting Started. Kept in the package (no external links), so it works offline and in
 * every installation; the full manuals live in the package documentation.
 */
export const HELP_TOPICS: readonly HelpTopic[] = [
  {
    id: "pages",
    title: "Build pages with blocks",
    summary: "Every page is a stack of blocks (Hero, Text Section, Feature Grid, Call to Action…).",
    points: [
      "Open a page, choose Add block and pick one from the groups; drag blocks to reorder them.",
      "Each block has Content (what it says) and Settings (style, colours, spacing, width).",
      "Settings › Style shows the other designs of a block; try one and preview the page.",
      "Save and preview; Publish makes the change visible to visitors.",
    ],
  },
  {
    id: "look",
    title: "Change the look",
    summary: "A theme sets colours, fonts, buttons, spacing and effects for the whole website.",
    points: [
      "Site Settings › Design › Theme picks the theme; a page can use another one on its Layout tab.",
      "Designs (under the website's settings) holds the themes; open one and edit its tabs: General, Colours, Fonts, Headings, Spaces, Buttons, Sections, Effects.",
      "Based on fills every tab from a ready-made design, which you then adjust; Stored design on Advanced is what the tabs compile to and is read-only.",
      "Changes reach visitors when you save and publish the theme.",
    ],
  },
  {
    id: "styles",
    title: "Reusable section and button styles",
    summary: "Name a band or a button once on the theme and use it on any block, instead of styling each block by hand.",
    points: [
      "Theme › Sections holds the section styles: colours, padding, frame, corners, shadow and text alignment. Leave a field empty to follow the Base Content Section.",
      "Theme › Buttons holds the button styles: kind, colours, corners, padding, label case and weight. Leave a field empty to follow the Base Button; hover and focus come from the colours.",
      "A block picks a style with Design › Section style, and stores only its name — change the style on the theme and every block using it follows.",
      "Renaming or reordering a style never changes the pages already using it.",
    ],
  },
  {
    id: "spacing",
    title: "Spacing across the website",
    summary: "Every space is a multiple of one step, so the whole website loosens or tightens together.",
    points: [
      "Theme › Spaces sets the step in pixels, then section padding, container gutters, card padding, grid gap and vertical rhythm.",
      "Choosing None is a decision — no space at all. Leaving a setting empty means follow the theme's own default.",
      "Section padding on mobile reduces the bands on phones without touching the desktop layout.",
      "A block can still override its own padding on its Design tab.",
    ],
  },
  {
    id: "navigation",
    title: "Menus, header and footer",
    summary: "Navigation holds the website's menus, headers and footers; Site Settings picks which ones every page uses.",
    points: [
      "Edit the main menu in Navigation; menu items can have sub-items and a mega menu.",
      "The Website Header (Site Settings › Header & Menu) and Website Footer (Site Settings › Footer) apply to every page; a page can pick its own.",
      "Header and Footer nodes are built from rows of blocks; use Start from this style for a quick start.",
    ],
  },
  {
    id: "forms",
    title: "Forms and enquiries",
    summary: "Contact Form and Newsletter Signup blocks collect enquiries and sign-ups.",
    points: [
      "Enquiries are saved and listed under UMBFY › Starter Kit › Form submissions (administrators can export them as CSV).",
      "Set the recipient in Site Settings › Website › Form Notification Email; Umbraco's SMTP settings must be configured to send mail.",
      "Newsletter providers are configured in Site Settings › Marketing.",
    ],
  },
  {
    id: "seo",
    title: "Search engines and sharing",
    summary: "Each page has an SEO tab; the website has a sitemap and structured data built in.",
    points: [
      "Set the page title, description and share image on the page's SEO tab.",
      "/sitemap.xml lists the published pages; hide a page with Hide From XML Sitemap.",
      "Structured data (organisation, breadcrumbs, articles) is added automatically and can be turned off in Site Settings › Website.",
    ],
  },
  {
    id: "sites",
    title: "Several websites and domains",
    summary: "One installation can host several websites, each with its own settings, menus and themes.",
    points: [
      "Create another website, or clone one, in Content › Starter Sites.",
      "Set each website's domain in its Site Settings › Domains (and Culture and Hostnames on Home).",
      "Starter Sites can create an editor group limited to one website.",
    ],
  },
  {
    id: "upgrades",
    title: "Upgrades and installation status",
    summary: "Package upgrades add what the new version needs without changing your pages.",
    points: [
      "UMBFY › Starter Kit › Installation shows whether the content structure matches the installed package.",
      "Administrators can run the upgrade there; it also runs automatically on start.",
      "Take a database backup before upgrading a live website.",
    ],
  },
];
