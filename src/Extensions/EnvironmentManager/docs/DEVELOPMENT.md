# Environment Manager development setup

## Branch workflow

Authoritative package branch: `feature/environment-manager`

Short-lived ENV phase branches must:

1. branch from `feature/environment-manager`
2. contain only that phase's work
3. open PRs against `feature/environment-manager`
4. never target `develop` or `main` until the complete package is validated

## Local build

```bash
npm ci
npm run build --workspace @umbfy/umbraco-environment-manager
dotnet restore UMBFY.Umbraco.Ecosystem.sln
dotnet build src/Extensions/EnvironmentManager/UMBFY.Umbraco.EnvironmentManager/UMBFY.Umbraco.EnvironmentManager.csproj -c Release
dotnet test src/Extensions/EnvironmentManager/tests/UMBFY.Umbraco.EnvironmentManager.Tests/UMBFY.Umbraco.EnvironmentManager.Tests.csproj -c Release
```

## Pack

```bash
pwsh ./scripts/Pack-Extension.ps1 -Name EnvironmentManager
pwsh ./scripts/Validate-Package.ps1 -Name EnvironmentManager
```

## ENV-01 local connectivity notes

Configure each validation host with a distinct `UMBFY:EnvironmentManager:LocalIdentity` and `RemoteApiKey` (user-secrets or environment variables). Point a registered environment endpoint at the peer site root (for example `https://localhost:44372`) and use `ApiKey` authentication matching the peer `RemoteApiKey`.

Remote protocol paths:

```text
GET /umbraco/umbfy/environment-manager/v1/identity
GET /umbraco/umbfy/environment-manager/v1/health
GET /umbraco/umbfy/environment-manager/v1/capabilities
```

ENV-01 does not mutate remote environments.

