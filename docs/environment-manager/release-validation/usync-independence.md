# uSync independence

## Package dependency

`UMBFY.Umbraco.EnvironmentManager.csproj` does **not** reference uSync or Jumoo packages.

## Runtime

ENV-15 `proof/mutation-coverage` asserts no loaded assembly name contains `uSync` or `Jumoo` during disposable live validation.

## Tests

`USyncIndependenceTests` verifies MutationSupportMatrix support for core kinds without uSync.

## Claim boundary

Environment Manager provides governed schema promotion for declared supported artifacts. It does **not** claim full uSync feature parity (content/media sync, full filesystem serialization, etc.).
