// The acceptance record. Every registered component and every variant it declares gets a row, so a case
// that was not exercised is reported rather than silently missing. Rows are written to one JSON file the
// run's report points at.
import { mkdirSync, writeFileSync, readFileSync, existsSync } from "node:fs";
import { dirname } from "node:path";

const FILE = "artifacts/starter-kit/qa/acceptance.json";

/**
 * PASS: proven in the browser. FAIL: proven broken. SKIPPED: not exercised, with the reason why.
 * BLOCKED: it could not be run here at all (no baseline for this platform, no browser), also with the reason.
 */
export const record = (rows) => {
  mkdirSync(dirname(FILE), { recursive: true });
  const existing = existsSync(FILE) ? JSON.parse(readFileSync(FILE, "utf8")) : { rows: [] };
  const byKey = new Map(existing.rows.map((r) => [`${r.project}|${r.component}|${r.variant ?? ""}`, r]));
  for (const row of rows) {
    byKey.set(`${row.project}|${row.component}|${row.variant ?? ""}`, row);
  }

  const merged = [...byKey.values()];
  writeFileSync(FILE, JSON.stringify({
    updatedUtc: new Date().toISOString(),
    totals: {
      pass: merged.filter((r) => r.result === "PASS").length,
      fail: merged.filter((r) => r.result === "FAIL").length,
      skipped: merged.filter((r) => r.result === "SKIPPED").length,
      blocked: merged.filter((r) => r.result === "BLOCKED").length,
    },
    rows: merged,
  }, null, 2));
};

/** The component registry as the running host reports it: the suites never keep a list of their own. */
export async function registry(api) {
  const catalog = await api("umbfy/starter-kit/components/catalog");
  if (!catalog.ok) {
    throw new Error(`The component catalog could not be read (HTTP ${catalog.status}).`);
  }

  const items = (catalog.body?.items ?? []).filter((item) => item.registered);
  if (!Array.isArray(items) || items.length === 0) {
    throw new Error("The component catalog is empty.");
  }

  return items;
}
