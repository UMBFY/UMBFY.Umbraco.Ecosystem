# Content Studio transmission consent policy — v3

- **Policy version:** `content-studio-transmission-consent-v3`
- **Status:** the owner asked for this wording on 2026-12-24 (OD-22). Merging it is the owner's approval of the text. It
  replaces the approved [v1](CONSENT-POLICY-v1.md) and the proposed [v2](CONSENT-POLICY-v2.md), which was never released.
- **Change from v1:** the data category `page-text` (OD-20).
- **Change from v2:** a plain label for `semantic-guidance`, and one new paragraph. It says that the names of page types,
  blocks and fields are part of requests, whichever categories are selected. What is sent did not change.
- **Effect:** consents recorded under v1 or v2 stop applying. An administrator must consent again for each connection.
- **Shown by:** `GET /umbraco/management/api/v1/umbfy/content-studio/ai/consent/policy`
- **Source of truth in code:** `AiTransmissionConsentService.GetPolicy()`. The test
  `AiTransmissionConsentTests.Policy_MatchesTheConsentDocument` fails if this document and the code drift.

This text is an **architectural** statement about how Content Studio is built. It is not legal advice and makes no
claim about how any party is characterised under data-protection law. Each customer organisation remains responsible
for its own assessment and its agreements with the provider it chooses.

## Wording shown to the administrator

Each paragraph below is reproduced exactly as the API returns it.

**Title**

> Allow Content Studio to send selected content to this AI provider

**Paragraphs**

> When you use AI features with this connection, Content Studio sends the content categories selected below directly from this Umbraco installation to the provider endpoint shown. The request uses the credential your organisation configured for this connection.

> The names of your page types, blocks and fields go with every request that needs them, because the AI must know what belongs where.

> Content Studio is designed so that UMBFY does not operate an inference service that receives this content. The provider processes it under your organisation's own agreement with that provider.

> How the provider stores, retains or uses the content, and how your organisation and the provider are characterised under data-protection law, depend on your organisation's arrangements with the provider. Review them with your advisers before you consent.

> Content Studio does not detect or remove personal data. Exclude content that must not leave this installation.

> This consent applies only to this connection and the selected site. It is withdrawn automatically when the provider endpoint, authentication method, credential or this policy text changes, and it can be revoked at any time.

**Acknowledgement (checkbox)**

> I am authorised to make this decision for my organisation, and I consent to sending the selected content categories to the provider endpoint shown.

## Data categories

The administrator selects one or more. Only selected categories may be sent once generation exists (M3.3+); nothing
is sent in M3.2.2. Business discovery (M3.9.4) requires `business-knowledge-text` to be selected; consents recorded
before that category existed must be re-granted (`HasValidConsent` checks category membership).

| Id | Label |
| --- | --- |
| `mapped-text-fields` | Text from mapped fields of the selected document |
| `brief-text` | Briefs and instructions entered by editors |
| `semantic-guidance` | Help texts, notes and other guidance about your fields and blocks |
| `media-alt-text-and-filenames` | Existing media alternative text and file names |
| `business-knowledge-text` | Business profile knowledge and website-extracted text |
| `page-text` | All text of a page that an editor chooses to translate |

## Never sent

- Editor and member identities
- Credentials and API keys
- User and member lists

## What a consent record stores

Connection id, site root key (`00000000-0000-0000-0000-000000000000` for installation-wide), destination host at the
time of consent, selected categories, policy version, who acknowledged and when, and revocation or invalidation
details. It stores no content and no credential.

## When consent stops applying

| Event | Effect |
| --- | --- |
| Endpoint scheme, host or port, or authentication mode changes (provider identity) | All active consents for the connection are invalidated (`provider-identity-changed`) |
| Connection site scope changes | Invalidated (`site-scope-changed`) |
| Credential replaced | Invalidated (`credential-replaced`) |
| Credential deleted (connection is also disabled) | Invalidated (`credential-removed`) |
| Policy version configured differently from the recorded one | Invalidated on next check (`policy-version-changed`) |
| Destination host differs from the recorded host | Invalidated on next check (`endpoint-host-changed`) |
| Administrator revokes | Revoked; a new consent can be recorded |

Renaming a connection or changing its model does not invalidate consent.

## Changing this text

Any change to the wording, categories or never-sent list requires a **new policy version** (for example
`content-studio-transmission-consent-v4`), owner approval, a new copy of this document, and an update to
`ContentStudioAiConstants.ConsentPolicyVersion`. Existing consents then stop applying until re-acknowledged.
