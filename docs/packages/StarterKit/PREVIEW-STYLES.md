# Preview styles

Draft CSS uses the same compiler as production but:

- Requires draft-edit authorization
- Uses `/assets/umbfy/previews/{previewId}/…`
- Never activates a public site pointer
- Uses `no-store` caching and `noindex`
- Remains isolated per preview id / theme

A draft cannot be served as the public active theme accidentally.
