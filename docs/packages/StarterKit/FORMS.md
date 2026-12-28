# Contact Form and Newsletter Signup

| Field | Value |
| --- | --- |
| Content aliases | `umbfyContactForm`, `umbfyNewsletterSignup` |
| Endpoints | `POST /umbraco/umbfy/forms/contact`, `POST /umbraco/umbfy/forms/newsletter` |
| Rendering | `ISiteBuilderMarkupRenderer.RenderContactForm` / `RenderNewsletter` |
| Script | `umbfy-forms.js` (progressive: both forms work without JavaScript) |
| Texts | Umbraco Dictionary, `Umbfy.Forms.*` (0.90) |

Newsletter tools and connections: [MARKETING.md](./MARKETING.md).

## Contact Form fields (0.90 additions)

| Field | Alias | Tab | Notes |
| --- | --- | --- | --- |
| Phone Number Is Required | `phoneRequired` | Fields | Visitors must give a phone number. Shows the phone field even when Show Phone is off. |
| Topic Options | `topicOptions` | Fields | One topic per line (max 20, up to 100 characters each). Visitors must pick one; it is sent as the subject and replaces the free-text Subject field. The server accepts only these values. |
| Email Address | `contactEmail` | Contact Details | Shown beside the form as a `mailto:` link. Ignored if it is not a valid email address. |
| Phone Number | `contactPhone` | Contact Details | Shown as a `tel:` link (digits and a leading `+`). Shown as plain text if it has fewer than 3 digits. |
| Address | `contactAddress` | Contact Details | One line per address line; line breaks are kept. |
| Opening Hours | `openingHours` | Contact Details | Line breaks are kept. |
| Thank-you Page | `thankYouPage` | Delivery | Optional. After a successful send, visitors go to this page instead of seeing the thank-you message (e.g. for conversion tracking). |

The Newsletter Signup also gets **Thank-you Page** (`thankYouPage`, Delivery tab).

Contact details render in the intro column, above or beside the form depending on the style, as
`ul.umbfy-contact-form__details` with an icon per row (mail, phone, map pin, clock). On wide screens the stacked
and card styles show them in two columns.

## Translating the forms

Every visitor-facing text of both forms has a Dictionary item under **Translation › Umbfy.Forms**: field labels,
button defaults, success messages, validation messages and status messages. The same folder holds the cookie banner, the map and embed texts, and every other word the Starter Kit writes
itself: menus, search, carousels, video controls, the picture viewer, pricing, countdown and article labels.

- On install or upgrade the items are created with the English text in the default language. Existing items are
  never changed, so your translations survive upgrades.
- Add a value per language. An empty value falls back to the English default.
- Texts set on the block (button label, success message, consent text, privacy link label) still win over the
  Dictionary.
- The page's culture is posted with the form (`_lang`), so server messages (validation, "too many attempts",
  expired form) come back in the language the visitor saw. Only a real culture name is accepted.
- Browser-side validation messages come from `data-msg-*` attributes on the form. They are written only when a
  translation differs from the English default, so untranslated sites send no extra markup.
- The notification email sent to the site owner stays in English.

## Behaviour

| Case | With JavaScript | Without JavaScript |
| --- | --- | --- |
| Missing or invalid field | Message under the field before sending | Browser's built-in check; the server also rejects it and redirects back with `?umbfy-form=error` |
| Topic not chosen | "Please choose a topic." under the field | As above |
| Tampered topic value | Server answers 422; the message shows under the topic field | Redirect back with `?umbfy-form=error` |
| Success, no Thank-you Page | Thank-you message replaces the form | Redirect back with `?umbfy-form=sent` |
| Success, Thank-you Page set | `umbfy:conversion` event fires, then the browser goes to the page | 302 to the page |

The redirect target is checked twice: the server only returns a safe URL, and the script follows only a local path
(not `//…`) or an `http(s)://` address.

## Who can read the enquiries

The enquiry list, and the list of newsletter signups, show what was sent from pages inside the user's content start
nodes. Users who can open the whole tree see everything, including enquiries from pages that were deleted since.
Exporting and deleting enquiries is for administrators.

## Upgrade notes

- Additive only: new fields and Dictionary items; no alias, key or stored value changes.
- Forms without the new fields render exactly as before (no `data-msg-*`, no topic select, no details list).
- `ContactFormValidator.Validate(input, requireConsent)` is unchanged; the new overload takes `ContactFormRules`
  and `FormTexts`.
