# Intro and outro rules

Every headed block has a **Show intro** switch, and most have **Show outro**. They govern the rendered page:
with the intro off nothing is written where the heading and its text would go, and the values stay stored.

They do not govern the backoffice. Umbraco 17 and 18 have no conditional visibility for content properties —
there is no `visibleWhen`, and the `Umb.Condition.*` list is for extension manifests, not for hiding one
property on another property's value — so the heading, its text and the whole outro stay on screen whether the
switches are on or off. An editor who turns the intro off still sees the fields it turned off.

[UMBFY Property Rules](../PropertyRules/README.md) (free, MIT, standalone, no Hub and no licence key) adds
exactly that: show, hide, disable or conditionally require any property on the values of others, configured in
the backoffice and enforced again at publish. This package writes the rules for it.

## Turning it on

1. Install Property Rules on the site:

   ```bash
   dotnet add package UMBFY.Umbraco.PropertyRules
   ```

   It creates its two tables on first boot. Nothing else is required, and nothing else changes.

2. Fetch the rules for this site, signed in as an administrator:

   ```
   GET /umbraco/management/api/v1/umbfy/starter-kit/property-rules
   ```

   The answer is Property Rules' own import document, built from the element types this site has. Save it as a
   file.

3. Import it under **Settings → Property Rules → Import**. The import is a dry run until you confirm it, so you
   see the plan — which rules would be created, which skipped — before anything is written.

That is the whole change. Two rules per headed element type, and two on the Theme (0.105):

| Rule | When | Then | Otherwise |
| --- | --- | --- | --- |
| Intro | `showIntro` is explicitly turned off (`equals false`) | hide `heading` and `description` (or `introduction`) | show them |
| Outro | `showOutro` is ticked | show `outroHeading`, `outroDescription`, `outroButtons` | hide all three |
| Heading font (Theme) | `fontHeadingId` is `custom` ("Your own font") | show `fontHeadingName`, `fontHeadingCategory`, `fontHeadingFiles` | hide all three |
| Body font (Theme) | `fontBodyId` is `custom` | show `fontBodyName`, `fontBodyCategory`, `fontBodyFiles` | hide all three |

Nothing is made required and nothing is made read-only: the rules govern what is on screen and nothing else, so
a block whose intro is off still publishes, and hiding a field never clears it.

## Why the Starter Kit does not do this itself

Packages in this repository never reference each other (ADR-0002), so the Starter Kit does not reference
Property Rules, does not install it, does not write its tables and does nothing differently when it is absent.
It writes a payload; an administrator imports it. That is also what makes the change theirs: the rules are
ordinary rules afterwards, editable, removable, and visible next to any others on the content type.

Why the intro rule reads "turned off" rather than "ticked": **Show intro** is on unless turned off, so a block
nobody has opened since it arrived stores nothing for it, and Property Rules reads an empty value as not ticked.
"Ticked → show" would hide the heading of every such block while its switch showed on. "Equals false" never
matches an empty value, so those blocks keep their heading, and only an editor's own off hides it. **Show outro**
is off by default, so "ticked → show" is right for it.

## Where the fields sit (0.105)

A section's Content tab has three groups: **Intro** (Show intro, Heading, and the text under it), **Content** and
**Outro** (Show outro, Outro heading, Outro text, Outro buttons). The text under the heading comes from the shared
**UMBFY Block Intro Text** composition, so the rules target that composition's `description` on every section.

## Re-importing

**After upgrading to 0.105, import again with Overwrite.** The upgrade moves each section's `description` into
the Intro Text composition, which gives it a new property key; rules from an earlier file point at the old key.

Each rule's id is derived from the element type and the part, so the file always carries the same two ids for
the same element. Importing it again updates those two rules rather than adding another pair — and if an
administrator has edited one since, the import skips it and says so, unless they ask for an overwrite.

A site that installs new Starter Kit components later fetches the file again: it then carries rules for those
element types as well, and the import reports the new ones as created and the rest as already present.

## What this does not do

- It is not access control. A hidden field is hidden in the editor; the value is still in the database and
  still in the Delivery API if that is enabled.
- It does not change rendering. `showIntro` and `showOutro` already did that, with or without these rules.
- It does not hide a field on an element type this site does not have, and it never names a field an element
  does not have: those rules are left out, so the import resolves every reference.
