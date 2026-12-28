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

/**
 * The kind classes a component writes on its root in one variant, read from the component's own preview render
 * (`umbfy-component--{kind}` beside `umbfy-component--variant-{variant}`). A component's kind is not always the
 * last part of its registry id (one Columns component renders the Two and Three Columns blocks), so it is asked
 * of the renderer rather than guessed.
 */
export function kindClassesIn(html, variantId) {
  const kinds = new Set();
  const variantClass = `umbfy-component--variant-${variantId}`;
  for (const match of String(html ?? "").matchAll(/class\s*=\s*"([^"]*)"/g)) {
    const tokens = match[1].split(/\s+/);
    if (!tokens.includes(variantClass)) continue;
    for (const token of tokens) {
      if (token.startsWith("umbfy-component--") && !token.startsWith("umbfy-component--variant-")) {
        kinds.add(token.slice("umbfy-component--".length));
      }
    }
  }

  return [...kinds];
}

/**
 * The selectors that prove this component rendered in this variant: its own kind class and the variant class on
 * one element. Never the variant class alone: variant ids such as "split" or "centered" are shared by several
 * components, and another component's block on the same page would otherwise count as this one's.
 */
export function variantSelectors(kinds, variantId) {
  const expanded = kinds.flatMap((kind) => [kind, ...(BLOCK_KINDS[kind] ?? [])]);
  return [...new Set(expanded)].filter(Boolean).map((kind) => `.umbfy-component--${kind}.umbfy-component--variant-${variantId}`);
}

/**
 * Components whose page blocks carry a different kind from their preview (#265): the one Columns component is the
 * Two Columns and Three Columns blocks on a page, and the FAQ, Pricing and Section blocks keep the short kind they
 * shipped with. Each block kind still has to carry the variant class.
 */
const BLOCK_KINDS = {
  columns: ["two-columns", "three-columns"],
  "faq-accordion": ["faq"],
  "pricing-table": ["pricing"],
  "section-container": ["section"],
};
