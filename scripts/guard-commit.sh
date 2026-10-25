#!/usr/bin/env bash
# Blocks a commit whose staged changes contain secrets or known noise (REVIEW.md R-SEC-1, R-HYG-1, R-HYG-2).
#
# Two ways in:
#   - Claude Code PreToolUse hook (.claude/settings.json): hook JSON arrives on stdin; only `git … commit` commands
#     are checked. Exit 2 blocks the tool call and shows the reason.
#   - Git pre-commit hook (opt in: `git config core.hooksPath .githooks`): no stdin; always checks.
# Keep the patterns in step with the hygiene section of scripts/verify.sh.
set -uo pipefail
cd "$(git rev-parse --show-toplevel 2>/dev/null || pwd)"

if [[ ! -t 0 ]]; then
  input=$(cat)
  if [[ -n "$input" ]]; then
    # Only commits matter; `git -c x=y commit`, `git commit -m …` and chained commands all match.
    grep -Eq '(^|[^[:alnum:]_])git([[:space:]]+-c[[:space:]]+[^[:space:]]+)*[[:space:]]+commit([^[:alnum:]_-]|$)' <<< "$input" || exit 0
    # `git commit -a`/`--all` stages tracked changes at commit time; check those too.
    grep -Eq 'commit[^"]*([[:space:]]-a[[:space:]]|[[:space:]]-am?[[:space:]]|--all)' <<< "$input" && ALSO_UNSTAGED=1
  fi
fi

files=$(git diff --cached --name-only --diff-filter=ACMR)
added=$(git diff --cached -U0 --diff-filter=ACMR | grep -E '^\+[^+]' || true)
if [[ "${ALSO_UNSTAGED:-0}" == 1 ]]; then
  files+=$'\n'$(git diff --name-only --diff-filter=ACMR)
  added+=$'\n'$(git diff -U0 --diff-filter=ACMR | grep -E '^\+[^+]' || true)
fi

problems=()
while IFS= read -r f; do
  [[ -z "$f" ]] && continue
  case "$f" in
    deploy/docker/.env|deploy/docker/secrets/*) problems+=("forbidden file staged: $f (secrets stay out of git)") ;;
    tests/UMBFY.Umbraco.Architecture.Tests/appsettings-schema.Umbraco.Cms.json|tests/UMBFY.Umbraco.Architecture.Tests/umbraco-package-schema.json|\
    src/Platform/UMBFY.Umbraco.Web/appsettings-schema.Umbraco.Cms.json|src/Platform/UMBFY.Umbraco.Web/umbraco-package-schema.json)
      problems+=("build-regenerated schema JSON staged: $f (git restore --staged $f && git checkout -- $f)") ;;
    src/Platform/UMBFY.Umbraco.Web/Views/Components/*|tests/*/Views/Components/*) problems+=("build-generated view staged: $f") ;;
    global.json) [[ "${UMBFY_ALLOW_GLOBAL_JSON:-0}" == 1 ]] || problems+=("global.json staged: commit it only when the SDK pin is the change (set UMBFY_ALLOW_GLOBAL_JSON=1)") ;;
  esac
  if [[ "$f" == *.pem && -f "$f" ]] && grep -q 'PRIVATE KEY' "$f"; then problems+=("private key in $f"); fi
done <<< "$files"

SECRET_RE='-----BEGIN ([A-Z]+ )?PRIVATE KEY-----|AccountKey=[A-Za-z0-9+/=]{20,}|SharedAccessKey=[A-Za-z0-9+/=]{20,}|ghp_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{30,}|sk_live_[A-Za-z0-9]{16,}|xox[bap]-[A-Za-z0-9-]{20,}|AKIA[0-9A-Z]{16}'
if grep -Eq -- "$SECRET_RE" <<< "$added"; then problems+=("possible secret in staged lines: $(grep -Eo -- "$SECRET_RE" <<< "$added" | head -1 | cut -c1-20)…"); fi
if grep -Eiq 'claude-(opus|sonnet|haiku|fable)-[0-9]' <<< "$added"; then problems+=("AI model id in staged lines (REVIEW.md R-HYG-2)"); fi

if (( ${#problems[@]} )); then
  {
    echo "Commit blocked by scripts/guard-commit.sh:"
    printf '  - %s\n' "${problems[@]}"
  } >&2
  exit 2
fi
exit 0
