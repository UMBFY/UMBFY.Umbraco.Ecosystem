// Front-end helpers shared by the suites: the pages the showcase installs, and the checks that are the
// same wherever they are made.
export const SHOWCASE = "/component-showcase/";
export const DESIGN = "/component-showcase/design-system/";

export const DESIGN_PAGES = [
  "colours-and-schemes",
  "typography",
  "buttons",
  "sections-and-spacing",
  "backgrounds-and-motion",
  "intro-and-outro",
];

/** A page is sound when it answered, rendered Starter Kit markup and logged nothing to the console. */
export async function open(page, path) {
  const errors = [];
  const onConsole = (message) => {
    if (message.type() === "error" && !/favicon/i.test(message.text())) errors.push(message.text().slice(0, 200));
  };
  const onError = (error) => errors.push(String(error).slice(0, 200));
  // Leaving a page cancels what it was still loading, and some browsers log that as an error. Leave the previous
  // page (often the backoffice, right after signing in) before listening, so its errors are not counted as this one's.
  if (page.url() !== "about:blank") await page.goto("about:blank");
  page.on("console", onConsole);
  page.on("pageerror", onError);
  const response = await page.goto(path, { waitUntil: "load" });
  await page.waitForLoadState("networkidle");
  page.off("console", onConsole);
  page.off("pageerror", onError);
  return { status: response?.status() ?? 0, errors };
}

/** Slugs the showcase gives a component page, so a suite can find it without keeping a list. */
export const componentSlug = (componentId) =>
  "showcase-" + String(componentId).replace(/^umbfy\.component\./, "").replace(/[^a-z0-9]+/gi, "-").toLowerCase();

export const slugify = (name) =>
  String(name).toLowerCase().replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "");

/** The site under test, as the suites address it. */
export const siteOrigin = () => process.env.UMBFY_QA_SITE ?? "https://qa-blank.test:44372";
