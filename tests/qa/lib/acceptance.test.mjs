// Unit checks for the acceptance helpers: node --test tests/qa/lib/acceptance.test.mjs
import { test } from "node:test";
import assert from "node:assert/strict";
import { kindClassesIn, variantSelectors } from "./acceptance.mjs";

test("reads the kind classes of the root rendered in the variant", () => {
  const html = `<section class="umbfy-block umbfy-component umbfy-component--columns umbfy-component--variant-split umbfy-has-bg">
    <div class="umbfy-component--variant-split-inner"></div></section>
    <section class="umbfy-block umbfy-component umbfy-component--cta umbfy-component--variant-centered"></section>`;
  assert.deepEqual(kindClassesIn(html, "split"), ["columns"]);
  assert.deepEqual(kindClassesIn(html, "centered"), ["cta"]);
  assert.deepEqual(kindClassesIn(html, "stacked"), []);
});

test("never accepts the variant class without the component's own kind", () => {
  const selectors = variantSelectors(["cta", "cta", ""], "split");
  assert.deepEqual(selectors, [".umbfy-component--cta.umbfy-component--variant-split"]);
});

test("the Columns component is matched on its Two and Three Columns blocks, still with the variant class", () => {
  assert.deepEqual(variantSelectors(["columns"], "two-equal"), [
    ".umbfy-component--columns.umbfy-component--variant-two-equal",
    ".umbfy-component--two-columns.umbfy-component--variant-two-equal",
    ".umbfy-component--three-columns.umbfy-component--variant-two-equal",
  ]);
});
