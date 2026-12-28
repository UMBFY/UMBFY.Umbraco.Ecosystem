# UMBFY engineering standards (people and AI assistants)

How work is done at UMBFY, in this repository and in any future one. The goal: every change, by a person or an AI
assistant, starts with the right context, follows the same rules, is verified the same way, and is reviewed against
the same rubric, so delivery stays fast without the quality depending on who did the work.

## The layers

| Layer | File(s) | Loaded / used | Purpose |
| --- | --- | --- | --- |
| Operating manual | [`CLAUDE.md`](../../CLAUDE.md) | Automatically, every AI session | Map, owner, the rules that always apply, commands, index |
| Task skills | [`.claude/skills/*/SKILL.md`](../../.claude/skills) | When the task matches the skill's description | Checklists and invariants per package and per kind of work |
| Decisions | [`docs/architecture/adr/`](../architecture/adr/README.md) | When a change touches what an ADR covers | Why things are the way they are; changed only by a superseding ADR |
| Review rubric | [`REVIEW.md`](../../REVIEW.md) | Every review (`umbfy-review` skill, automated reviewers, people) | Rules with IDs and severities; findings cite them |
| Verification | [`scripts/verify.sh`](../../scripts/verify.sh) | Before every commit/PR (`validate-change`) | Change-aware tests on Umbraco 18 and 17, architecture tests, hygiene, noise clean-up |
| Commit guard | [`scripts/guard-commit.sh`](../../scripts/guard-commit.sh), [`.claude/settings.json`](../../.claude/settings.json), [`.githooks/pre-commit`](../../.githooks/pre-commit) | Every `git commit` by the AI (hook); people opt in with `git config core.hooksPath .githooks` | Blocks secrets, private keys, regenerated noise, model ids |
| Ownership | [`.github/CODEOWNERS`](../../.github/CODEOWNERS), PR template | Every PR | Owner review requested automatically; consistent PR bodies |
| CI | `.github/workflows/` | Every push/PR (when runners are available) | The same checks, server-side |

## The life of a change

1. **Branch** from the right base (`feature/starter-kit` for Starter Kit work, otherwise `develop`).
2. **Load context**: the matching skill(s); the ADRs they point to.
3. **Implement** in the owning package; follow the skill's checklist.
4. **Verify**: `scripts/verify.sh` (add `--all` for Shared/build changes; real-host checks per `validate-change`).
5. **Self-review** with `umbfy-review`; fix Blockers and Majors.
6. **Commit and open a draft PR** per `steward` (owner `harikrishna43` reviews; never self-merge, tag, publish or deploy).
7. **Release** (owner): promote to `main`, tag `<Package>/vX.Y.Z`; CI publishes.

## Keeping the system alive

The context is only useful while it is true. Update it in the same PR as the change:

| When you… | Update |
| --- | --- |
| Add a package | `new-package` skill checklist: package skill, `CLAUDE.md` table, docs indexes |
| Make or reverse an architectural decision | New ADR (supersede the old one) |
| Find a rule people keep breaking | `REVIEW.md` rule; if it is mechanical, also `guard-commit.sh` / `verify.sh` |
| Hit a non-obvious pitfall | The package skill's pitfalls / invariants |
| Change commands, versions or the current state | `CLAUDE.md` (keep it short: details belong in skills) |
| Add a test project | Nothing: `verify.sh` discovers `src/Extensions/<Name>/tests/*` and `tests/UMBFY.Ecosystem.*` automatically |

Keep `CLAUDE.md` under ~150 lines and each skill focused on one kind of task; long files get skimmed by people and
cost context for AI.

## Owner actions (GitHub settings, not code)

These protect the standards server-side; only an org owner can set them.

- **Branch protection** on `main`, `develop` and long-running integration branches (`feature/starter-kit`): require a
  PR, require review from code owners, block force-push and deletion.
- **Required status checks** once GitHub Actions billing is restored: `ci`, `starter-kit-cms-validation`,
  `ecosystem-sqlserver` (and package-specific jobs as they mature).
- **Secret scanning and push protection** on, Dependabot alerts on.
- **Environments** with required reviewers for anything that publishes (NuGet Trusted Publishing) or deploys.

## Starting a new repository

Reuse this setup instead of starting from zero.

**Copy as-is:** `REVIEW.md` (drop rules that don't apply), `scripts/guard-commit.sh`, `.claude/settings.json`,
`.githooks/pre-commit`, `docs/architecture/adr/0000-template.md`, `.github/pull_request_template.md`,
`.github/CODEOWNERS`, and the `steward` and `umbfy-review` skills.

**Adapt:**

- `CLAUDE.md`: keep the section shape (what this is, owner, map, rules, commands, skills, docs, current state).
- `scripts/verify.sh`: change the area mapping (folders → test projects/clients) and the noise list. The hygiene
  section works unchanged.
- `validate-change`: the repo's real build and test commands.
- One skill per deployable/package, written from its code, not from memory.

**Write fresh:** ADR-0001 (what the repo is) and an ADR for each foundational choice; the package skills.

For several repositories, consider an org template repository holding the copy-as-is files, so a new repo starts
with them.
