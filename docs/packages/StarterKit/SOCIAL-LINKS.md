# Social Links

| Field | Value |
| --- | --- |
| Component id | `umbfy.component.social-links` |
| Element alias | `umbfySocialLink` |
| Purpose | Reusable social collection for Header, Footer, and contact |

## Item fields

| Field | Notes |
| --- | --- |
| Platform identifier | Common or custom string (not a fragile exhaustive enum) |
| Link | Via `UmbfyLink` |
| Accessible label | Required for icon-only presentation |
| Icon | Package/theme icon reference (no third-party icon scripts) |
| Display order | Ordered list |
| Open in new tab | Forces safe `rel` |
| Tracking | Optional approved metadata |

## Validation

- Unsafe URL schemes rejected
- External new-tab links get `rel="noopener noreferrer"`
- Invalid destinations omitted from markup

## Resolver

`ISocialLinkResolver` + `SocialLinkItem` / `ResolvedSocialLink`.

## Accessibility

Meaningful accessible names; do not rely on icon glyph alone.
