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

const isSignIn = (request) => request.method() === "POST" && new URL(request.url()).pathname.endsWith("/login");

/**
 * Signs in and returns a caller for the Management API. The token is read from the backoffice's own
 * requests, so the suites never mint one of their own and never hold a password beyond the sign-in form.
 */
export async function signIn(page, { timeout = 90_000 } = {}) {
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
  const name = page.locator("#username-input input, input[name=username], input[type=email]").first();
  const secret = page.locator("#password-input input, input[name=password], input[type=password]").first();
  const signedIn = /\/umbraco\/section\//;
  let authenticated = false;
  try {
    // Umbraco's login element can initialise after the fields were filled and clear them, and it listens for
    // Enter only once it has found the form, so an early Enter is lost. Every attempt therefore fills both
    // fields again (an emptied password only ever showed "Please fill in a password" until the 60 s ran out),
    // submits, and counts only once the backoffice has opened, so a submission the form swallowed is retried.
    await expect(async () => {
      if (signedIn.test(page.url())) return;
      if ((await name.inputValue({ timeout: 2_000 })) !== user) await name.fill(user, { timeout: 2_000 });
      if ((await secret.inputValue({ timeout: 2_000 })) !== password) await secret.fill(password, { timeout: 2_000 });
      const sent = page.waitForRequest(isSignIn, { timeout: 2_000 });
      await Promise.all([sent, secret.press("Enter", { timeout: 2_000 })]);
      await page.waitForURL(signedIn, { timeout: 20_000, waitUntil: "domcontentloaded" });
    }).toPass({ timeout });

    // An outgoing POST does not mean Umbraco has finished processing the form; wait for the authenticated
    // section's own Management API traffic, not ancillary asset loads.
    await expect.poll(() => authorization, { timeout: 60_000, message: "no Management API token was issued" })
      .not.toBe("");
    authenticated = true;
  } finally {
    // Successful navigation destroys the form. On failure, scrub any remaining input before
    // Playwright captures evidence, without waiting for a form that is already gone.
    if (!authenticated) await secret.fill("", { timeout: 2_000 }).catch(() => {});
  }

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

/**
 * Opens a backoffice page once the current one has finished loading. Navigating away earlier cancels requests that
 * are still running, and WebKit and Firefox log each of those as an error the package did not make.
 */
export async function openBackoffice(page, path) {
  await page.waitForLoadState("networkidle", { timeout: 45_000 });
  await page.goto(`${backofficeOrigin()}/umbraco/${path}`, { waitUntil: "domcontentloaded" });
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
 * The website this pipeline creates for itself: the Blank starter site in the look it ships with. The visual
 * baselines were taken of exactly this website, and its name is on every page, so changing either changes them all.
 */
export const QA_SITE_NAME = "QA Blank";
const QA_KIT = "blank";

/**
 * The website the whole run works on, created if the host has none. A clean CI host starts with an empty
 * content tree, so the pipeline provisions its own fixture rather than depending on one being there.
 *
 * The result says who the website belongs to. The run deletes content on it, so a website it did not create
 * is only touched when the person running it names that website: see {@link assertDisposable}.
 */
export async function ensureSiteUnderTest(api) {
  const status = await api("umbfy/starter-kit/getting-started");
  const existing = status.body?.websites?.[0];
  if (existing) return { ...existing, createdByThisRun: false };

  const catalog = await api("umbfy/starter-kit/starter-sites");
  const kit = (catalog.body?.kits ?? catalog.body?.items ?? []).find((k) => (k.id ?? k.kitId) === QA_KIT);
  if (!kit?.defaultThemeId) throw new Error(`the host does not offer the "${QA_KIT}" starter site with a theme`);

  const created = await api("umbfy/starter-kit/starter-sites", {
    method: "POST",
    data: {
      kitId: kit.id ?? kit.kitId,
      themeId: kit.defaultThemeId,
      siteName: QA_SITE_NAME,
      includeComponentShowcase: true,
    },
  });
  if (!created.ok || created.body?.success === false) {
    throw new Error(`creating the QA website failed: ${created.status} ${JSON.stringify(created.body)}`);
  }

  const site = await siteUnderTest(api);
  await putFirstAtTheRoot(api, site.homeKey);
  return { ...site, createdByThisRun: true };
}

/**
 * The front-end suites open "/" on the host. Without a domain, Umbraco answers "/" with the first root node, and a
 * host can already have one: the CI host seeds a synthetic home before the run. A test host's address is not a
 * domain Umbraco accepts, so the website this run created is sorted to the top of the root instead.
 */
async function putFirstAtTheRoot(api, homeKey) {
  const roots = await api("tree/document/root?skip=0&take=100");
  const ids = (roots.body?.items ?? []).map((item) => item.id);
  if (ids.length < 2 || ids[0] === homeKey) return;

  const order = [homeKey, ...ids.filter((id) => id !== homeKey)];
  const sorted = await api("document/sort", {
    method: "PUT",
    data: { parent: null, sorting: order.map((id, sortOrder) => ({ id, sortOrder })) },
  });
  if (!sorted.ok) {
    throw new Error(`sorting the QA website to the top of the content tree failed: ${sorted.status} ${JSON.stringify(sorted.body)}`);
  }
}

/**
 * Guards the one destructive step in the pipeline: removing the Component Showcase from a website and
 * installing it again. A website this run created is its own to empty. Any other website is somebody's, and
 * could be a live one on a shared host, so the run refuses it unless whoever started it named that exact
 * website — by its home key, or by its name — in UMBFY_QA_ALLOW_SITE.
 */
export function assertDisposable(site) {
  if (site.createdByThisRun) return;

  const allowed = (process.env.UMBFY_QA_ALLOW_SITE ?? "").trim();
  const names = [site.homeKey, site.name].filter(Boolean).map((v) => String(v).toLowerCase());
  if (allowed && names.includes(allowed.toLowerCase())) return;

  throw new Error(
    `This run would remove and reinstall the Component Showcase on "${site.name}" (${site.homeKey}), a website `
    + "it did not create. Set UMBFY_QA_ALLOW_SITE to that website's name or home key to confirm it is a "
    + "disposable QA website, or run the pipeline against a host with no Starter Kit website so it creates "
    + `its own ("${QA_SITE_NAME}").`,
  );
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
    // Umbraco answers with an absolute URL on a host that has a domain, and a relative one otherwise, so the
    // origin is only a base for parsing: what the suites navigate with is the path.
    if (url) urls.set(nameOf(page).toLowerCase(), new URL(url, "https://umbfy.invalid").pathname);
  }

  return urls;
}
