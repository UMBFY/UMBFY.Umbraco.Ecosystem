# Preview styles

> **Retired in 0.69.0** with the theme store: there are no draft theme revisions to preview. The Theme Designer previews Theme nodes live in the editor. Kept as history.

Draft CSS uses the same compiler as production but:

- Requires draft-edit authorization
- Uses `/assets/umbfy/previews/{previewId}/…`
- Never activates a public site pointer
- Uses `no-store` caching and `noindex`
- Remains isolated per preview id / theme

A draft cannot be served as the public active theme accidentally.
