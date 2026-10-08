# UMBFY.Umbraco.Shared

Shared abstractions for independently installable UMBFY Umbraco packages.

## What this package provides

- Package registry contracts (`IUmbfyPackage`, `IUmbfyPackageRegistry`)
- Configuration / diagnostics / health / support provider contracts
- Licensing entitlements SDK (signed license validation)
- Small helpers (`Ensure`, `OperationResult`)

## Install

```bash
dotnet add package UMBFY.Umbraco.Shared
```

Extension packages such as Environment Manager depend on this package automatically.

## Hub is optional

Registering a package with `AddUmbfyPackage<T>()` does **not** require `UMBFY.Umbraco.Hub`. Install Hub separately when you want the shared UMBFY backoffice shell.

## Versioning

`1.x` stays compatible with UMBFY packages that target Shared `1.x` contracts. Breaking contract changes require a major bump.
