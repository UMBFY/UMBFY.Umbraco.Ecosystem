import { html, customElement, property, state, css, nothing } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import "@umbraco-cms/backoffice/media";
import type { UmbInputMediaElement } from "@umbraco-cms/backoffice/media";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { SCHEMA_VERSION } from "../shared/contracts.js";
import { editorStyles } from "../shared/styles.js";

export type MediaSourceKind = "none" | "image" | "video" | "youtube" | "vimeo";

export interface MediaSourceValue {
  schemaVersion: string;
  kind: MediaSourceKind;
  /** YouTube / Vimeo share URL (always text). Legacy image/video URLs also land here. */
  url?: string;
  alt?: string;
  /** Legacy poster URL when no posterKey. */
  posterUrl?: string;
  embedUrl?: string;
  /** Media library key for Image / Video file. */
  mediaKey?: string;
  /** Media library key for poster (Video file / YouTube / Vimeo). */
  posterKey?: string;
}

const DEFAULT: MediaSourceValue = { schemaVersion: SCHEMA_VERSION, kind: "none" };

const KINDS: Array<{ id: MediaSourceKind; title: string; help: string }> = [
  { id: "image", title: "Image", help: "Still image from the media library" },
  { id: "video", title: "Video file", help: "Local .mp4 / .webm from Media" },
  { id: "youtube", title: "YouTube", help: "YouTube watch or share link" },
  { id: "vimeo", title: "Vimeo", help: "Vimeo page or player link" },
];

/**
 * Typed media for Hero (and similar): Image / Video file use the media picker; YouTube / Vimeo take a
 * share URL plus an optional poster from Media (server falls back to the provider cover when empty).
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
        url: kind === "youtube" || kind === "vimeo" ? this._value.url ?? "" : "",
        alt: this._value.alt ?? "",
        mediaKey: kind === "image" || kind === "video" ? this._value.mediaKey : undefined,
        posterKey: kind === "video" || kind === "youtube" || kind === "vimeo" ? this._value.posterKey : undefined,
      };
    }
    this.dispatchEvent(new UmbChangeEvent());
  }

  #mediaPicker(label: string, key: string | undefined, onChange: (key: string | undefined) => void, help: string) {
    return html`
      <div class="field">
        <span class="label">${label}</span>
        <umb-input-media
          max="1"
          ?readonly=${this.readonly}
          .selection=${key ? [key] : []}
          @change=${(e: Event) =>
            onChange(((e.target as UmbInputMediaElement).selection ?? [])[0] || undefined)}
        ></umb-input-media>
        <span class="hint">${help}</span>
      </div>
    `;
  }

  override render() {
    const kind = this._value.kind;
    return html`
      <div class="sk-editor">
        <p class="sk-help">Pick one media type. Click again to clear. Image and video open the media picker; YouTube / Vimeo need a share link (poster optional — cover image is used when empty).</p>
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
    return html`
      <div class="fields">
        ${kind === "image"
          ? this.#mediaPicker(
              "Image",
              this._value.mediaKey,
              (mediaKey) => this.#commit({ mediaKey, url: undefined }),
              "Pick an image from the media library.",
            )
          : nothing}
        ${kind === "video"
          ? this.#mediaPicker(
              "Video file",
              this._value.mediaKey,
              (mediaKey) => this.#commit({ mediaKey, url: undefined }),
              "Pick a .mp4 or .webm file from Media.",
            )
          : nothing}
        ${kind === "youtube" || kind === "vimeo"
          ? html`<label class="field">
              <span class="label">${kind === "youtube" ? "YouTube URL" : "Vimeo URL"}</span>
              <input
                class="sk-input"
                type="url"
                ?disabled=${this.readonly}
                .value=${this._value.url ?? ""}
                placeholder="https://…"
                @input=${(e: Event) => this.#commit({ url: (e.target as HTMLInputElement).value })}
              />
              <span class="hint">Full https link to the video page.</span>
            </label>`
          : nothing}
        ${kind === "image" || kind === "video"
          ? html`<label class="field">
              <span class="label">Alt text</span>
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
          ? this.#mediaPicker(
              "Poster image (optional)",
              this._value.posterKey,
              (posterKey) => this.#commit({ posterKey, posterUrl: undefined }),
              kind === "video"
                ? "Shown before the file plays. Optional."
                : "Shown before play. If empty, the provider cover image is used when available.",
            )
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
      .field {
        display: grid;
        gap: 0.25rem;
      }
      .label {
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
    mediaKey: typeof o.mediaKey === "string" && o.mediaKey.length > 0 ? o.mediaKey : undefined,
    posterKey: typeof o.posterKey === "string" && o.posterKey.length > 0 ? o.posterKey : undefined,
  };
}

export default UmbfySkMediaSourceElement;

declare global {
  interface HTMLElementTagNameMap {
    "umbfy-sk-media-source": UmbfySkMediaSourceElement;
  }
}
