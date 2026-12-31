import { html } from "@umbraco-cms/backoffice/external/lit";
import { packageIconSrc, packageInitials } from "../api/dashboard.js";

/** If the icon file is missing, swap it for the initials rendered next to it. */
function showInitials(event: Event): void {
  const img = event.currentTarget as HTMLImageElement;
  img.hidden = true;
  (img.nextElementSibling as HTMLElement | null)?.removeAttribute("hidden");
}

/**
 * A package's brand icon, or its initials when it has none (or the file fails to load). `className` is the
 * element's own icon class; the initials also get `${className}--initials`. Decorative: the package name is
 * always written next to it.
 */
export function packageIcon(name: string, icon: string | null | undefined, className: string) {
  const initials = (hidden: boolean) =>
    html`<span class="${className} ${className}--initials" aria-hidden="true" ?hidden=${hidden}>${packageInitials(name)}</span>`;
  const src = packageIconSrc(icon);
  if (!src) return initials(false);
  return html`<img class=${className} src=${src} alt="" aria-hidden="true" loading="lazy" @error=${showInitials} />${initials(true)}`;
}
