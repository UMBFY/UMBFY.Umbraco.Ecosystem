# INQ-08B — Optional Starter Kit Inqivo Form block

Owner approval: 2026-12-31. Requires both packages installed. No direct assembly or NuGet dependency, new permission, record store, outbound workflow delivery or retention.

## Place a form

1. Install compatible Starter Kit and Inqivo versions on the same Umbraco site. Allow Starter Kit's normal additive schema upgrade to finish (or run it in the Starter Sites dashboard).
2. Publish a form in Inqivo for the current website.
3. In a Starter Kit page's Block Grid, choose **Conversion → Inqivo Form**. Select the published form using the native picker and the existing sidebar, then Save and Publish the page.
4. Use the standard optional Intro/Outro, heading, background, spacing, alignment and responsive settings. The native form keeps its accessible fields and validation.

The new element pair and picker data type use fixed identities. The existing Contact Form and its configuration are unchanged. Without Inqivo the optional block is not installed on a fresh Starter Kit site. Installing Inqivo later changes the schema stamp so the additive step runs. Uninstalling Inqivo retains saved elements and GUIDs (no destructive cleanup); the renderer fails closed. There is no synthetic demo contact form or dependency on Inqivo types. The placement uses the existing Starter Kit core forms entitlement (no new paid feature or plan key). No form-management privileges are added to content users. Published form selection and removal follow [the native picker contract](FORM-PICKER.md).

## Rendering and caching

Starter Kit invokes Inqivo's existing `InqivoForm` Razor ViewComponent using its native MVC registration name, the selected canonical GUID, and a stable placement instance derived from the full block key. The existing component is the authority for actual public-page, website, culture, current publication, antiforgery and submission validation; missing, foreign, archived or stale selections render no section or form. Preview never emits the submission form. Nothing here reads records, creates a new public API, or copies field definitions.

Starter Kit's standard head includes the scoped public form stylesheet once when the component is available. Custom layouts should include it once themselves. The block uses standard section wrappers, including Intro/Outro and appearance. Pages encountering a block mark the response private/no-store, even for an invalid or missing selection. Because Inqivo publication changes do not participate in Starter Kit's content-cache invalidation, the Starter Kit output-cache policy conservatively bypasses both lookup and storage for its page endpoints whenever Inqivo is installed. This trades caching performance for correctness and prevents empty/stale pages and replayable tokens. Host/CDN caching must follow the [public form contract](PUBLIC-FORMS.md); do not enable shared caching of form pages. Independently installed Starter Kit keeps its existing cache behavior.

## Validation

Starter Kit regression tests cover optional schema and idempotent grid configuration, legacy Contact Form identity, runtime detection, full placement identity, encoded section markup and empty-render behavior. The disposable combined-package host uses the real package grid and two blocks plus a native content editor without Inqivo management rights. Browser validation exercises selection, publishing, separate instances, submission and archived references. No production schema is seeded by the test fixture.
