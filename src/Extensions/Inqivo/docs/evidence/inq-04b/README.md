# INQ-04B — Real anonymous public Razor form evidence

Captured from the disposable Umbraco 17.9.0 / 18.4.0 project-reference validation hosts using Chromium, actual published pages and actual database-backed native SurfaceController submission. No production visitor data, mocked screen, generated image, browser trace, token or raw request body is included.

- Source implementation commit: `95d97c648a1ebc3354830899f0ecff6d2d443248`. [Browser run 52669820143](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52669820143): both channels passed all seven Playwright journeys, including the new published-form visitor journey.
- [Foundation run 52669820223](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52669820223): client validation and 66 unit + 1 compatibility test passed on each channel.
- [Database run 52669820148](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52669820148): 19 tests passed on each of U17/U18 × SQLite/SQL Server.
- Both downloaded browser ZIPs verified against their Actions artifact SHA-256 digests. All PNGs copied byte-for-byte; the independently captured U17/U18 screenshots are identical for this synthetic template.

| Screen | Umbraco 17 | Umbraco 18 | SHA-256 (both channels) |
| --- | --- | --- | --- |
| desktop | [U17](u17-public-form-desktop.png) | [U18](u18-public-form-desktop.png) | `67d641632a828932673ddfa16f1705549c45a2c4486786b259b70cf7fee80390` |
| mobile | [U17](u17-public-form-mobile.png) | [U18](u18-public-form-mobile.png) | `634b05ff36bc474beb4ceae27d04bcbb04312dd576d5893e133b2cbba9a1c49f` |
| validation | [U17](u17-public-form-validation.png) | [U18](u18-public-form-validation.png) | `b61ff0f030919e5a000c100af3e4a955731768cba94ee9b17e10b804f862480f` |
| success | [U17](u17-public-form-success.png) | [U18](u18-public-form-success.png) | `f0faf4ef84d2248c7823834661974ca362cc7442ccbcb43292be3229ba2c81c4` |

## Run artifacts

- U17: `inqivo-browser-umbraco-17`, artifact 18206523119, ZIP SHA-256 `50b6a67d8d192fcf93cddb2c2848589a711620b8658de85b5f7667b2b7a03370`.
- U18: `inqivo-browser-umbraco-18`, artifact 18207866587, ZIP SHA-256 `fefa26a261538e0e3e234f97f31303d0a403e83bd7e56a86b1f54f12e13bda8f`.

The evidence is tied to the source run/head above, not represented as a new capture from the following evidence-only/dependency metadata commit. It proves the real visitor journey on the opt-in validation host; a clean NuGet installation, distributed abuse protection and production deployment remain out of scope.
