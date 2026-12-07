/**
 * Decides whether a property value counts as "not filled in" for a conditional
 * requirement, taking the property editor into account.
 *
 * This mirrors `PropertyValueEmptiness` in C# rule for rule, and the shared fixtures in
 * `src/Extensions/PropertyRules/fixtures/emptiness.json` assert the two agree. Any change
 * here must be made in both places and covered by a fixture case.
 *
 * Generic normalization is not enough on its own: an empty Multi URL Picker persists as
 * the string `"[]"`, an emptied Rich Text editor as `{"markup":"<p></p>","blocks":{…}}`,
 * and an emptied Block List as an object whose `contentData` is an empty array. All three
 * are non-blank strings, so a blank-string test accepts them and the conditional
 * requirement silently passes on an empty picker.
 */

import { normalizeValue } from "./normalize";

/** The family of emptiness semantics a property editor belongs to. */
export type PropertyEditorFamily =
  | "generic"
  | "boolean"
  | "numeric"
  | "collection"
  | "richText"
  | "blockCollection";

/** Editor schema alias to family. Mirrors `PropertyValueEmptiness.Families`. */
const FAMILIES: Readonly<Record<string, PropertyEditorFamily>> = {
  "umbraco.truefalse": "boolean",

  "umbraco.integer": "numeric",
  "umbraco.decimal": "numeric",
  "umbraco.slider": "numeric",

  "umbraco.multiurlpicker": "collection",
  "umbraco.mediapicker": "collection",
  "umbraco.mediapicker3": "collection",
  "umbraco.contentpicker": "collection",
  "umbraco.multinodetreepicker": "collection",
  "umbraco.memberpicker": "collection",
  "umbraco.membergrouppicker": "collection",
  "umbraco.userpicker": "collection",
  "umbraco.tags": "collection",
  "umbraco.checkboxlist": "collection",
  "umbraco.dropdown.flexible": "collection",

  "umbraco.richtext": "richText",
  "umbraco.tinymce": "richText",
  "umbraco.markdowneditor": "richText",

  "umbraco.blocklist": "blockCollection",
  "umbraco.blockgrid": "blockCollection",
  "umbraco.nestedcontent": "blockCollection",
};

/** Elements that are content even with no text around them. */
const CONTENT_ELEMENTS = [
  "img",
  "iframe",
  "video",
  "audio",
  "embed",
  "object",
  "source",
  "hr",
  "table",
  "svg",
  "canvas",
  "umb-rte-block",
  "umb-rte-block-inline",
  "input",
  "picture",
] as const;

/** The family an editor schema alias belongs to; unknown aliases are generic. */
export function editorFamilyOf(editorAlias: string | null | undefined): PropertyEditorFamily {
  if (editorAlias === null || editorAlias === undefined) {
    return "generic";
  }

  return FAMILIES[editorAlias.toLowerCase()] ?? "generic";
}

/**
 * Whether a raw property value counts as "not filled in" for a conditional requirement.
 *
 * @param editorAlias the property editor schema alias, or null/undefined when unknown.
 * @param raw the raw stored or in-editor value.
 */
export function isValueEmptyForEditor(
  editorAlias: string | null | undefined,
  raw: unknown,
): boolean {
  return isValueEmptyForFamily(editorFamilyOf(editorAlias), raw);
}

/** Whether a value is empty for a known family. */
export function isValueEmptyForFamily(family: PropertyEditorFamily, raw: unknown): boolean {
  if (raw === null || raw === undefined) {
    return true;
  }

  // A real boolean is an answer whatever the editor claims to be.
  if (typeof raw === "boolean") {
    return false;
  }

  if (typeof raw === "string" && raw.trim() === "") {
    return true;
  }

  switch (family) {
    case "boolean":
      return false;
    case "numeric":
      return isNumericEmpty(raw);
    case "collection":
      return isCollectionEmpty(raw);
    case "richText":
      return isRichTextEmpty(raw);
    case "blockCollection":
      return isBlockCollectionEmpty(raw);
    default:
      return isGenericEmpty(raw);
  }
}

function isNumericEmpty(raw: unknown): boolean {
  if (typeof raw === "number") {
    return !Number.isFinite(raw);
  }

  if (typeof raw === "string") {
    return raw.trim() === "";
  }

  return isGenericEmpty(raw);
}

function isCollectionEmpty(raw: unknown): boolean {
  const json = asJson(raw);

  if (Array.isArray(json)) {
    return json.length === 0 || normalizeValue(json).kind === "empty";
  }

  if (json !== undefined && json !== null && typeof json === "object") {
    return normalizeValue(json).kind === "empty";
  }

  return normalizeValue(raw).kind === "empty";
}

function isRichTextEmpty(raw: unknown): boolean {
  const json = asJson(raw);

  if (json !== undefined && json !== null && typeof json === "object" && !Array.isArray(json)) {
    const record = json as Record<string, unknown>;
    const markup = typeof record.markup === "string" ? record.markup : null;
    const hasBlocks = record.blocks !== undefined
      && record.blocks !== null
      && !isBlockCollectionEmpty(record.blocks);

    return !hasBlocks && isMarkupEmpty(markup);
  }

  return isMarkupEmpty(typeof raw === "string" ? raw : String(raw));
}

function isMarkupEmpty(markup: string | null): boolean {
  if (markup === null || markup.trim() === "") {
    return true;
  }

  const lower = markup.toLowerCase();
  for (const element of CONTENT_ELEMENTS) {
    if (lower.includes(`<${element}`)) {
      return false;
    }
  }

  return stripMarkup(markup).length === 0;
}

/**
 * Removes tags and the entities an emptied editor leaves behind. A hand-rolled scan, not a
 * regular expression: this runs on every keystroke in the editor and no pattern should be
 * able to backtrack on a large pasted document.
 */
function stripMarkup(markup: string): string {
  let text = "";
  let inTag = false;

  for (const character of markup) {
    if (character === "<") {
      inTag = true;
    } else if (character === ">") {
      inTag = false;
    } else if (!inTag) {
      text += character;
    }
  }

  return text
    .split("&nbsp;").join(" ")
    .split("&#160;").join(" ")
    .split("&zwnj;").join(" ")
    .split(" ").join(" ")
    .split("​").join(" ")
    .trim();
}

function isBlockCollectionEmpty(raw: unknown): boolean {
  const json = asJson(raw);

  if (Array.isArray(json)) {
    return json.length === 0;
  }

  if (json !== undefined && json !== null && typeof json === "object") {
    const contentData = (json as Record<string, unknown>).contentData;
    return !Array.isArray(contentData) || contentData.length === 0;
  }

  return normalizeValue(raw).kind === "empty";
}

function isGenericEmpty(raw: unknown): boolean {
  const json = asJson(raw);
  if (Array.isArray(json) && json.length === 0) {
    return true;
  }

  return normalizeValue(raw).kind === "empty";
}

/** The value as JSON, when it is JSON. A string is only parsed when it looks like JSON. */
function asJson(raw: unknown): unknown {
  if (typeof raw === "object") {
    return raw;
  }

  if (typeof raw !== "string") {
    return undefined;
  }

  const trimmed = raw.trim();
  if (trimmed.length < 2 || (trimmed[0] !== "[" && trimmed[0] !== "{")) {
    return undefined;
  }

  try {
    return JSON.parse(trimmed);
  } catch {
    return undefined;
  }
}
