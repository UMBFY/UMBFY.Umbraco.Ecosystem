#!/usr/bin/env bash
# Self-test for scripts/ci/impact.sh: each case is changed files -> expected key=value lines.
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
all=$(find "$here/../../src/Extensions" -mindepth 1 -maxdepth 1 -type d -printf '%f\n' | sort | xargs)
fail=0

check() { # check "<name>" "<files, one per line>" "<expected key=value ...>"
  local out want got
  out=$(printf '%s\n' "$2" | "$here/impact.sh")
  for want in $3; do
    got=$(grep "^${want%%=*}=" <<< "$out" | head -1)
    if [[ "$got" != "${want//+/ }" ]]; then
      echo "FAIL $1: wanted '${want//+/ }', got '$got'"; fail=1
    fi
  done
}

check "collaboration only" "src/Extensions/Collaboration/UMBFY.Umbraco.Collaboration/Api/X.cs" \
  "full=false packages=Collaboration collaboration=true starter=false studio=false transfer=false ecosystem=false"
check "starter kit and its QA" $'src/Extensions/StarterKit/x.cs\ntests/qa/suites/a.spec.mjs\ndocs/packages/StarterKit/README.md' \
  "full=false packages=StarterKit starter=true collaboration=false"
check "hub checks the platform contract" "src/Extensions/Hub/UMBFY.Umbraco.Hub/Client/src/a.ts" \
  "full=false packages=Hub ecosystem=true starter=false"
check "two packages" $'src/Extensions/MediaOrder/a.cs\nsrc/Extensions/ContentGuard/b.cs' \
  "full=false packages=ContentGuard+MediaOrder"
check "platform only" "src/Ecosystem/UMBFY.Ecosystem.Api/Program.cs" \
  "full=false packages= ecosystem=true starter=false"
check "capability catalogue" "src/Ecosystem/UMBFY.Ecosystem.Application/Catalog/UMBFY.Umbraco.StarterKit.capabilities.json" \
  "full=false packages=ContentStudio+SiteTransfer+StarterKit ecosystem=true"
check "docs only" $'docs/architecture/adr/0001.md\nCLAUDE.md\n.claude/skills/x/SKILL.md\n.github/workflows/package.yml' \
  "full=false packages= collaboration=false starter=false studio=false transfer=false ecosystem=false"
check "shared runs everything" "src/Shared/UMBFY.Umbraco.Shared/X.cs" "full=true packages=${all// /+} ecosystem=true"
check "shared readme runs everything" "src/Shared/UMBFY.Umbraco.Shared/README.md" "full=true"
check "host runs everything" "src/Platform/UMBFY.Umbraco.Web/Program.cs" "full=true"
check "deploy runs everything" "deploy/docker/Dockerfile" "full=true"
check "build settings" "Directory.Packages.props" "full=true"
check "editorconfig" ".editorconfig" "full=true"
check "scripts" "scripts/Pack-Extension.ps1" "full=true"
check "ci workflow" ".github/workflows/ci.yml" "full=true"
check "architecture tests" "tests/UMBFY.Umbraco.Architecture.Tests/X.cs" "full=true"
check "unknown root file" "something-new.yml" "full=true"
check "unknown package folder" "src/Extensions/NotAPackage/x.cs" "full=true"
check "collaboration browser spec" "tests/ci/ui/specs/collaboration-discussions.spec.ts" "full=false packages=Collaboration"
check "other browser helpers" "tests/ci/ui/helpers/evidence.ts" "full=false packages="
check "package validation script" "scripts/Validate-SiteTransfer-CleanInstall.ps1" "full=false packages=SiteTransfer transfer=true"
check "shared script still runs everything" "scripts/common.ps1" "full=true"
check "nothing changed" "" "full=true"

if [[ "$fail" == 0 ]]; then echo "impact.sh: all cases pass"; else exit 1; fi
