# UMBFY Hub for Umbraco

Shared Umbraco backoffice home for installed UMBFY packages.

- NuGet: `UMBFY.Umbraco.Hub`
- Alias prefix: `UMBFY.Hub.`
- Static assets: `/App_Plugins/UMBFY.Hub/`
- Section: **UMBFY** (assign the section to user groups in Users)

UMBFY Hub discovers packages through the shared `IUmbfyPackage` registry. It never hard-codes sibling package names.

## Versioning

Hub `1.x` stays compatible with UMBFY packages `1.x` that use the Shared `IUmbfyPackage` / `IUmbfyPackageConfigurationProvider` contracts. Packages reference Shared for registry participation and install Hub as a NuGet dependency. Additive Hub UI and new package capabilities remain minor; breaking Shared contracts or Hub shell APIs require a major version.

## Dependencies

- Requires `UMBFY.Umbraco.Shared` (`[1.1.0,2.0.0)`).
- Every UMBFY package (Collaboration, Content Guard, Environment Manager, Media Order, Starter Kit) depends on Hub
  (`[1.0.0,2.0.0)`), so installing any of them installs Hub. Remove `UMBFY.Umbraco.Hub` last if you uninstall them all.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
