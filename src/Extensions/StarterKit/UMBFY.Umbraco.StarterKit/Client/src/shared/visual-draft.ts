/**
 * VisualDraftStore — isolated unsaved Block Grid content/settings for the Visual Editor.
 * One store per overlay session; Apply writes back to Umbraco; Cancel discards.
 */

import type { UmbBlockDataType } from "@umbraco-cms/backoffice/block";
import type { HeadingValue } from "../property-editors/heading-editor.element.js";
import { normalizeHeadingValue } from "../property-editors/heading-editor.element.js";

export type VisualDraftSnapshot = {
  content: UmbBlockDataType;
  settings: UmbBlockDataType;
};

export type HeroVariantId =
  | "centered"
  | "split-left"
  | "split-right"
  | "background"
  | "minimal"
  | "video"
  | "app-mock";

export const HERO_VARIANT_CHOICES: readonly {
  id: HeroVariantId;
  label: string;
  description: string;
  legacy?: string[];
}[] = [
  { id: "centered", label: "Centered", description: "Centered text and actions.", legacy: ["default"] },
  { id: "split-left", label: "Split Left", description: "Text left, media right.", legacy: ["split"] },
  { id: "split-right", label: "Split Right", description: "Media left, text right." },
  { id: "background", label: "Background", description: "Text over media background.", legacy: ["mediaBackground", "media-background"] },
  { id: "minimal", label: "Minimal", description: "Compact text-only hero." },
];

/** Normalize stored / legacy Hero variant dropdown values to registry ids. */
export function normalizeHeroVariant(raw: unknown): HeroVariantId {
  const value = typeof raw === "string" ? raw.trim() : "";
  if (!value) return "centered";
  for (const choice of HERO_VARIANT_CHOICES) {
    if (choice.id === value) return choice.id;
    if (choice.legacy?.includes(value)) return choice.id;
  }
  if (value === "video" || value === "app-mock") return value;
  return "centered";
}

/** Sample Hero used by Theme Designer when no site pages exist (draft-render canvas). */
export function sampleHeroDraft(): VisualDraftSnapshot {
  return {
    content: {
      heading: {
        text: "Theme preview",
        tag: "h1",
        weight: "d",
        eyebrow: "Unsaved design",
        eyebrowPosition: "above",
        linePosition: "below-heading",
        lineWidth: "m",
        align: "center",
      },
      description: {
        markup: "<p>Change colours, fonts and spacing — this canvas updates before you save the Theme node.</p>",
      },
      supportingText: "Uses the same draft-render path as the Visual Block Editor.",
    },
    settings: {
      variant: "centered",
    },
  };
}

export function fingerprintDraft(snapshot: VisualDraftSnapshot): string {
  try {
    return JSON.stringify(snapshot);
  } catch {
    return "";
  }
}

export function cloneDraft(snapshot: VisualDraftSnapshot): VisualDraftSnapshot {
  return {
    content: structuredClone(snapshot.content ?? {}),
    settings: structuredClone(snapshot.settings ?? {}),
  };
}

/** Read RTE markup without destroying the stored object shape. */
export function readRichTextMarkup(value: unknown): string {
  if (value == null) return "";
  if (typeof value === "string") return value;
  if (typeof value === "object" && !Array.isArray(value)) {
    const o = value as Record<string, unknown>;
    if (typeof o.markup === "string") return o.markup;
    if (typeof o.html === "string") return o.html;
  }
  return "";
}

/** Write RTE markup while preserving object vs string storage. */
export function writeRichTextMarkup(previous: unknown, markup: string): unknown {
  if (previous && typeof previous === "object" && !Array.isArray(previous)) {
    return { ...(previous as Record<string, unknown>), markup };
  }
  if (typeof previous === "string" || previous == null) {
    // Prefer structured Umbraco RTE shape when introducing edits from empty/legacy string.
    return { markup };
  }
  return { markup };
}

export class VisualDraftStore {
  #baseline: VisualDraftSnapshot;
  #current: VisualDraftSnapshot;
  #revision = 0;
  #listeners = new Set<(draft: VisualDraftSnapshot, revision: number) => void>();

  constructor(initial: VisualDraftSnapshot) {
    this.#baseline = cloneDraft(initial);
    this.#current = cloneDraft(initial);
  }

  get revision(): number {
    return this.#revision;
  }

  get current(): VisualDraftSnapshot {
    return this.#current;
  }

  get baseline(): VisualDraftSnapshot {
    return this.#baseline;
  }

  get dirty(): boolean {
    return fingerprintDraft(this.#current) !== fingerprintDraft(this.#baseline);
  }

  subscribe(listener: (draft: VisualDraftSnapshot, revision: number) => void): () => void {
    this.#listeners.add(listener);
    return () => this.#listeners.delete(listener);
  }

  #emit(): void {
    this.#revision += 1;
    const snap = cloneDraft(this.#current);
    const rev = this.#revision;
    for (const listener of this.#listeners) listener(snap, rev);
  }

  setContentProperty(alias: string, value: unknown): void {
    this.#current = {
      ...this.#current,
      content: { ...this.#current.content, [alias]: value },
    };
    this.#emit();
  }

  setSettingsProperty(alias: string, value: unknown): void {
    this.#current = {
      ...this.#current,
      settings: { ...this.#current.settings, [alias]: value },
    };
    this.#emit();
  }

  setHeading(value: HeadingValue): void {
    this.setContentProperty("heading", value);
  }

  getHeading(): HeadingValue {
    return normalizeHeadingValue(this.#current.content.heading);
  }

  setDescriptionMarkup(markup: string): void {
    this.setContentProperty("description", writeRichTextMarkup(this.#current.content.description, markup));
  }

  getDescriptionMarkup(): string {
    return readRichTextMarkup(this.#current.content.description);
  }

  setVariant(variantId: string): void {
    this.setSettingsProperty("variant", normalizeHeroVariant(variantId));
  }

  getVariant(): HeroVariantId {
    return normalizeHeroVariant(this.#current.settings.variant ?? this.#current.content.variant);
  }

  /** Discard overlay edits and restore the open-time baseline. */
  rollback(): VisualDraftSnapshot {
    this.#current = cloneDraft(this.#baseline);
    this.#emit();
    return cloneDraft(this.#current);
  }

  /** Snapshot for Apply → parent Block Grid draft. */
  commitSnapshot(): VisualDraftSnapshot {
    return cloneDraft(this.#current);
  }
}
