# Multilingual websites

The Starter Kit supports two ways to run a website in more than one language.

| | One website per language | Languages in one website (opt-in) |
| --- | --- | --- |
| How | A separate Home per language, each with its own domain | Each page has a version per language under one Home |
| Setup | Nothing to change | `UMBFY:StarterKit:Multilingual:Enabled: true` |
| Translations linked | Header Language switcher links the websites | Umbraco's language variants; the switcher and `hreflang` follow them |
| Best for | Different content per market | The same site, translated |

## Turning on languages in one website

1. Set the option in `appsettings.json` and restart:

   ```json
   { "UMBFY": { "StarterKit": { "Multilingual": { "Enabled": true } } } }
   ```

   On the next start, the schema step makes Home, Page and Article and the SEO and Navigation compositions vary by culture (ADR-0023). The log line `UMBFY Starter Kit schema …|multilingual: success=True` confirms it.

   Existing content becomes the default language and renders the same as before.
2. Add the language: **Settings › Languages › Create**.
3. Give each language its address: **Content › your website › Culture and Hostnames**. For example, `example.com` for English and `example.com/da` for Danish.
4. Translate a page:
   - open it and switch the language at the top of the editor;
   - fill in the name, page content and SEO fields;
   - publish that language.

### What each language has, and what they share

| Per language | Shared |
| --- | --- |
| Page name, Page Content (all blocks), Page Title, Description, Extra Structured Data, Menu Title; an article's Summary, Article Text and Extra Blocks | Sharing Image, Hide From Search Engines and both sitemap switches, Page Type for Search Engines, Hide From Menu, Page Layout, Site Settings; an article's Publish Date and Header Image |

Website Settings, menus, header, footer and themes are shared by every language. A header or footer that has to differ per language is a separate menu node, picked from that language's pages, or a later release.

### What visitors and search engines get

- `<html lang>` is the page's language.
- A page published in two or more languages lists every version as `<link rel="alternate" hreflang="…">` in its head.
- `/sitemap.xml` lists each language's pages under that language's own URL.
- The header's **Language** item links the current page in each language, or that language's home page when the page is not translated.

### Turning it off

Turning the option off changes nothing: the pages keep varying by culture. Going back would merge every translation into one value, so the package never does it. Undoing it is a manual change of each document type in Umbraco.

### For developers

Code that writes Home, Page or Article values must pass a culture when the property varies. `SiteBuilder.CultureContent.SetValue` and `SetName` write to a given culture (the default language for new content) when the type varies, and invariantly when it does not.
