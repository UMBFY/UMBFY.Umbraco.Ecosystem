---
name: starterkit-schema
description: Rules for changing Starter Kit document types, element types, data types, compositions or Block Grid configuration so existing customer sites upgrade safely. Use whenever editing src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema or SiteBuilder schema/alias files.
---

# Starter Kit schema changes (ADR-0011)

## How upgrades run

`Composers/StarterKitSchemaStartupHandler.cs` runs the installer at startup **only when the stamp changes**:
`ComponentSchemaAliases.SchemaInstallerVersion | SiteBuilderAliases.SchemaVersion | <package Version>` (+ `|demo`).
Only on the SchedulingPublisher/Single server; failures are logged and retried next start.

**Consequence:** a schema change reaches existing installs only in a build whose stamp differs. Ship schema changes
with a package `<Version>` bump (`UMBFY.Umbraco.StarterKit.csproj`) in the release that carries them. Bumping the
schema constants is only needed when you want a re-run without a version bump; tests pin them
(`grep -rn "starter-kit-component-schema-v\|starter-kit-site-builder-v" src/Extensions/StarterKit/tests`).

## Rules

1. **Keys are forever.** New items get new fixed GUIDs; never change or reuse a shipped key or alias.
2. **Add, don't remove.** New properties: `EnsureMissingPropertiesAsync(type, [Prop(...)], ct)`. Properties are never
   deleted or renamed by an upgrade. Readers keep falling back to legacy aliases.
3. **Change a property's editor** with `RepointPropertyAsync(typeKey, alias, newDataType, [expectedOldDataTypeKey], created, ct)`:
   it only moves properties still on the package's old data type (a site's own choice wins) and must be called
   **after** any save of the same type in that step. Old and new data types must share value storage
   (e.g. TrueFalse → `ToggleOnDataTypeKey`, both integer).
4. **Fresh install and upgrade both go through the same code.** Write steps so they are no-ops when already applied.
5. **Package-owned metadata** (labels, help text, dropdown items, block names/icons) is reconciled in place; a name an
   agency changed (no longer starting with "UMBFY ") is kept.
6. **Retiring** a type/data type is a dedicated clean-up step that proves nothing uses it (see SK-10 in the changelog).
7. Settings tabs are always Design / Layout / Responsive / Advanced (`ReconcileSettingsTabsAsync`); content tab order
   comes from `ContentTabLayouts`.
8. Shared compositions: Block Heading (`heading`), Block Actions (`buttons`), Block Chrome (`background`, `spacing`,
   `responsive`). Attach via the target lists in `…ElementCompositions.cs`, never duplicate those properties.
   Intro (`showIntro`), Intro Text (`description`, 0.105) and Outro (`showOutro`, `outroHeading`, `outroDescription`,
   `outroButtons`) complete a section's Content tab, which is grouped Intro / Content / Outro
   (`ArrangeContentGroupsAsync`, runs last); `ReconcileTabsAsync` leaves fields already in a `content/*` group.

## Verify on a real database

After `dotnet build`, start a host that already has data (upgrade path) and one fresh (install path). Then query the
schema, e.g. on SQLite:

```sql
select ct.alias, pt.Alias, n.text
from cmsPropertyType pt
join cmsContentType ct on ct.nodeId = pt.contentTypeId
join umbracoNode n on n.id = pt.dataTypeId
where ct.alias in ('umbfy<Name>', 'umbfy<Name>Settings') order by ct.alias, pt.sortOrder;
-- compositions
select c.alias, p.alias from cmsContentType2ContentType x
join cmsContentType c on c.nodeId = x.childContentTypeId
join cmsContentType p on p.nodeId = x.parentContentTypeId where c.alias like 'umbfy<Name>%';
```

The startup log line `UMBFY Starter Kit schema {Version}: success=… created=… skipped=…` confirms the run.
