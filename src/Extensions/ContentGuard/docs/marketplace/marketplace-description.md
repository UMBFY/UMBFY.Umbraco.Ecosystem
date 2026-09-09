# UMBFY Content Guard

Protect your Umbraco content before changes cause broken references.

UMBFY Content Guard helps editors and agencies understand where content is used, prevent unsafe deletion and publishing, monitor site-wide Content Health, validate multilingual references, and analyze change impact.

## What it does

- See where Content and Media are used
- Prevent unsafe deletion of referenced items
- Protect publishing from invalid dependencies
- Monitor site-wide Content Health
- Validate multilingual references and language fallbacks
- Analyze inbound and outbound impact
- Automatically index existing content after installation

## Supported references

- Content Picker
- Media references
- Multi URL Picker internal links
- Rich Text Editor internal links
- Nested Block Grid references (where Umbraco storage exposes them)

## Compatibility

- Umbraco 17
- Umbraco 18

## Authorization-aware

Restricted relationships can still influence protection decisions without disclosing restricted content to unauthorized editors.

## Existing sites

After install, Content Guard initializes and rebuilds its dependency index automatically. Existing content does not need to be manually re-saved. Health and guards may show Initializing/Rebuilding until the index is Ready.
