// Signing in to the backoffice once per worker, and calling the Management API with the token the
// backoffice itself obtained. No arbitrary waits: every step waits on the condition it asserts.
import { expect } from "@playwright/test";

export const backofficeOrigin = () => process.env.UMBFY_QA_BACKOFFICE ?? "https://localhost:44372";

export const credentials = () => {
  const user = process.env.UMBFY_BO_USER;
  const password = process.env.UMBFY_BO_PASSWORD;
  if (!user || !password) {
    throw new Error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD (an administrator) before running the QA suites.");
  }

  return { user, password };
};

/**
 * Signs in and returns a caller for the Management API. The token is read from the backoffice's own
 * requests, so the suites never mint one of their own and never hold a password beyond the sign-in form.
 */
export async function signIn(page) {
  const origin = backofficeOrigin();
  const { user, password } = credentials();
  let authorization = "";
  page.on("request", (request) => {
    const header = request.headers().authorization;
    if (header && request.url().includes("/management/api/")) {
      authorization = header;
    }
  });

  await page.goto(`${origin}/umbraco/login`, { waitUntil: "domcontentloaded" });
  await page.locator("#username-input input, input[name=username], input[type=email]").first().fill(user);
  await page.locator("#password-input input, input[name=password], input[type=password]").first().fill(password);
  await page.keyboard.press("Enter");
  await page.waitForURL(/\/umbraco\/section\//, { timeout: 60_000 });
  await expect.poll(() => authorization, { timeout: 60_000, message: "no Management API token was issued" })
    .not.toBe("");

  const api = async (path, { method = "GET", data } = {}) => {
    const response = await page.request.fetch(`${origin}/umbraco/management/api/v1/${path}`, {
      method,
      headers: { authorization, "content-type": "application/json" },
      data,
      timeout: 600_000,
    });
    const text = await response.text();
    let body;
    try {
      body = text ? JSON.parse(text) : null;
    } catch {
      body = text;
    }

    return { status: response.status(), ok: response.ok(), body };
  };

  return { api, origin };
}

/** The website the front-end suites run against, and the Starter Kit nodes under it. */
export async function siteUnderTest(api) {
  const status = await api("umbfy/starter-kit/getting-started");
  const site = status.body?.websites?.[0];
  if (!site) {
    throw new Error("No Starter Kit website exists on this host; the run's setup project creates one.");
  }

  return site;
}

/**
 * The website the whole run works on, created if the host has none. A clean CI host starts with an empty
 * content tree, so the pipeline provisions its own fixture rather than depending on one being there.
 */
export async function ensureSiteUnderTest(api) {
  const status = await api("umbfy/starter-kit/getting-started");
  const existing = status.body?.websites?.[0];
  if (existing) return existing;

  const catalog = await api("umbfy/starter-kit/starter-sites");
  const kit = catalog.body?.kits?.[0] ?? catalog.body?.items?.[0];
  const theme = kit?.themes?.[0] ?? catalog.body?.themes?.[0];
  if (!kit) throw new Error("the host offers no starter site to create");

  const created = await api("umbfy/starter-kit/starter-sites", {
    method: "POST",
    data: {
      kitId: kit.id ?? kit.kitId,
      themeId: theme?.id ?? theme ?? "",
      siteName: "QA Pipeline",
      includeComponentShowcase: true,
    },
  });
  if (!created.ok || created.body?.success === false) {
    throw new Error(`creating the QA website failed: ${created.status} ${JSON.stringify(created.body)}`);
  }

  return await siteUnderTest(api);
}

/**
 * Every page of the Component Showcase, by the name the backoffice shows, with the URL Umbraco itself
 * publishes for it. Slugging a name here would only test the slug rule: Umbraco writes "+" as "plus",
 * folds accents, and resolves collisions, so the site is asked instead.
 */
export async function showcaseUrls(api, homeKey) {
  const children = async (id) => {
    const response = await api(`tree/document/children?parentId=${id}&skip=0&take=200`);
    return response.ok ? (response.body.items ?? []) : [];
  };
  const nameOf = (node) => node.variants?.[0]?.name ?? node.name ?? "";

  const roots = await children(homeKey);
  const showcase = roots.find((node) => nameOf(node) === "Component Showcase");
  if (!showcase) return new Map();

  const pages = [];
  for (const category of await children(showcase.id)) {
    for (const leaf of await children(category.id)) pages.push(leaf);
  }

  const urls = new Map();
  for (const page of pages) {
    const response = await api(`document/urls?id=${page.id}`);
    const url = response.body?.[0]?.urlInfos?.find((u) => !u.isExternal)?.url;
    if (url) urls.set(nameOf(page).toLowerCase(), new URL(url).pathname);
  }

  return urls;
}
