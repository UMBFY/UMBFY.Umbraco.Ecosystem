#!/usr/bin/env bash
# Works out which areas a set of changed files touches, so a pull request runs only the CI jobs it can affect.
#
#   scripts/ci/impact.sh < changed-files          # one path per line; prints key=value lines
#   scripts/ci/impact.sh --base origin/develop    # same, for the changes on this branch against a base
#
# Output (always every key):
#   full=true|false          run everything (build settings, Shared, scripts, the platform, CI itself, unknown paths)
#   packages=<A B ...>       src/Extensions folders affected (every package when full)
#   collaboration|starter|studio|transfer|ecosystem=true|false   the specialised jobs in .github/workflows/ci.yml
#
# Rules are deliberately one-way safe: a path this script does not know runs everything. Only paths that provably
# cannot change a build or test (docs outside docs/packages, agent notes, other workflows, Markdown at the root)
# select nothing. Pushes to develop do not use this script: they always run the whole of CI.
# Self-test: scripts/ci/impact.test.sh (runs in the impact job).
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)

if [[ "${1:-}" == "--base" ]]; then
  [[ -n "${2:-}" ]] || { echo "usage: $0 --base <ref>" >&2; exit 2; }
  exec "$0" < <(git -C "$root" diff --name-only --no-renames "$2"...HEAD)
fi

mapfile -t all_packages < <(find "$root/src/Extensions" -mindepth 1 -maxdepth 1 -type d -printf '%f\n' | sort)
is_package() { local p; for p in "${all_packages[@]}"; do [[ "$p" == "$1" ]] && return 0; done; return 1; }

declare -A pkg=()
full=false
ecosystem=false
count=0

while IFS= read -r f; do
  [[ -z "$f" ]] && continue
  count=$((count + 1))
  case "$f" in
    # A package: its own folder, its docs and its repository-level test fixtures.
    src/Extensions/*/*)
      p=${f#src/Extensions/}; p=${p%%/*}
      if is_package "$p"; then pkg[$p]=1; else full=true; fi ;;
    docs/packages/*/*)
      p=${f#docs/packages/}; p=${p%%/*}
      if is_package "$p"; then pkg[$p]=1; fi ;;   # docs/packages/README.md and unknown folders: no build impact
    tests/qa/*)            pkg[StarterKit]=1 ;;
    tests/StarterKit/*)    pkg[StarterKit]=1 ;;
    tests/SiteTransfer/*)  pkg[SiteTransfer]=1 ;;
    # Browser specs: only the Collaboration browser workflow and the self-hosted UI smoke read them, and those have
    # their own triggers. Map the Collaboration ones to the package so its jobs still run.
    tests/ci/ui/specs/collaboration-*) pkg[Collaboration]=1 ;;
    tests/ci/ui/*) ;;
    # A package's own validation scripts.
    scripts/Validate-Collaboration-*)   pkg[Collaboration]=1 ;;
    scripts/Validate-SiteTransfer-*)    pkg[SiteTransfer]=1 ;;
    scripts/Validate-StarterKit-*)      pkg[StarterKit]=1 ;;
    scripts/content-studio-validation/*|scripts/Run-ContentStudio-Validation.ps1) pkg[ContentStudio]=1 ;;

    # The commercial platform. Starter Kit, Site Transfer and Content Studio tests read their capability catalogue there.
    src/Ecosystem/UMBFY.Ecosystem.Application/Catalog/*)
      ecosystem=true; pkg[StarterKit]=1; pkg[SiteTransfer]=1; pkg[ContentStudio]=1 ;;
    src/Ecosystem/*|tests/UMBFY.Ecosystem.*|tests/UMBFY.Umbraco.Hub.Ecosystem.Tests/*) ecosystem=true ;;

    # Any other file under these folders can reach a build, a test or a package, even a Markdown file
    # (Shared's README is packed; the Web tests read deploy/).
    src/*|tests/*|deploy/*|scripts/*|build/*|tools/*) full=true ;;

    # No build or test reads these.
    docs/*|.claude/*|.cursor/*|.githooks/*|*.md|LICENSE|LICENSE-COMMERCIAL.txt) ;;
    .github/workflows/ci.yml) full=true ;;
    .github/*) ;;   # other workflows have their own triggers; templates and settings build nothing

    # Everything else runs everything: build settings, the solution, root npm files and any path not listed above.
    *) full=true ;;
  esac
done

[[ "$count" == 0 ]] && full=true

if [[ "$full" == true ]]; then
  for p in "${all_packages[@]}"; do pkg[$p]=1; done
  ecosystem=true
fi
# The Hub is part of every install and has a contract with the platform (as in scripts/verify.sh).
[[ -n "${pkg[Hub]:-}" ]] && ecosystem=true

has() { [[ -n "${pkg[$1]:-}" ]] && echo true || echo false; }

echo "full=$full"
echo "packages=$(printf '%s\n' "${!pkg[@]}" | sort | xargs)"
echo "collaboration=$(has Collaboration)"
echo "starter=$(has StarterKit)"
echo "studio=$(has ContentStudio)"
echo "transfer=$(has SiteTransfer)"
echo "ecosystem=$ecosystem"
