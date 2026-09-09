# New extension

```powershell
.\scripts\New-Extension.ps1 -Name ContentPresence
```

The script creates:

- `src/Extensions/<Name>/UMBFY.Umbraco.<Name>` Razor Class Library
- Lit/TypeScript/Vite client
- xUnit tests
- README, CHANGELOG, Marketplace metadata
- a project reference from `UMBFY.Umbraco.Web`
- solution entries

Then:

```powershell
npm install
.\scripts\Build-Ecosystem.ps1
.\scripts\Pack-Extension.ps1 -Name ContentPresence
.\scripts\Validate-Package.ps1 -Name ContentPresence
```

Keep package-specific logic inside the extension. Use Shared only when more than one package needs the same helper. Never depend on Web, Core, or another extension.

Scaffolded `umbraco-marketplace.json` sets `IssueTrackerUrl` to `https://github.com/UMBFY/UMBFY-Packages/issues`, and the package README includes a Support section pointing at the same tracker. Keep those aligned for every new package (see [SUPPORT.md](../publishing/SUPPORT.md)).
