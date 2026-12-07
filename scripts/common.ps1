<#
.SYNOPSIS
    Is this a free standalone package that must ship with no UMBFY dependency at all?
.DESCRIPTION
    Most extensions install the Hub with them and consume Shared contracts, so the release
    validators require both. A standalone package is the deliberate exception: installing it
    must never pull in the Hub, licensing or portal connectivity. For those the validators
    invert the rule and assert that NO UMBFY assembly is referenced, which is the invariant
    the architecture tests enforce at build time.

    Property Rules is standalone by ADR-0019 D1.
#>
$UmbfyStandalonePackageNames = @('PropertyRules')

function Test-IsStandalonePackage {
    param([Parameter(Mandatory)][string]$Name)
    return $UmbfyStandalonePackageNames -contains $Name
}

# Package ids a standalone package must not depend on, directly or transitively.
$UmbfyPackageIds = @('UMBFY.Umbraco.Shared', 'UMBFY.Umbraco.Hub')