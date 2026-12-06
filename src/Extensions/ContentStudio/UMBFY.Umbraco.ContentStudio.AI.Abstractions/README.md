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

1. Reference `UMBFY.Umbraco.ContentStudio.AI.Abstractions` **≥ 0.3.1** (compatible major range; includes
   `AiProviderException` for non-retryable provider failures).
2. Implement `IContentStudioAiProvider` and the capability interfaces you support.
3. Call `services.AddContentStudioAiProvider<TProvider>()` from an Umbraco composer.
4. Do **not** reference Content Studio core, sibling providers, Hub types or Starter Kit.
5. Never store credentials — Content Studio core owns connection secrets (M3.2.2, gated by OD-04).

### Authentication modes

Advertise only modes you implement. Settings UI must only offer
`AiImplementedAuthenticationModes.ForConnectionConfiguration` until OAuth / Managed Identity packages ship:

| Mode | Status |
| --- | --- |
| `ApiKeyHeader`, `BearerToken`, `TrustedLocalEndpoint`, `None` | Implemented for connection configuration (after OD-04) |
| `OAuthAuthorizationCodePkce` | Foundation infrastructure only (M3.8B) — listed in `ForFoundationInfrastructure`, not in Settings until advertised |
| `DeviceAuthorization`, `ManagedIdentity`, `WorkloadIdentityFederation`, `ServiceAccount` | Reserved — do not show login buttons until a provider implements them |

Use `AiCredentialMaterial` (not a permanent single string) when resolving connections. Override `ToString` must never
emit secret values.

Contract version: see `ContentStudioAiContractVersions.Current`.
