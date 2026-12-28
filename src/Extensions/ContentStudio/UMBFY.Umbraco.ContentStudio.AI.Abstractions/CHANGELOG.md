# Changelog

## Unreleased

- Add the optional `AiProviderDescriptor.FixedEndpoint`: the setup then asks for a key and no address.
- Add `AiModelDescriptor.Billing` (`AiModelBilling`) and `AiModelDescriptor.Price` (`AiModelPrice`), both optional. Set them
  only from what the service reports, or from a fact about the whole service. The tags `image` and `other` are now known.
- Add `AddContentStudioAiProviderHost` and `AiProviderHost`: a provider package declares the fixed public host of its service.
- Add `AiProviderQuota.IsExhausted`, which tells "no credit left" from "too busy" in an HTTP 429 answer.
- Add the optional `IAiImageGenerator` capability with `AiImageGenerationRequest`, `AiImageGenerationResult` and
  `AiImageShape`. A provider marks an image call with `AiImageResponse.IsImageCall`, so that core allows a larger answer.
- `IAiImageGenerator.ImageModelSettingId` names the setting with the picture model. Content Studio sets it for each job.
- Provider contract version **1.3** (additive; providers built for 1.x keep working).

## 0.3.1

- Add `AiProviderException` carrying a closed `AiProviderError` so core executors can treat
  non-retryable provider failures (including OpenAI strict schema rejection) without referencing a
  concrete provider package.
- Provider contract version remains **1.2** (additive / backward-compatible within major 1).

## 0.3.0

- Add `AiOAuthConnectionStatus` and `AiOAuthCredentialMaterial` for provider-independent OAuth PKCE credentials (redacted
  `ToString`).
- Extend `AiProviderCapabilities` with `OAuthAuthorizationCodePkce` and `UnattendedSubscriptionInference` (default false).
- Add `AiImplementedAuthenticationModes.ForFoundationInfrastructure` and `IsSupportedByFoundation` (Settings still omits
  OAuth until product advertises it).
- Contract version `1.2`.

## 0.2.0

- Expand `AiAuthenticationMode` for OAuth PKCE, device authorization, Managed Identity, WIF, service account and
  trusted local endpoints (append-only).
- Add typed `AiCredentialMaterial` hierarchy and redacted `ToString` overrides so connections are not permanently
  limited to a single API-key string.
- `AiResolvedConnection` accepts optional `CredentialMaterial` and redacts secrets in `ToString`.
- `AiImplementedAuthenticationModes` lists modes safe to advertise in Settings until OAuth/enterprise flows ship.
- Contract version `1.1` (major still 1).

## 0.1.0

- Initial portable contracts: provider identity, descriptors, capabilities, configuration fields, model descriptors,
  connection testing, text and structured generation request/response shapes, usage, cost-estimate availability,
  cancellation, normalised errors, and DI registration helpers.
- No vendor SDKs, credentials or Umbraco content APIs.
