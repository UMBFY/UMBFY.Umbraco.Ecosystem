# Package icons

One icon system for every UMBFY package: the same navy tile and the teal hexagon ring of the UMBFY mark, with a
white glyph inside the ring that says what the package does. The Hub keeps the mark's own "U".

![Every package icon, large and at 32 px](preview.png)

| Package | Glyph |
| --- | --- |
| Hub | the UMBFY "U" |
| Starter Kit | a web page built from blocks |
| Content Guard | a shield with a check |
| Collaboration | two editors |
| Site Transfer | two opposite arrows |
| Media Order | stacked images and a sort arrow |
| Property Rules | two toggles |
| Content Studio | a pen and a spark |

## Rebuild

```bash
python3 tools/package-icons/generate.py           # writes svg/*.svg from the brand mark
node tools/package-icons/render.mjs                # writes each package's 512 px icon.png (its NuGet PackageIcon)
node tools/package-icons/render.mjs --preview      # writes preview.png
```

The ring and the "U" are read from `src/Ecosystem/UMBFY.Ecosystem.Ui/wwwroot/brand/favicon.svg`, so the icons follow
the brand mark. Colours are the brand navy `#071B30` and teal `#008F98`, with `#3CC7CE` for a glyph's accent.

## A new package

Add a glyph to `GLYPHS` in `generate.py` under the package's folder name (`src/Extensions/<Name>`), drawn in a
100 x 100 box with the `LINE` style, then run both commands. Keep it to one idea, readable at 32 px.
