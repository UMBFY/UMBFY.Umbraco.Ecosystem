import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import type { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_ENTITY_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/workspace";
import { documentKeyFrom, loadDesignPalette, type DesignPalette } from "../api/design.api.js";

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
      .then((palette) => onPalette(palette))
      .catch(() => onPalette(undefined));
  };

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
