/**
 * Reads the shared client/server fixtures. The same files drive the xUnit suite, so a
 * divergence between the two evaluators fails there as well as here (ADR-0019 D6).
 *
 * Test-only: not part of the bundle.
 */

import { createHash } from "node:crypto";
import { existsSync, readFileSync } from "node:fs";
import { dirname, join, resolve } from "node:path";

/**
 * Locates the fixture corpus by walking up from the working directory. The test runner
 * transforms this module, so `import.meta.url` is not reliably a file URL; searching
 * upwards works whether the suite is started from the package or from the repository root.
 */
function findFixtureRoot(): string {
  let current = resolve(process.cwd());

  for (let depth = 0; depth < 8; depth += 1) {
    const candidate = join(current, "src", "Extensions", "PropertyRules", "fixtures");
    if (existsSync(candidate)) {
      return candidate;
    }

    const sibling = join(current, "..", "fixtures");
    if (existsSync(resolve(sibling))) {
      return resolve(sibling);
    }

    const parent = dirname(current);
    if (parent === current) {
      break;
    }
    current = parent;
  }

  throw new Error(
    "The shared fixture corpus (src/Extensions/PropertyRules/fixtures) was not found. "
      + "Without it the client/server contract is no longer being asserted.",
  );
}

const FIXTURE_ROOT = findFixtureRoot();

interface FixtureFile {
  readonly cases: readonly Record<string, unknown>[];
}

/** Loads the `cases` array of a fixture file. */
export function loadCases(fileName: string): readonly Record<string, unknown>[] {
  const parsed = JSON.parse(readFileSync(join(FIXTURE_ROOT, fileName), "utf8")) as FixtureFile;

  if (!Array.isArray(parsed.cases)) {
    throw new Error(`Fixture '${fileName}' has no 'cases' array.`);
  }

  return parsed.cases;
}

/**
 * Maps a fixture's readable property alias to a deterministic GUID.
 *
 * The fixtures address properties by alias so they stay legible, but the engine keys on
 * GUIDs as it does in production. This is the exact function `FixtureLoader.KeyForAlias`
 * implements in C#: the first 16 bytes of the SHA-256 of the lower-cased alias, with the
 * RFC 4122 version 5 and variant bits set, rendered in canonical string form.
 */
export function keyForAlias(alias: string): string {
  if (alias.trim() === "") {
    throw new Error("Alias must not be blank.");
  }

  const hash = createHash("sha256").update(alias.toLowerCase(), "utf8").digest();
  const bytes = Uint8Array.prototype.slice.call(hash, 0, 16);

  bytes[6] = (bytes[6]! & 0x0f) | 0x50;
  bytes[8] = (bytes[8]! & 0x3f) | 0x80;

  const hex = Array.from(bytes, (byte) => byte.toString(16).padStart(2, "0")).join("");

  return [
    hex.slice(0, 8),
    hex.slice(8, 12),
    hex.slice(12, 16),
    hex.slice(16, 20),
    hex.slice(20),
  ].join("-");
}

/** The deterministic rule id the C# suite derives for a fixture rule at a given position. */
export function ruleIdForFixture(index: number, name: string): string {
  return keyForAlias(`rule:${index}:${name}`);
}

/** Reads a required string from a fixture case. */
export function requiredString(node: Record<string, unknown>, property: string): string {
  const value = node[property];
  if (typeof value !== "string") {
    throw new Error(`Fixture case is missing '${property}'.`);
  }
  return value;
}

/** Reads a string array, defaulting to empty. */
export function stringArray(node: Record<string, unknown>, property: string): string[] {
  const value = node[property];
  return Array.isArray(value) ? value.map((item) => (typeof item === "string" ? item : String(item))) : [];
}

/** A fixture case's display name, used as the test title. */
export function caseName(node: Record<string, unknown>): string {
  return requiredString(node, "name");
}
