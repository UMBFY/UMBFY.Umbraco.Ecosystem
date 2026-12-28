#!/usr/bin/env node
/**
 * Seeds Scenario A (UMBFY tech / agency kit) and Scenario B (hospitality / consultant kit)
 * into a running Content Studio pilot host. Does not print passwords.
 *
 * Usage:
 *   QA_BACKOFFICE=https://127.0.0.1:44372 QA_PASSWORD=… \
 *     node scripts/content-studio-validation/Seed-ContentStudio-M396-Pilot.mjs
 *
 * Writes /tmp/cs-m396-seed/agency-a.json and agency-b.json (homeKey only).
 */
import { spawnSync } from "child_process";
import fs from "fs";
import path from "path";
import { fileURLToPath } from "url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO = path.resolve(__dirname, "../..");
const outDir = process.env.CS_M396_SEED_DIR || "/tmp/cs-m396-seed";
fs.mkdirSync(outDir, { recursive: true });

const backoffice = process.env.QA_BACKOFFICE || "https://127.0.0.1:44372";
function assertPilotHost(url) {
  let u;
  try {
    u = new URL(url);
  } catch {
    throw new Error(`Invalid QA_BACKOFFICE: ${url}`);
  }
  const host = u.hostname.toLowerCase();
  const allowed =
    host === "127.0.0.1" ||
    host === "localhost" ||
    host === "::1" ||
    host.endsWith(".local") ||
    host.endsWith(".test");
  if (!allowed) {
    throw new Error(
      `Refusing to seed kits against non-pilot host '${host}'. Use loopback / .local / .test only.`,
    );
  }
  if (/prod|production|live|customer/i.test(host + u.pathname)) {
    throw new Error(`Refusing host that looks like production: ${url}`);
  }
}
assertPilotHost(backoffice);

const fakeAi = process.env.CONTENT_STUDIO_PILOT_FAKE_AI;
if (fakeAi !== "1" && fakeAi !== "true") {
  console.error(
    "Refusing synthetic kit seed without CONTENT_STUDIO_PILOT_FAKE_AI=1 (disposable pilot only).",
  );
  process.exit(2);
}

const env = {
  ...process.env,
  QA_BACKOFFICE: backoffice,
  QA_USER: process.env.QA_USER || process.env.UMBFY_CI_ADMIN_EMAIL || "admin@local.test",
  QA_PASSWORD:
    process.env.QA_PASSWORD ||
    process.env.UMBFY_CI_ADMIN_PASSWORD ||
    process.env.Umbraco__CMS__Unattended__UnattendedUserPassword ||
    "Env02_Val!dation_P@ss1",
  PLAYWRIGHT_MODULES:
    process.env.PLAYWRIGHT_MODULES || path.join(REPO, "tests/ci/ui/node_modules"),
};

function importKit(kitId, siteName, hostname, outFile) {
  const importer = path.join(REPO, "tools/starterkit-qa/import.mjs");
  console.log(`Importing ${kitId} as "${siteName}" (${hostname})…`);
  const r = spawnSync(
    process.execPath,
    [importer, kitId, siteName, hostname, outFile],
    { env, encoding: "utf8", cwd: REPO },
  );
  if (r.stdout) process.stdout.write(r.stdout);
  if (r.stderr) process.stderr.write(r.stderr);
  if (r.status !== 0) {
    console.error(`Import failed for ${kitId} with exit ${r.status}`);
    process.exit(r.status || 1);
  }
  const body = JSON.parse(fs.readFileSync(outFile, "utf8"));
  if (!body.success || !body.homeKey) {
    console.error(`Import did not return homeKey for ${kitId}`);
    process.exit(1);
  }
  return body.homeKey;
}

const homeA = importKit(
  "agency",
  "UMBFY Pilot",
  "umbfy-pilot.test",
  path.join(outDir, "agency-a.json"),
);
const homeB = importKit(
  "consultant",
  "Harbour Hotel Pilot",
  "harbour-hotel-pilot.test",
  path.join(outDir, "agency-b.json"),
);

const summary = {
  scenarioA: { siteRootKey: homeA, culture: "en-US" },
  scenarioB: { siteRootKey: homeB, culture: "en-US" },
  envHints: {
    CS_PILOT_SITE_ROOT: homeA,
    CS_PILOT_SITE_ROOT_B: homeB,
    CS_PILOT_CULTURE: "en-US",
  },
};
fs.writeFileSync(path.join(outDir, "seed-summary.json"), JSON.stringify(summary, null, 2));
console.log("\nSeed complete.");
console.log(JSON.stringify(summary, null, 2));
console.log("\nExport for E2E:");
console.log(`export CS_PILOT_SITE_ROOT=${homeA}`);
console.log(`export CS_PILOT_SITE_ROOT_B=${homeB}`);
console.log("export CS_PILOT_CULTURE=en-US");
console.log("# Set CS_PILOT_DOC_KEY to a child Development/Services page after discovery, or let E2E auto-discover.");
