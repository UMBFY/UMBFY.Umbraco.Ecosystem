# UMBFY.Umbraco.ContentStudio.AI.Abstractions

Portable contracts for Content Studio AI providers. Install this package only as a dependency of Content Studio or of a
provider package — it does not register providers by itself.

## Install a provider

```bash
dotnet add package UMBFY.Umbraco.ContentStudio
dotnet add package UMBFY.Umbraco.ContentStudio.AI.OpenAI   # example; separate package
```

Content Studio discovers registered providers through DI. With no provider package installed, inventory and health
features continue to work.

## Author a provider

1. Reference `UMBFY.Umbraco.ContentStudio.AI.Abstractions` (compatible major range).
2. Implement `IContentStudioAiProvider` and the capability interfaces you support.
3. Call `services.AddContentStudioAiProvider<TProvider>()` from an Umbraco composer.
4. Do **not** reference Content Studio core, sibling providers, Hub types or Starter Kit.
5. Never store credentials — Content Studio core owns connection secrets (M3.2.2).

Contract version: see `ContentStudioAiContractVersions.Current`.
