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
