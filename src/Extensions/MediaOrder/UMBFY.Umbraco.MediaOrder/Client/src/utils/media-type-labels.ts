/**
 * Friendly media type labels. The UI never shows raw aliases such as `umbracoMediaVectorGraphics`.
 * Built-in Umbraco types get curated labels; custom types use the name returned by the server; anything
 * else is humanised from its alias.
 */
export interface MediaTypeLabel {
  alias: string;
  name: string;
  icon?: string | null;
  isFolder?: boolean;
}

const BUILT_IN_LABELS: Record<string, { label: string; icon: string }> = {
  image: { label: "Image", icon: "icon-picture" },
  file: { label: "File", icon: "icon-document" },
  folder: { label: "Folder", icon: "icon-folder" },
  umbracomediavectorgraphics: { label: "SVG / Vector Image", icon: "icon-picture" },
  umbracomediavideo: { label: "Video", icon: "icon-video" },
  umbracomediaaudio: { label: "Audio", icon: "icon-sound-waves" },
  umbracomediaarticle: { label: "Document / Article", icon: "icon-article" },
};

export function humaniseAlias(alias: string): string {
  const trimmed = alias.replace(/^umbracoMedia/i, "").replace(/^umbraco/i, "");
  const words = trimmed
    .replace(/[_-]+/g, " ")
    .replace(/([a-z0-9])([A-Z])/g, "$1 $2")
    .trim();
  if (!words) {
    return "Media";
  }
  return words.charAt(0).toUpperCase() + words.slice(1);
}

export class MediaTypeLabels {
  #byAlias = new Map<string, MediaTypeLabel>();

  constructor(labels: MediaTypeLabel[] = []) {
    for (const label of labels) {
      this.#byAlias.set(label.alias.toLowerCase(), label);
    }
  }

  label(alias: string | null | undefined): string {
    if (!alias) {
      return "Unknown type";
    }
    const key = alias.toLowerCase();
    const builtIn = BUILT_IN_LABELS[key];
    if (builtIn) {
      return builtIn.label;
    }
    const server = this.#byAlias.get(key);
    if (server?.name && server.name !== alias) {
      return server.name;
    }
    return humaniseAlias(alias);
  }

  icon(alias: string | null | undefined): string {
    if (!alias) {
      return "icon-document";
    }
    const key = alias.toLowerCase();
    return BUILT_IN_LABELS[key]?.icon ?? this.#byAlias.get(key)?.icon ?? "icon-document";
  }

  isFolder(alias: string | null | undefined): boolean {
    if (!alias) {
      return false;
    }
    const key = alias.toLowerCase();
    return key === "folder" || this.#byAlias.get(key)?.isFolder === true;
  }
}

let shared: Promise<MediaTypeLabels> | undefined;

/** Loads media type names once per page load and shares them between views. */
export function loadMediaTypeLabels(
  fetchLabels: () => Promise<MediaTypeLabel[]>,
): Promise<MediaTypeLabels> {
  shared ??= fetchLabels()
    .then((labels) => new MediaTypeLabels(labels))
    .catch(() => {
      shared = undefined;
      return new MediaTypeLabels();
    });
  return shared;
}
