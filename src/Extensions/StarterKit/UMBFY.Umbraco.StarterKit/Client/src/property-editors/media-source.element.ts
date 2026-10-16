import { html, customElement, property, state, css, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";

export type MediaSourceKind = "none" | "image" | "video" | "youtube" | "vimeo";

export interface MediaSourceValue {
  schemaVersion: string;
  kind: MediaSourceKind;
  url?: string;
  alt?: string;
  posterUrl?: string;
  embedUrl?: string;
}

const DEFAULT: MediaSourceValue = { schemaVersion: SCHEMA_VERSION, kind: "none" };

const KINDS: Array<{ id: MediaSourceKind; title: string; help: string }> = [
  { id: "image", title: "Image", help: "Still image from the media library URL" },
  { id: "video", title: "Video file", help: "Site-relative .mp4 or .webm" },
  { id: "youtube", title: "YouTube", help: "YouTube watch or share link" },
  { id: "vimeo", title: "Vimeo", help: "Vimeo page or player link" },
];

/**
 * Typed media for Hero (and similar): pick Image / Video file / YouTube / Vimeo, then the fields
 * that kind needs. Stored as Plain.Json. Click the selected card again to clear.
 */
@customElement("umbfy-sk-media-source")
export class UmbfySkMediaSourceElement extends UmbLitElement {
  @property({ attribute: false })
  public set value(raw: unknown) {
    this._value = normalize(raw);
  }

  public get value(): MediaSourceValue | undefined {
    return this._value.kind === "none" ? undefined : this._value;
  }

  @property({ type: Boolean, reflect: true })
  public readonly = false;

  @state() private _value: MediaSourceValue = { ...DEFAULT };

  #commit(patch: Partial<MediaSourceValue>): void {
    if (this.readonly) return;
    this._value = { ...this._value, ...patch, schemaVersion: SCHEMA_VERSION };
    this.dispatchEvent(new UmbChangeEvent());
  }

  #toggle(kind: MediaSourceKind): void {
    if (this.readonly) return;
    if (this._value.kind === kind) {
      this._value = { ...DEFAULT };
    } else {
      this._value = {
        ...DEFAULT,
        kind,
        url: this._value.kind === kind ? this._value.url : "",
        alt: this._value.alt ?? "",
        posterUrl: this._value.posterUrl ?? "",
      };
    }
    this.dispatchEvent(new UmbChangeEvent());
  }

  override render() {
    const kind = this._value.kind;
    return html`
      <div class="sk-editor">
        <p class="sk-help">Pick one media type. Click again to clear. Image and video file use a URL from Media (copy link); YouTube / Vimeo accept a normal share link.</p>
        <div class="grid" role="group" aria-label="Media type">
          ${KINDS.map((k) => {
            const checked = kind === k.id;
            return html`
              <button
                type="button"
                role="checkbox"
                aria-checked=${checked ? "true" : "false"}
                class="card ${checked ? "is-selected" : ""}"
                ?disabled=${this.readonly}
                @click=${() => this.#toggle(k.id)}
              >
                <strong>${k.title}</strong>
                <span class="meta">${k.help}</span>
              </button>
            `;
          })}
        </div>
        ${kind === "none"
          ? html`<p class="sk-help tip">No media — the hero shows text and buttons only.</p>`
          : this.#fields(kind)}
      </div>
    `;
  }

  #fields(kind: MediaSourceKind) {
    const urlLabel =
      kind === "image"
        ? "Image URL"
        : kind === "video"
          ? "Video file URL"
          : kind === "youtube"
            ? "YouTube URL"
            : "Vimeo URL";
    const urlHelp =
      kind === "image"
        ? "Paste the media URL (Media › … › Copy link), or a site-relative path."
        : kind === "video"
          ? "Site-relative path ending in .mp4 or .webm, e.g. /media/….mp4"
          : "Full https link to the video page.";

    return html`
      <div class="fields">
        <label>
          <span>${urlLabel}</span>
          <input
            class="sk-input"
            type="url"
            ?disabled=${this.readonly}
            .value=${this._value.url ?? ""}
            placeholder=${kind === "video" ? "/media/…" : "https://…"}
            @input=${(e: Event) => this.#commit({ url: (e.target as HTMLInputElement).value })}
          />
          <span class="hint">${urlHelp}</span>
        </label>
        ${kind === "image" || kind === "video"
          ? html`<label>
              <span>Alt text</span>
              <input
                class="sk-input"
                type="text"
                ?disabled=${this.readonly}
                .value=${this._value.alt ?? ""}
                @input=${(e: Event) => this.#commit({ alt: (e.target as HTMLInputElement).value })}
              />
            </label>`
          : nothing}
        ${kind === "video" || kind === "youtube" || kind === "vimeo"
          ? html`<label>
              <span>Poster image URL (optional)</span>
              <input
                class="sk-input"
                type="url"
                ?disabled=${this.readonly}
                .value=${this._value.posterUrl ?? ""}
                placeholder="/media/… or https://…"
                @input=${(e: Event) => this.#commit({ posterUrl: (e.target as HTMLInputElement).value })}
              />
            </label>`
          : nothing}
      </div>
    `;
  }

  static override styles = [
    editorStyles,
    css`
      .grid {
        display: grid;
        grid-template-columns: repeat(auto-fill, minmax(8.5rem, 1fr));
        gap: var(--uui-size-space-3);
      }
      .card {
        display: flex;
        flex-direction: column;
        gap: 0.3rem;
        text-align: left;
        border: 1px solid var(--uui-color-border);
        border-radius: 10px;
        background: var(--uui-color-surface);
        padding: var(--uui-size-space-3);
        cursor: pointer;
        font: inherit;
        color: inherit;
      }
      .card:hover {
        border-color: var(--uui-color-border-emphasis);
      }
      .card.is-selected {
        border-color: var(--uui-color-selected);
        box-shadow: 0 0 0 1px var(--uui-color-selected);
      }
      .meta {
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
        line-height: 1.35;
      }
      .fields {
        display: grid;
        gap: var(--uui-size-space-3);
      }
      .fields label {
        display: grid;
        gap: 0.25rem;
        font-weight: 600;
      }
      .sk-input {
        width: 100%;
        box-sizing: border-box;
        border: 1px solid var(--uui-color-border);
        border-radius: var(--uui-border-radius);
        padding: var(--uui-size-space-2) var(--uui-size-space-3);
        font: inherit;
        font-weight: 400;
        background: var(--uui-color-surface);
        color: inherit;
      }
      .hint {
        font-weight: 400;
        font-size: var(--uui-type-small-size);
        color: var(--uui-color-text-alt);
      }
      .tip {
        margin: 0;
      }
    `,
  ];
}

function normalize(raw: unknown): MediaSourceValue {
  if (!raw || typeof raw !== "object") return { ...DEFAULT };
  const o = raw as MediaSourceValue;
  const allowed = ["image", "video", "youtube", "vimeo"] as const;
  const kind: MediaSourceKind = allowed.includes(o.kind as (typeof allowed)[number])
    ? (o.kind as (typeof allowed)[number])
    : "none";
  return {
    schemaVersion: SCHEMA_VERSION,
    kind,
    url: typeof o.url === "string" ? o.url : "",
    alt: typeof o.alt === "string" ? o.alt : "",
    posterUrl: typeof o.posterUrl === "string" ? o.posterUrl : "",
    embedUrl: typeof o.embedUrl === "string" ? o.embedUrl : "",
  };
}

export default UmbfySkMediaSourceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-media-source": UmbfySkMediaSourceElement;
  }
}
