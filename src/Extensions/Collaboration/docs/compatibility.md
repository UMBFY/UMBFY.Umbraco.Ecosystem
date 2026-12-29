# Compatibility

## Supported Umbraco versions

| Umbraco | Status |
| --- | --- |
| 17.x | Supported |
| 18.x | Supported |
| &lt; 17 | Not supported |
| ≥ 19 | Not supported (range ends at 19.0.0 exclusive) |

NuGet dependency range on `Umbraco.Cms.Core` / `Infrastructure` / `Web.Common`:

```text
[17.0.0, 19.0.0)
```

One package serves both 17.x and 18.x. Do not pin consumers to a single patch of Umbraco unless your host already does.

## Runtime

- Target framework aligns with current Umbraco 17/18 ecosystem hosts (`net10.0` in this repository).
- Consumers install the NuGet package only — no Node.js toolchain required.

## Validation

Distribution validation restores/builds disposable clean hosts against:

- Umbraco **17.9.0**
- Umbraco **18.4.0**

using the generated Collaboration nupkg (not a project reference). These are the pinned validation versions, not a claim that every minor/patch combination was individually tested. See the [release evidence](RELEASE-ARTIFACT.md).

## Known API notes

Umbraco 18 removed some `IContentService.GetById(Guid)` shapes. Collaboration uses `IContentServiceBase<T>` adapters to avoid `MissingMethodException` on U18 while remaining U17-compatible.
