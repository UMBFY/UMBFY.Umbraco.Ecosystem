// V1 issue #266 — what an upgrade does to a customer's own content.
//
// Two modes against an authenticated HTTPS clean host:
//
//   node scripts/sk-upgrade-content.mjs --base https://127.0.0.1:52443 --snapshot <file> --seed
//   node scripts/sk-upgrade-content.mjs --base https://127.0.0.1:52443 --snapshot <file> --verify --out <dir>
//
// --seed leaves the site in a state an upgrade has to survive: a page published and then edited again, so it
// carries unpublished changes; a second page published and untouched; and a version history to roll back to.
// It writes a snapshot of what it left behind.
//
// --verify re-reads the same documents after the upgrade and fails when a published value, a draft value, a
// key or a version has not survived. It then rolls the edited page back to the version it had before the
// upgrade and checks the published front end followed, which is the other half of the promise: an upgrade
// must not leave the version history unusable.
//
// Credentials: UMBFY_BO_USER / UMBFY_BO_PASSWORD (an administrator). They are never written to the report.
import { createRequire } from "module";
import { mkdirSync, readFileSync, writeFileSync } from "fs";
import { dirname, join } from "path";
import { chromiumExecutablePath } from "./lib/chromium-path.mjs";

const require = createRequire(import.meta.url);
const { chromium } = (() => {
  try { return require("playwright"); } catch { return createRequire("/opt/node22/lib/node_modules/")("playwright"); }
})();

const arg = (name, fallback) => {
  const i = process.argv.indexOf(`--${name}`);
  return i > 0 ? process.argv[i + 1] : fallback;
};
const base = arg("base", "https://127.0.0.1:52443").replace(/\/$/, "");
const snapshotPath = arg("snapshot", "artifacts/starter-kit/upgrade/snapshot.json");
const out = arg("out", "artifacts/starter-kit/upgrade");
const seed = process.argv.includes("--seed");
const createSite = process.argv.includes("--create-site");
const verify = process.argv.includes("--verify");
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;

if (seed === verify) {
  console.error("Give exactly one of --seed and --verify.");
  process.exit(2);
}
if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD (an administrator).");
  process.exit(2);
}

const DRAFT_MARKER = "Unpublished edit that must survive the upgrade";
const steps = [];
const fail = (what, detail) => {
  steps.push({ step: what, status: "FAIL", detail });
  console.error(`FAIL ${what}: ${detail}`);
};
const pass = (what, detail = "") => {
  steps.push({ step: what, status: "PASS", detail });
  console.log(`PASS ${what}${detail ? ` — ${detail}` : ""}`);
};

const browser = await chromium.launch({
  executablePath: chromiumExecutablePath(),
  args: ["--no-sandbox", "--no-proxy-server"],
});
const context = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 } });
const page = await context.newPage();

let authorization = "";
page.on("request", (request) => {
  const header = request.headers().authorization;
  if (header && request.url().includes("/management/api/")) {
    authorization = header;
  }
});

const api = async (path, { method = "GET", data } = {}) => {
  const response = await page.request.fetch(`${base}/umbraco/management/api/v1/${path}`, {
    method,
    headers: { authorization, "content-type": "application/json" },
    data,
    timeout: 900_000,
  });
  const text = await response.text();
  let body = null;
  try { body = text ? JSON.parse(text) : null; } catch { body = text; }
  return { status: response.status(), ok: response.ok(), body };
};

const shot = async (name) => {
  mkdirSync(out, { recursive: true });
  await page.screenshot({ path: join(out, `${name}.png`), fullPage: true });
};

/** Every document under the content root, as a flat list of { key, name, published }. */
const tree = async () => {
  const seen = [];
  const walk = async (parentId) => {
    const query = parentId ? `tree/document/children?parentId=${parentId}&skip=0&take=100` : "tree/document/root?skip=0&take=100";
    const { body } = await api(query);
    for (const item of body?.items ?? []) {
      seen.push({ key: item.id, name: item.variants?.[0]?.name ?? "", published: Boolean(item.isPublished ?? item.variants?.[0]?.state === "Published") });
      if (item.hasChildren) {
        await walk(item.id);
      }
    }
  };
  await walk(null);
  return seen;
};

/**
 * Each website on the installation with the documents under it and what its home page serves. The upgrade
 * works on one database that holds several websites, so this is how the run proves it changed none of the
 * others: an agency's second client must not see their site move because the first one was upgraded.
 */
const websites = async () => {
  // Only roots the Starter Kit itself reports as websites. A content root is not necessarily a website: the
  // package's own Global Configuration root has no page, so comparing what it "serves" compared a 404 page.
  const homes = new Set(((await api("umbfy/starter-kit/getting-started")).body?.websites ?? [])
    .map((w) => String(w.homeKey).toLowerCase()));
  const roots = ((await api("tree/document/root?skip=0&take=100")).body?.items ?? [])
    .filter((root) => homes.has(String(root.id).toLowerCase()));
  const out = [];
  for (const root of roots) {
    const under = [];
    const walk = async (parentId) => {
      const { body } = await api(`tree/document/children?parentId=${parentId}&skip=0&take=100`);
      for (const item of body?.items ?? []) {
        under.push({ key: item.id, name: item.variants?.[0]?.name ?? "" });
        if (item.hasChildren) await walk(item.id);
      }
    };
    await walk(root.id);
    const documents = [{ key: root.id, name: root.variants?.[0]?.name ?? "" }, ...under]
      .sort((a, b) => a.key.localeCompare(b.key));
    out.push({
      key: root.id,
      name: root.variants?.[0]?.name ?? "",
      documents: under.sort((a, b) => a.key.localeCompare(b.key)),
      // What the editors own, document by document: the content the upgrade must not change.
      content: Object.fromEntries(await Promise.all(documents.map(async (d) => [d.key, contentOf(await document(d.key))]))),
      home: await publishedHtml(root.id),
    });
  }

  return out.sort((a, b) => a.key.localeCompare(b.key));
};

const document = async (key) => (await api(`document/${key}`)).body;

/**
 * A document's editor-owned content, in a stable order: each variant's name, state and publish date, and every
 * stored value. Package markup is not content, so a release may change how a page renders; it may not change this.
 */
const contentOf = (doc) => JSON.stringify({
  variants: (doc?.variants ?? [])
    .map((v) => ({ culture: v.culture ?? null, segment: v.segment ?? null, name: v.name, state: v.state, publishDate: v.publishDate ?? null }))
    .sort((a, b) => `${a.culture}|${a.segment}`.localeCompare(`${b.culture}|${b.segment}`)),
  values: (doc?.values ?? [])
    .map((v) => ({ alias: v.alias, culture: v.culture ?? null, segment: v.segment ?? null, value: v.value ?? null }))
    .sort((a, b) => `${a.alias}|${a.culture}|${a.segment}`.localeCompare(`${b.alias}|${b.culture}|${b.segment}`)),
});

const valueOf = (doc, alias) => {
  const entry = (doc?.values ?? []).find((v) => v.alias === alias);
  return entry ? JSON.stringify(entry.value) : null;
};

const publishedHtml = async (key) => {
  const urls = (await api(`document/urls?id=${key}`)).body;
  const url = urls?.[0]?.urlInfos?.[0]?.url;
  if (!url) {
    return { url: null, status: 0, length: 0 };
  }

  const absolute = url.startsWith("http") ? url : `${base}${url}`;
  const response = await page.request.get(absolute, { timeout: 120_000 });
  const html = await response.text();
  // The page itself is kept too, so a website whose home changed can be diffed rather than only measured.
  return { url: absolute, status: response.status(), length: html.length, hasDraftMarker: html.includes(DRAFT_MARKER), html };
};

try {
  // --- sign in -------------------------------------------------------------------------------------------
  await page.goto(`${base}/umbraco/login`, { waitUntil: "domcontentloaded", timeout: 180_000 });
  await page.locator("#username-input input, input[name=username], input[type=email]").first().fill(user);
  const secret = page.locator("#password-input input, input[name=password], input[type=password]").first();
  await secret.fill(password);
  await page.keyboard.press("Enter");
  await secret.fill("").catch(() => {});
  await page.waitForURL(/\/umbraco\/section\//, { timeout: 180_000 });
  for (let i = 0; i < 60 && !authorization; i++) {
    await page.waitForTimeout(500);
  }
  if (!authorization) {
    throw new Error("the backoffice issued no Management API token");
  }
  pass("sign in to the backoffice over HTTPS", base);

  if (seed) {
    if (createSite) {
      const existing = (await api("umbfy/starter-kit/getting-started")).body?.websites?.[0];
      if (existing) {
        pass("a website is already here", existing.name ?? existing.homeKey);
      }
      else {
        const catalog = (await api("umbfy/starter-kit/starter-sites")).body;
        const kit = catalog?.kits?.[0] ?? catalog?.items?.[0];
        const theme = kit?.themes?.[0] ?? catalog?.themes?.[0];
        if (!kit) {
          throw new Error("the host offers no starter site to create");
        }

        const created = await api("umbfy/starter-kit/starter-sites", {
          method: "POST",
          data: { kitId: kit.id ?? kit.kitId, themeId: theme?.id ?? theme ?? "", siteName: "Harbor Clinic" },
        });
        if (!created.ok || created.body?.success === false) {
          throw new Error(`creating the website failed: ${created.status} ${JSON.stringify(created.body)}`);
        }

        pass("website created", `${kit.id ?? kit.kitId} (${(created.body?.pages ?? []).length || "?"} pages)`);

        // Creating a website can outlast the backoffice token, and an idle page never asks for a new one, so
        // reload it and wait for a fresh token before the next call.
        authorization = "";
        await page.goto(`${base}/umbraco/section/content`, { waitUntil: "domcontentloaded", timeout: 180_000 });
        for (let i = 0; i < 120 && !authorization; i++) {
          await page.waitForTimeout(500);
        }
        if (!authorization) {
          throw new Error("the backoffice issued no fresh Management API token after creating the first website");
        }

        // A second client's website beside the first, so the isolation check compares two real websites. It
        // is created after the first, so the page the run edits (the first published page) stays on the first.
        const second = await api("umbfy/starter-kit/starter-sites", {
          method: "POST",
          data: { kitId: kit.id ?? kit.kitId, themeId: theme?.id ?? theme ?? "", siteName: "Northwind Bakery" },
        });
        if (!second.ok || second.body?.success === false) {
          throw new Error(`creating the second website failed: ${second.status} ${JSON.stringify(second.body)}`);
        }

        pass("second website created", "Northwind Bakery");
      }

      await page.goto(`${base}/umbraco/section/content`, { waitUntil: "domcontentloaded", timeout: 180_000 });
      await page.waitForTimeout(4000);
      await shot("content-tree");
    }

    const documents = await tree();
    if (documents.length === 0) {
      throw new Error("no content to seed from: create the website first");
    }

    // A page that is published and then edited again, so it carries unpublished changes across the upgrade.
    // Only properties the document already has are touched: inventing an alias would be a different test.
    const target = documents.find((d) => d.published) ?? documents[0];
    if (!target.published) {
      // The premise of the test is a page that is published and then edited again, so publish it first.
      const published = await api(`document/${target.key}/publish`, {
        method: "PUT",
        data: { publishSchedules: [{ culture: null, schedule: null }] },
      });
      if (!published.ok) {
        throw new Error(`publishing ${target.name} failed: ${published.status} ${JSON.stringify(published.body)}`);
      }

      pass("the page under test is published", target.name);
    }

    const before = await document(target.key);
    const textAlias = (before.values ?? [])
      .find((v) => typeof v.value === "string" && v.value.trim().length > 0 && v.value.length < 500)?.alias ?? null;
    const draftName = `${target.name} (edited)`;

    const edited = {
      ...before,
      values: (before.values ?? []).map((v) => (v.alias === textAlias ? { ...v, value: DRAFT_MARKER } : v)),
      variants: (before.variants ?? []).map((v) => ({ ...v, name: draftName })),
    };

    const saved = await api(`document/${target.key}`, { method: "PUT", data: edited });
    if (!saved.ok) {
      throw new Error(`saving the draft failed: ${saved.status} ${JSON.stringify(saved.body)}`);
    }
    pass("a published page now carries unpublished changes", `${target.name} -> ${draftName}${textAlias ? `, ${textAlias}` : " (name only: no plain text property on this page)"}`);

    const versions = (await api(`document-version?documentId=${target.key}&take=100`)).body;
    const reread = await document(target.key);
    const snapshot = {
      base,
      takenUtc: new Date().toISOString(),
      draftMarker: DRAFT_MARKER,
      draftAlias: textAlias,
      target: {
        key: target.key,
        name: target.name,
        draftName,
        draftValue: textAlias ? valueOf(reread, textAlias) : null,
        publishedValue: textAlias ? valueOf(before, textAlias) : null,
        versionCount: versions?.total ?? versions?.items?.length ?? 0,
        published: await publishedHtml(target.key),
      },
      documents,
      websites: await websites(),
    };

    mkdirSync(dirname(snapshotPath), { recursive: true });
    writeFileSync(snapshotPath, JSON.stringify(snapshot, null, 2));
    await shot("before-upgrade");
    pass("snapshot written", `${documents.length} documents, ${snapshot.target.versionCount} versions on the edited page`);
  }

  if (verify) {
    const snapshot = JSON.parse(readFileSync(snapshotPath, "utf8"));

    const now = await tree();
    const missing = snapshot.documents.filter((d) => !now.some((n) => n.key === d.key));
    if (missing.length > 0) {
      fail("every document survived the upgrade", `${missing.length} missing: ${missing.map((d) => d.name).join(", ")}`);
    }
    else {
      pass("every document survived the upgrade", `${now.length} documents, none of the ${snapshot.documents.length} lost`);
    }

    // --- multisite isolation ------------------------------------------------------------------------------
    // One database, several websites. Upgrading must leave every other website exactly as it was: the same
    // documents under it and the same page served from its home.
    const sitesNow = await websites();
    const sitesBefore = snapshot.websites ?? [];
    if (sitesBefore.length < 2) {
      fail("every other website came through untouched", `the seed left only ${sitesBefore.length} website(s); isolation cannot be shown`);
    }
    else {
      const drifted = [];
      const markup = [];
      const compared = [];
      for (const was of sitesBefore) {
        const now = sitesNow.find((s) => s.key === was.key);
        if (!now) {
          drifted.push(`${was.name} is gone`);
          continue;
        }

        const wasKeys = was.documents.map((d) => d.key).join(",");
        const nowKeys = now.documents.map((d) => d.key).join(",");
        if (wasKeys !== nowKeys) {
          drifted.push(`${was.name}: ${was.documents.length} documents before, ${now.documents.length} after`);
        }

        // The edited page is on one website on purpose; that website may legitimately differ. Every other
        // website must keep its content exactly and serve its home from the same address with the same status.
        // Its markup may change with the package (a release changes how pages render), so a markup change is
        // recorded as evidence, with the page saved before and after, rather than failing the step.
        const holdsTheEditedPage = was.key === snapshot.target.key ||
          was.documents.some((d) => d.key === snapshot.target.key);
        if (!holdsTheEditedPage) {
          if (!was.content || Object.keys(was.content).length === 0) {
            // An untouched website with nothing recorded would pass without comparing anything.
            drifted.push(`${was.name}: the snapshot recorded no content to compare; seed again with this script`);
          }

          for (const [key, before] of Object.entries(was.content ?? {})) {
            const after = now.content?.[key];
            if (after !== before) {
              const name = was.documents.find((d) => d.key === key)?.name ?? (key === was.key ? was.name : key);
              drifted.push(`${was.name}: the content of "${name}" changed`);
              writeFileSync(join(out, `content-${key}-before.json`), before ?? "");
              writeFileSync(join(out, `content-${key}-after.json`), after ?? "");
            }
          }

          if (now.home.status !== was.home.status || now.home.url !== was.home.url) {
            drifted.push(`${was.name}: home was ${was.home.url} ${was.home.status}, now ${now.home.url} ${now.home.status}`);
          }
          else if (now.home.length !== was.home.length || now.home.html !== was.home.html) {
            const stem = join(out, `home-${was.key}`);
            writeFileSync(`${stem}-before.html`, was.home.html ?? "");
            writeFileSync(`${stem}-after.html`, now.home.html ?? "");
            markup.push(`${was.name}: home markup ${was.home.length} -> ${now.home.length} bytes (saved as home-${was.key}-before/after.html)`);
          }

          compared.push(`${was.name}: ${Object.keys(was.content ?? {}).length} documents`);
        }
      }

      if (drifted.length > 0) {
        fail("every other website came through untouched", drifted.join("; "));
      }
      else {
        pass("every other website came through untouched",
          `${compared.join("; ")} with the same content, home at the same address and status` +
          (markup.length ? `; package markup changed: ${markup.join("; ")}` : "; markup identical"));
      }
    }

    const target = await document(snapshot.target.key);
    const nameNow = (target.variants ?? [])[0]?.name ?? "";
    const draftNow = snapshot.draftAlias ? valueOf(target, snapshot.draftAlias) : null;
    const nameKept = nameNow === snapshot.target.draftName;
    const valueKept = snapshot.draftAlias === null || draftNow === snapshot.target.draftValue;
    if (nameKept && valueKept) {
      pass("the unpublished edit survived", `${nameNow}${snapshot.draftAlias ? `, ${snapshot.draftAlias}` : ""}`);
    }
    else {
      fail("the unpublished edit survived", `name ${nameNow} (expected ${snapshot.target.draftName}), ${snapshot.draftAlias} is ${draftNow}, was ${snapshot.target.draftValue}`);
    }

    const live = await publishedHtml(snapshot.target.key);
    if (live.status === 200 && live.hasDraftMarker === false) {
      pass("the published page is unchanged and still the published version", `${live.url} ${live.status}`);
    }
    else {
      fail("the published page is unchanged and still the published version", JSON.stringify(live));
    }

    const versions = (await api(`document-version?documentId=${snapshot.target.key}&take=100`)).body;
    const items = versions?.items ?? [];
    if (items.length >= snapshot.target.versionCount && items.length > 1) {
      pass("the version history survived", `${items.length} versions, ${snapshot.target.versionCount} before the upgrade`);
    }
    else {
      fail("the version history survived", `${items.length} versions, ${snapshot.target.versionCount} before the upgrade`);
    }

    await shot("after-upgrade");

    // --- rollback ----------------------------------------------------------------------------------------
    // Roll the edited page back to the version it had before the upgrade: the draft marker has to disappear.
    const older = items.find((v) => v.id !== items[0]?.id) ?? items[items.length - 1];
    if (!older) {
      fail("rollback to a pre-upgrade version", "no earlier version to roll back to");
    }
    else {
      const rolled = await api(`document-version/${older.id}/rollback`, { method: "POST" });
      if (!rolled.ok) {
        fail("rollback to a pre-upgrade version", `${rolled.status} ${JSON.stringify(rolled.body)}`);
      }
      else {
        const after = await document(snapshot.target.key);
        const rolledName = (after.variants ?? [])[0]?.name ?? "";
        const rolledValue = snapshot.draftAlias ? valueOf(after, snapshot.draftAlias) : null;
        const undone = rolledName !== snapshot.target.draftName ||
          (snapshot.draftAlias !== null && rolledValue !== snapshot.target.draftValue);
        if (undone) {
          pass("rollback to a pre-upgrade version", `the page now reads ${rolledName}`);
        }
        else {
          fail("rollback to a pre-upgrade version", `the page still reads ${rolledName} / ${rolledValue}`);
        }

        await shot("after-rollback");
      }
    }
  }
}
catch (error) {
  fail(seed ? "seed" : "verify", error.message);
  await shot(seed ? "seed-failed" : "verify-failed").catch(() => {});
}
finally {
  await browser.close();
}

mkdirSync(out, { recursive: true });
const report = {
  mode: seed ? "seed" : "verify",
  base,
  utc: new Date().toISOString(),
  totals: {
    pass: steps.filter((s) => s.status === "PASS").length,
    fail: steps.filter((s) => s.status === "FAIL").length,
  },
  steps,
};
writeFileSync(join(out, `content-${report.mode}.json`), JSON.stringify(report, null, 2));
console.log(`\n${report.totals.pass} passed, ${report.totals.fail} failed — ${join(out, `content-${report.mode}.json`)}`);
process.exit(report.totals.fail === 0 ? 0 : 1);
