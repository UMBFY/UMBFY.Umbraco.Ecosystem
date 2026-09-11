# UMBFY Hub for Umbraco

Shared Umbraco backoffice home for installed UMBFY packages.

- NuGet: `UMBFY.Umbraco.Hub`
- Alias prefix: `UMBFY.Hub.`
- Static assets: `/App_Plugins/UMBFY.Hub/`
- Section: **UMBFY** (assign the section to user groups in Users)

UMBFY Hub discovers packages through the shared `IUmbfyPackage` registry. It never hard-codes sibling package names.

## Support / Feedback

Bugs, suggestions, and compatibility reports:

- https://github.com/UMBFY/UMBFY-Packages/issues
