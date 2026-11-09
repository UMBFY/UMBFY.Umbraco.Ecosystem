# CDN and HTTP caching

## Immutable CSS

`Cache-Control: public, max-age=31536000, immutable`  
ETag derived from content SHA-256. Content-Type `text/css; charset=utf-8`.

URL shape: `/assets/umbfy/themes/umbfy-theme.{sha16}.css`

## Preview CSS

`Cache-Control: private, no-store` + `X-Robots-Tag: noindex`  
Authorization required (`PreviewAssetAccessPolicy`).

## CDN base URL

Set `AssetPublicBaseUrl` to an absolute `https://` origin (e.g. Azure Front Door). Paths are joined safely; userinfo and open redirects are rejected. New hashed filenames avoid purge storms.

Sample (no credentials):

```json
{ "UMBFY": { "StarterKit": { "AssetPublicBaseUrl": "https://assets.contoso.example/" } } }
```
