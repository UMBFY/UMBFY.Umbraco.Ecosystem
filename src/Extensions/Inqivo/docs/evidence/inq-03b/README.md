# INQ-03B — real-host full-width Form Studio evidence

Unmodified authenticated Playwright PNGs from fresh disposable SQLite validation hosts, synthetic permitted editors, Chromium desktop 1440×900. The initial width checks reproduced the narrow layout (Overview 821 px, empty Forms 443 px); the nested section-main shadow layout was the cause. The final runtime replaces that nested wrapper, leaving shared Hub layout unchanged. Both channels passed all five journeys, including the desktop width checks. At 1440 px the 300 px sidebar leaves 1140 px for the main view, with standard inner padding.

- Runtime commit: [cdf8a1679e0b688ffbec146f861f39f0173af357](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/commit/cdf8a1679e0b688ffbec146f861f39f0173af357)
- [Inqivo migrations (run 52569831453)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831453): passed.
- [Inqivo foundation (run 52569831544)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831544): passed.
- [CI (run 52569831446)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831446): passed.
- [Inqivo browser validation (run 52569831416)](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831416): passed.
- [inqivo-browser-umbraco-18 artifact 18166157194](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831416/artifacts/18166157194)
- [inqivo-browser-umbraco-17 artifact 18165703245](https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/actions/runs/52569831416/artifacts/18165703245)

| Screen | Umbraco 17 | Umbraco 18 |
| --- | --- | --- |
| Full-width Overview | [PNG](u17-overview.png) | [PNG](u18-overview.png) |
| Full-width empty Forms | [PNG](u17-forms-empty.png) | [PNG](u18-forms-empty.png) |
| Full-width Forms list | [PNG](u17-forms-list.png) | [PNG](u18-forms-list.png) |
| Visual builder | [PNG](u17-form-studio-builder.png) | [PNG](u18-form-studio-builder.png) |
| Design-only preview | [PNG](u17-form-studio-preview.png) | [PNG](u18-form-studio-preview.png) |
| Published version | [PNG](u17-form-studio-published.png) | [PNG](u18-form-studio-published.png) |

The full artifacts additionally contain archived and conflict screens and the permission/deep-link journeys. Preview width is intentionally limited for readability; the workspace fills the available area. Screenshots verify desktop layout, not mobile/responsive certification. The single-choice icon does not render in either channel; the labeled control remains usable. Icon polish belongs to the next UI slice.

Both original ZIP SHA-256 values matched GitHub's artifact digest before extraction. Original PNG SHA-256:

```text
6f627baeed4b68f180c19efb3c9cf171560c44f2b036d61ae58ba6cce79c0d44  u17-overview.png
e811aabfb9fb692216d30045bb238435d073d381f49203c0b059f4e6353a2c80  u17-forms-empty.png
35ec6a02b9451096087b54a92403033f7003d6d466d80cf7d111c9fe83a11a4d  u17-forms-list.png
fc57945ababe86970403b453fbe54b0b34efeae98485aa0c9cc9d936ed997cbd  u17-form-studio-builder.png
14a8fee004ec9fcaadf71a783e49ed5818bd190aef39e2204212c393925ff845  u17-form-studio-preview.png
bc20051de411cbded8a1f2a1960d2654f7a7d56591fb4b72c9df7fb4aaa64171  u17-form-studio-published.png
a44245e2e313e1582075ec6cf196038ab809429fdeec88a6a210bc7bb76505d3  u18-overview.png
e26095e2590b593dffe73b24eea792ac512df1b03d3a6fe74156ea4eac2f8d04  u18-forms-empty.png
4b6b513397b91834624e77ea9748e64a061d711484fb398ab3492f475993bce4  u18-forms-list.png
d41ea19d56b071d681205e6b7b26bbfca4e52f86d85870e12b63fe2ccb30f082  u18-form-studio-builder.png
3b3ffc159331d2c23a424e79f0346ee4cb056a6a7821a3ce42edf101aab70b1d  u18-form-studio-preview.png
a6f5ba998bec48a26690356f10828094ae86f32eb61182426445bb43b242dbd5  u18-form-studio-published.png
```
