# Starter Kit 1.0.0-rc.3: does every backoffice option reach the website?

Run 2026-12-29 on two clean installs of the **nuget.org packages** (not this repository's build):
Starter Kit 1.0.0-rc.3, Hub 1.1.1, Shared 1.2.0, SQLite, the Northwind Studio starter site with the Component Showcase.

| Site | Umbraco | Documents | Element and document types | Data types |
| --- | --- | ---: | ---: | ---: |
| Site17 | 17.9.0 | 72 | 112 | 214 |
| Site18 | 18.4.0 | 72 | 112 | 214 |

## Method

For every property of every UMBFY document and element type, a script changed one value at a time through the
Management API (the same calls the backoffice makes), published, fetched the page and compared it with the original
render, then put the document back.

- **Choices** (dropdowns, radio lists, toggles, the Choice editor): every value the data type offers, parsed the way the
  backoffice parses it.
- **Text fields**: a unique marker, searched for in the page (also lower-cased, for fields rendered in capitals).
- **UMBFY editors** (Heading, Text Style, Layout, Spacing, Background, Component Design, Responsive, Grid Layout): every
  option of every field, with any option it depends on set first (e.g. motion timing needs an animation).
- **Blocks**: tested on the richest instance of each block type across the site, on the page it renders on.
- **Site-wide documents** (Site Settings, Header, Footer, Theme): checked on Home, About, Contact, an Icon List page, an
  article, the 404 page and the published UMBFY CSS and JavaScript.
- Volatile output is ignored: nonces, anti-forgery tokens, countdown digits, JSON-LD and Open Graph dates.
- Pages fetched straight after a publish on Umbraco 17 can still be the previous render; affected results were rerun
  with a 2–2.5 s wait. Every document was verified restored at the end (0 of 72 differ on both sites).

## Results

| Result | Umbraco 17.9.0 | Umbraco 18.4.0 |
| --- | ---: | ---: |
| VERIFIED | 3795 | 3795 |
| NOT EXERCISED | 167 | 167 |
| By design | 104 | 104 |
| Default value | 96 | 96 |
| Depends on content | 46 | 46 |
| Not offered | 37 | 37 |
| Depends on settings | 13 | 13 |
| Needs a connection | 11 | 11 |
| Not checkable here | 8 | 8 |
| Backoffice only | 8 | 8 |
| Same output / checked separately | 8 | 8 |
| Not page output | 4 | 4 |
| DEFECT (fixed) | 3 | 3 |
| Needs valid input | 2 | 2 |
| **Total value changes** | **4302** | **4302** |

**VERIFIED** means the page changed after the change, and changed back after the document was restored. Every other
row was checked against the code and configuration; none hides a defect except the one below. The two channels agree on every option.

### Defect found and fixed

**Countdown › Units** offered seven choices, three of them broken. Its labels contained commas ("Days, hours, minutes and
seconds"), and the Choice editor splits its list on commas, so editors saw "Days" twice plus "hours",
"minutes and seconds" and "hours and minutes". Choosing one of those stored a value the countdown does not know, and it
rendered every unit. Fixed in this change: the labels no longer contain commas (Days to seconds, Days to minutes,
Days and hours, Days only), and a test now checks that every Choice list in the schema parses as `value|Label` pairs.
The new labels reach existing sites on upgrade to the next version (the schema step re-runs when the package version
changes). A countdown that stored a broken value keeps showing every unit until an editor picks a choice again.

### Options that did not change the page, and why

| Result | Why | Options |
| --- | --- | --- |
| DEFECT (fixed) | Countdown Units labels held commas; the Choice editor split them into options the countdown does not know. | Countdown › units |
| Backoffice only | Label for editors; never rendered. | Footer Row › internalName, Section › internalName, Theme › fontBodyCategory, Theme › fontBodyName, Theme › fontHeadingCategory, Theme › fontHeadingName, Three Columns › internalName, Two Columns › internalName |
| By design | Newsletter Signup is hidden from visitors until a newsletter tool and list are set (Settings › Marketing); the showcase has none. | Newsletter Signup Settings › alignment, Newsletter Signup Settings › anchorId, Newsletter Signup Settings › background, Newsletter Signup Settings › componentDesign, Newsletter Signup Settings › cssClass, Newsletter Signup Settings › headingStyle, Newsletter Signup Settings › hideBlock, Newsletter Signup Settings › responsive, Newsletter Signup Settings › spacing, Newsletter Signup Settings › textStyle, Newsletter Signup Settings › variant, Newsletter Signup › buttonLabel and 5 more |
| By design | The showcase footer uses a Custom Footer Layout, which replaces Footer Style and its fields (documented). | Footer Link Column › links, Footer Link Column › title, Footer › footerCtaHeading, Footer › footerCtaText, Footer › footerVariant, Footer › showContact, Footer › showSocialLinks |
| By design | Published only when UMBFY:StarterKit:AllowThemeScripts is on (off by default); the Theme Designer says so. | Theme › customJs |
| Default value | The value was empty, and this choice is what empty already renders. | Article › pageLayout, Button › iconPosition, Footer Links › layout, Footer Row Settings › phoneLayout, Gallery Settings › imageShape, Header › headerVariant, Icon List Settings › iconStyle, Instagram Feed Settings › imageShape, Logos Settings › logoColour, Logos Settings › logoSize, Newsletter Signup › nameFields, Page › pageLayout and 12 more |
| Default value | Same as the current rendering (the choice equals the stored or default look). | Countdown › units, Countdown › whenEnded, Footer Row Settings › alignment, HTML Embed Settings › embedSize, Map & Location Settings › mapLoad, Map & Location Settings › mapProvider, Pricing Plan › currencyCode, Safe Embed Settings › embedLoad, Tabs › defaultActiveIndex, Text Settings › typography, Video › aspectRatio |
| Default value | p is the default element. | Call to Action Settings › textStyle, Cards Settings › textStyle, Case Studies Settings › textStyle, Code Block Settings › textStyle, Contact Form Settings › textStyle, Countdown Settings › textStyle, FAQ Settings › textStyle, Features Settings › textStyle, Gallery Settings › textStyle, HTML Embed Settings › textStyle, Hero Settings › textStyle, Icon List Settings › textStyle and 15 more |
| Depends on content | Shows the outro; the starter blocks have no outro heading, text or buttons. | Cards › showOutro, Case Studies › showOutro, Code Block › showOutro, Countdown › showOutro, FAQ › showOutro, Features › showOutro, Gallery › showOutro, HTML Embed › showOutro, Logos › showOutro, Map & Location › showOutro, Page Listing › showOutro, Pricing › showOutro and 11 more |
| Depends on content | Brand Name is shown only for a logo without an image; these logos have an image and alt text. | Logo › brandName |
| Depends on content | Accessible label only renders when the item is a link; it has none. | Card › accessibleLabel, Feature › accessibleLabel, Logo › accessibleLabel, Schedule Session › accessibleLabel, Team Member › accessibleLabel |
| Depends on content | Alt text only renders with an image; the block has none. | Call to Action › mediaAlt, Tab › mediaAlt |
| Depends on content | Fewer items than the limit, or the order/depth gives the same list. | Page Listing › maxItems, Page Listing › sortOrder, Site Map › depth |
| Depends on content | The monthly/yearly switch only shows when plans have a yearly price. | Pricing Plan › yearlyBillingPeriod, Pricing › monthlyLabel, Pricing › startOnYearly, Pricing › yearlyLabel, Pricing › yearlyNote |
| Depends on content | Nothing to show for this site (no address/hours or links). | Footer Contact Details › showAddress, Footer Contact Details › showHours |
| Depends on settings | Tracking and the cookie banner only render with an analytics provider and consent set up. | Button › interactionId, Site Settings › analyticsHost, Site Settings › analyticsId, Site Settings › clarityProjectId, Site Settings › cookieBannerText, Site Settings › cookiePolicyLink, Site Settings › googleAdsId, Site Settings › hotjarSiteId, Site Settings › linkedInPartnerId, Site Settings › metaPixelId, Site Settings › tikTokPixelId |
| Depends on settings | The theme uses system fonts, so there is nothing to host. | Theme › fontHosting |
| Depends on settings | Shown by the simple footer, or a custom footer Contact block with Show Hours on; the showcase footer has it off. | Site Settings › openingHours |
| Needs a connection | No Instagram connection on the test site, so there are no posts to show. | Instagram Feed Settings › textStyle, Instagram Feed › connectionId, Instagram Feed › manualPostUrls, Instagram Feed › maxPosts, Instagram Feed › showCaptions, Instagram Feed › showInstagramIcon, Instagram Feed › showOutro, Instagram Feed › showReels |
| Needs valid input | The test value was not a URL/coordinate; the field only renders valid input. | Map & Location › coordinates, Safe Embed › embed |
| Not checkable here | localhost is a development host: every page is already noindex; sitemaps are separate URLs not compared. | Article › hideFromHtmlSitemap, Article › hideFromXmlSitemap, Article › noIndex, Home (Website) › hideFromHtmlSitemap, Home (Website) › hideFromXmlSitemap, Home (Website) › noIndex, Page › hideFromXmlSitemap, Page › noIndex |
| Not offered | The heading editor has no Eyebrow Align control (it copies Align since 0.87), or the heading is already centred. | Call to Action › heading, Countdown › heading, Countdown › outroHeading, HTML Embed › heading, Logos › heading, Logos › outroHeading, Safe Embed › heading, Statistics › heading, Statistics › outroHeading |
| Not offered | The backoffice offers p and div only (data type elements p,div); h3 was a test value outside the list. | Call to Action Settings › textStyle, Cards Settings › textStyle, Case Studies Settings › textStyle, Code Block Settings › textStyle, Contact Form Settings › textStyle, Countdown Settings › textStyle, FAQ Settings › textStyle, Features Settings › textStyle, Gallery Settings › textStyle, HTML Embed Settings › textStyle, Hero Settings › textStyle, Icon List Settings › textStyle and 15 more |
| Not page output | Used by the server (mail, domains, redirects), not written into the page. | Contact Form › recipientEmail, Site Settings › contactEmail, Site Settings › redirectToPrimaryDomain, Site Settings › stagingDomains |
| Same output / checked separately | Auto already outputs WebPage; About and the article show no banner (Show Page Banner verified on Contact). | Article › showPageBanner, Article › structuredDataType, Home (Website) › structuredDataType, Page › showPageBanner, Page › structuredDataType |

### Not exercised (167 changes per channel)

| Why | Count |
| --- | ---: |
| block editor: its items are tested as their own element types | 84 |
| picker empty in the starter content | 33 |
| structured editor SectionStylePicker (no generated values) | 27 |
| display only / derived | 3 |
| structured string editor StyleLibrary | 3 |
| structured editor MediaSource (no generated values) | 3 |
| structured editor NewsletterTarget (no generated values) | 2 |
| structured editor ThemeSelector (no generated values) | 1 |
| structured editor HeaderDesigner (no generated values) | 1 |
| structured editor ButtonStylePicker (no generated values) | 1 |
| structured editor TrackingSettings (no generated values) | 1 |
| structured editor FooterDesigner (no generated values) | 1 |
| structured editor MenuDesigner (no generated values) | 1 |
| structured string editor ThemePresetPicker | 1 |
| structured string editor FontSet | 1 |
| structured string editor ColourPalette | 1 |
| structured string editor StyleIdPicker | 1 |
| editor Umbraco.DateTime not exercised | 1 |
| editor Umbraco.DateTimeWithTimeZone not exercised | 1 |

Block-list properties are covered through the element types of their items. Pickers that are empty in the starter
content (pages, media, forms) and structured editors without generated values were not changed by the script.

## Gap run: the explained options, with the content they need, and screenshots

The explained rows above say why a change could not show. A second run on the same two sites supplied what was missing
and tried those options again, then restored every document (0 of 72 differ on both sites):

- **Content filled in:** an outro heading on every block that has one, yearly prices on the pricing plans, three manual
  Instagram post URLs, a webhook newsletter target, links on cards, features, logos, sessions and team members, images
  on the Call to Action and Tab blocks, and a standard footer in place of the Custom Footer Layout.
- **Public host:** SEO and tracking were checked by requesting the site as `gap.example` (resolved to the test server),
  because `localhost` is a development host where every page is noindex and no tracking is loaded. Valid IDs were used
  for every tracking provider.
- **Screenshots:** for 218 Design, Layout and Responsive settings, the outermost component was captured before and after
  the change at 1280 px wide with motion off, and the pixel difference measured.

| Result | Umbraco 17.9.0 | Umbraco 18.4.0 |
| --- | ---: | ---: |
| VERIFIED (first run) | 3795 | 3795 |
| VERIFIED (gap run) | 164 | 164 |
| VERIFIED (focused check) | 7 | 7 |
| Default value | 87 | 87 |
| Not offered | 39 | 39 |
| Depends on content | 11 | 11 |
| Backoffice only | 8 | 8 |
| Same output / checked separately | 6 | 6 |
| Not page output | 4 | 4 |
| Needs a connection | 4 | 4 |
| Depends on settings | 3 | 3 |
| DEFECT (fixed) | 3 | 3 |
| By design | 2 | 2 |
| Needs valid input | 2 | 2 |
| NOT EXERCISED | 167 | 167 |
| **Total value changes** | **4302** | **4302** |

**3966 of the 4135 changes the script made (4302 less 167 not exercised) are now verified on both channels**, with
identical results. The focused checks were done one at a time: Opening Hours in a multi-column footer, Show Page Banner
off on About and an article, manual Instagram post URLs, and Team photo shape on the grid style (the round style is
always round). No new defect was found.

What remains unverified, and why:

| Options | Why |
| --- | --- |
| Site Map › depth 3, 4, all; Page Listing › maxItems 13, 24 and sortOrder auto, newest, tree | The starter tree is shallow and has fewer items than the limit, so the list is the same. |
| Logo › brandName | Shown only for a logo without an image; every logo has one. |
| Footer Contact Details › showAddress, showHours | The showcase footer has no Contact block for these to switch. |
| Instagram Feed › connectionId, maxPosts 3 and 5, showCaptions off | Need a live Instagram connection; manual posts are three and have no captions. |
| Map & Location › coordinates, Safe Embed › embed | The test value was not valid input. |
| Site Settings › analyticsHost; Button › interactionId; Theme › fontHosting | Used only by Plausible or Matomo, by a tracking setup with events, or by a theme with a Google font. |
| Newsletter Signup › successMessage; Theme › customJs | Shown after a submit; published only with AllowThemeScripts on. |
| Structured data type auto/WebPage (3 document types) | Auto already outputs WebPage. |

**Screenshots** (Umbraco 18; 17 differs by two pairs): 158 of 218 settings visibly change the component; 156 on 17.
The 60 without a visible change at 1280 px are:

- **Component Design › shadow none** (28): these blocks have no shadow by default.
- **Layout › container width full** (28–29): identical at 1280 px because the standard container is not narrower there;
  at 1920 px the block widens (Card Grid height 637 → 771 px).
- **Card Grid › Horizontal and Image Side** in three columns: by design, the image moves beside the text only when a
  card is at least 28rem wide. With one column at 1920 px it does (637 → 1259 px).
- **Text Section › narrow**, **Three Columns › vertical align end**, **Call to Action › brand background**: the text is
  short, the columns are equal height, or the block already uses the brand background.

Screenshots only show that the page changed visibly; whether each change looks right was judged by eye for a sample,
not for all 218. They are local evidence from these two installs, not CI.

## Per component (Umbraco 18; Umbraco 17 matches)

| Component / document | Options tested | Options with a verified change | Value changes | Verified |
| --- | ---: | ---: | ---: | ---: |
| Article | 16 | 12 | 28 | 21 |
| Button | 7 | 6 | 13 | 11 |
| Call to Action | 14 | 13 | 89 | 85 |
| Card | 7 | 6 | 7 | 6 |
| Cards | 20 | 19 | 123 | 120 |
| Case Studies | 20 | 19 | 122 | 119 |
| Case Study | 9 | 9 | 9 | 9 |
| Code Block | 22 | 21 | 123 | 120 |
| Contact Form | 28 | 27 | 100 | 97 |
| Countdown | 24 | 23 | 120 | 109 |
| FAQ | 19 | 18 | 109 | 106 |
| Feature | 5 | 4 | 5 | 4 |
| Features | 20 | 19 | 121 | 118 |
| Footer | 7 | 2 | 14 | 2 |
| Footer Contact Details | 6 | 4 | 6 | 4 |
| Footer Copyright & Legal Links | 2 | 2 | 2 | 2 |
| Footer Link Column | 2 | 0 | 2 | 0 |
| Footer Links | 3 | 3 | 4 | 3 |
| Footer Logo & Tagline | 2 | 2 | 2 | 2 |
| Footer Row | 12 | 11 | 43 | 40 |
| Footer Social Links | 2 | 2 | 3 | 3 |
| Footer Text | 3 | 3 | 3 | 3 |
| Gallery | 20 | 19 | 121 | 117 |
| Gallery Image | 3 | 3 | 3 | 3 |
| HTML Embed | 21 | 20 | 115 | 110 |
| Header | 5 | 5 | 12 | 11 |
| Hero | 15 | 15 | 96 | 94 |
| Home (Website) | 10 | 7 | 22 | 17 |
| Icon List | 19 | 18 | 118 | 113 |
| Image | 5 | 5 | 10 | 10 |
| Instagram Feed | 27 | 19 | 128 | 110 |
| Logo | 4 | 2 | 4 | 2 |
| Logos | 20 | 19 | 118 | 111 |
| Map & Location | 28 | 26 | 123 | 117 |
| Newsletter Signup | 18 | 2 | 93 | 2 |
| Page | 12 | 9 | 24 | 18 |
| Page Listing | 24 | 23 | 125 | 117 |
| Pricing | 21 | 16 | 111 | 104 |
| Pricing Plan | 11 | 10 | 34 | 32 |
| Process | 18 | 17 | 116 | 113 |
| Question | 5 | 5 | 5 | 5 |
| Safe Embed | 21 | 19 | 114 | 108 |
| Schedule | 17 | 16 | 107 | 104 |
| Schedule Session | 8 | 7 | 8 | 7 |
| Section | 7 | 6 | 45 | 44 |
| Site Map | 19 | 18 | 109 | 103 |
| Site Settings | 35 | 21 | 49 | 32 |
| Social Link | 3 | 3 | 10 | 10 |
| Statistic | 7 | 7 | 9 | 9 |
| Statistics | 19 | 18 | 114 | 109 |
| Step | 4 | 4 | 4 | 4 |
| Tab | 5 | 4 | 5 | 4 |
| Tabs | 18 | 17 | 110 | 106 |
| Team | 21 | 19 | 126 | 120 |
| Team Member | 6 | 5 | 6 | 5 |
| Testimonial | 6 | 6 | 7 | 7 |
| Testimonials | 17 | 16 | 110 | 107 |
| Text | 19 | 18 | 118 | 113 |
| Text + Image | 20 | 19 | 116 | 113 |
| Theme | 107 | 99 | 318 | 283 |
| Three Columns | 9 | 8 | 55 | 53 |
| Two Columns | 11 | 10 | 58 | 57 |
| Video | 19 | 18 | 111 | 107 |

## Observations, not defects

- A Footer node with a **Custom Footer Layout** still shows the Footer Style fields (variant, CTA, contact, social links,
  columns) in the backoffice, although the layout replaces them. This is documented; hiding or labelling those fields
  when a layout exists would avoid confusion.
- JSON-LD `datePublished` / `dateModified` are full timestamps on Umbraco 17 and dates on Umbraco 18. Both are valid.
- Text style **h3** on an intro and **Eyebrow Align** are not editor choices (the data type offers p and div; Eyebrow
  Align follows Align); the script tried them anyway.
- **Card › Horizontal / Image Side** look like Standard in a three-column grid on a desktop screen, because the image
  moves beside the text only when a card is at least 28rem wide (a container query). The variant descriptions say "on
  top when narrow"; a hint that this needs one or two columns would set expectations.
