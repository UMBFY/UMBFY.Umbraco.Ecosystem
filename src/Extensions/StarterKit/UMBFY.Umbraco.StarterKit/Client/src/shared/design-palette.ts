import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { documentKeyFrom, loadDesignPalette, loadDraftDesignPalette, type DesignPalette } from "../api/design.api.js";
import { observeDocumentDraft } from "./theme-draft.js";
import { THEME_COLOUR_FIELDS } from "./theme-swatches.js";

/**
 * Gives a design editor the palette (colour schemes, button styles, text presets) of the theme used by the
 * document being edited. Calls back once loaded; on failure calls back with undefined so the editor can fall
 * back to its static choices.
 */
export function consumeDesignPalette(host: UmbLitElement, onPalette: (palette: DesignPalette | undefined) => void): void {
  let workspace: { entityType?: string; unique?: string | null } | undefined;
  let started = false;

  const start = (getConfig: () => Promise<unknown>) => {
    if (started) return;
    started = true;
    const documentKey = documentKeyFrom(workspace, window.location.pathname);
    loadDesignPalette(getConfig as never, documentKey)
      .then((palette) => {
        if (!draftShown) onPalette(palette);
      })
      .catch(() => onPalette(undefined));
    config = getConfig;
    key = documentKey;
    schedule();
  };

  // 0.105: on a theme, follow its colour fields as they stand on the open draft, so a ready palette or any
  // colour change shows in every colour scheme picker at once, before the theme is saved. Fields that are not
  // on the document (any other page) stay undefined, and nothing extra is asked of the server.
  let config: (() => Promise<unknown>) | undefined;
  let key: string | undefined;
  let draftShown = false;
  let timer: ReturnType<typeof setTimeout> | undefined;
  const draft: Record<string, string> = {};
  const schedule = () => {
    clearTimeout(timer);
    timer = setTimeout(() => {
      if (!config || !key || !draft.colorPrimary) return;
      loadDraftDesignPalette(config as never, key, { ...draft })
        .then((palette) => {
          draftShown = true;
          onPalette(palette);
        })
        .catch(() => undefined);
    }, 150);
  };
  observeDocumentDraft(host, THEME_COLOUR_FIELDS.map(([alias]) => alias), (alias, value) => {
    if (typeof value === "string" && value.trim()) draft[alias] = value.trim();
    else delete draft[alias];
    schedule();
  });

  host.consumeContext(UMB_ENTITY_WORKSPACE_CONTEXT, (context) => {
    workspace = context ? { entityType: context.getEntityType(), unique: context.getUnique() } : undefined;
  });
  host.consumeContext(UMB_AUTH_CONTEXT, (auth) => {
    if (auth) {
      // Give the workspace context a tick to arrive first (it is provided by an ancestor too).
      queueMicrotask(() => start(async () => auth.getOpenApiConfiguration()));
    }
  });
}

/** Contrast label used by every picker: "AA 7.2:1" or "Low 3.1:1". */
export function contrastLabel(ratio: number, required = 4.5): string {
  return `${ratio >= required ? "AA" : "Low"} ${ratio.toFixed(1)}:1`;
}
