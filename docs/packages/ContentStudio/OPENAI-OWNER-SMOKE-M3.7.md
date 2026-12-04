# OpenAI owner smoke checklist (M3.7)

> **NOT RUN** in the cloud agent (no customer BYOK key, no disposable signed-in host). Owner-run only on a disposable
> site. Never commit keys, paste keys into PRs/issues, or leave keys in `appsettings` checked into git.

## Preconditions

- [ ] Disposable Umbraco **17** and **18** hosts (or one host per channel) with Content Studio **0.3.9** + AI.OpenAI **0.1.0**
- [ ] Customer-owned OpenAI API key available only in the host secret store / env (BYOK)
- [ ] Budget / usage cap agreed; stop if spend exceeds the pilot budget
- [ ] Transmission consent policy `content-studio-transmission-consent-v1` reviewed
- [ ] Durable Data Protection key ring configured ([DATA-PROTECTION-RUNBOOK.md](DATA-PROTECTION-RUNBOOK.md))
- [ ] No production / `v18.umbfy.com` content mutation

## Steps (per channel)

1. Install/pack: Content Studio + AI.Abstractions + AI.OpenAI (see [M3-7-LOCAL-VALIDATION.md](M3-7-LOCAL-VALIDATION.md)).
2. Settings → Content Studio AI: create OpenAI connection; paste key once; confirm responses never echo the secret.
3. Grant transmission consent for the connection + site root.
4. Map at least page heading / SEO title (or site roles you intend to generate).
5. Open a disposable document → **AI Studio** → readiness green → generate with fake-or-real brief (short).
6. Review proposal → accept one or more fields → **Apply to draft**.
7. Confirm **published** version unchanged; draft shows accepted values.
8. Edit one applied field in the native editor → **Revert** → that field conflicts; others restore.
9. Confirm apply history + audit rows (ids/hashes only; no key material).
10. Optional: force retention expiry / purge → revert returns 410.

## Record

| Channel | Host | Result | Notes (no secrets) |
| --- | --- | --- | --- |
| 18 | _owner_ | **NOT RUN** (agent) | |
| 17 | _owner_ | **NOT RUN** (agent) | |

Statuses: PASS / FAIL / BLOCKED / NOT RUN only.
