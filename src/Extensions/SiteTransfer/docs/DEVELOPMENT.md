# Site Transfer development setup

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
npm run build --workspace @umbfy/umbraco-site-transfer
dotnet restore UMBFY.Umbraco.Ecosystem.sln
dotnet build src/Extensions/SiteTransfer/UMBFY.Umbraco.SiteTransfer/UMBFY.Umbraco.SiteTransfer.csproj -c Release
dotnet test src/Extensions/SiteTransfer/tests/UMBFY.Umbraco.SiteTransfer.Tests/UMBFY.Umbraco.SiteTransfer.Tests.csproj -c Release
```

## Pack

```bash
pwsh ./scripts/Pack-Extension.ps1 -Name SiteTransfer
pwsh ./scripts/Validate-Package.ps1 -Name SiteTransfer
```

## ENV-01 local connectivity notes

Configure each validation host with a distinct `UMBFY:SiteTransfer:LocalIdentity` and `RemoteApiKey` (user-secrets or environment variables). Point a registered environment endpoint at the peer site root (for example `https://localhost:44372`) and use `ApiKey` authentication matching the peer `RemoteApiKey`.

Remote protocol paths:

```text
GET /umbraco/umbfy/site-transfer/v1/identity
GET /umbraco/umbfy/site-transfer/v1/health
GET /umbraco/umbfy/site-transfer/v1/capabilities
```

ENV-01 does not mutate remote environments.

