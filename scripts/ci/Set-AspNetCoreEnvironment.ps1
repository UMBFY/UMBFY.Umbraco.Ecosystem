<#
.SYNOPSIS
    Stamps ASPNETCORE_ENVIRONMENT into a published web.config.

.DESCRIPTION
    scripts/Publish-EcosystemHosts.ps1 bakes EnvironmentName=Production into the publish output.
    Until live Stripe keys exist the hosts must run as Staging instead — Production rejects
    Ecosystem:Commerce:Provider=Test outright and the API will not start — so the deploy rewrites
    the value rather than keeping a second publish path.

    Shared IIS usually has no UI for environment variables, which is why this lives in web.config.

    Windows PowerShell 5.1 compatible.

.NOTES
    dotnet publish nests <system.webServer> inside <location path=".">, so a property path such as
    $doc.configuration.'system.webServer'.aspNetCore resolves to null. Match the element wherever it
    sits with //aspNetCore instead. This cost an afternoon on the website deploy; do not "simplify"
    it back to a property path.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $WebConfigPath,
    [Parameter(Mandatory)][ValidateSet('Production', 'Staging')][string] $EnvironmentName
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $WebConfigPath)) {
    throw "web.config not found at $WebConfigPath. IIS cannot host this publish output."
}

[xml]$doc = Get-Content $WebConfigPath

$aspNetCore = $doc.SelectSingleNode('//aspNetCore')
if (-not $aspNetCore) {
    throw "No <aspNetCore> element in $WebConfigPath."
}

$envVars = $aspNetCore.SelectSingleNode('environmentVariables')
if (-not $envVars) {
    $envVars = $doc.CreateElement('environmentVariables')
    [void]$aspNetCore.AppendChild($envVars)
}

$name = 'ASPNETCORE_ENVIRONMENT'
$node = $envVars.SelectSingleNode("environmentVariable[@name='$name']")
if (-not $node) {
    $node = $doc.CreateElement('environmentVariable')
    [void]$node.SetAttribute('name', $name)
    [void]$envVars.AppendChild($node)
}

[void]$node.SetAttribute('value', $EnvironmentName)
$doc.Save($WebConfigPath)

Write-Host "$WebConfigPath : $name = $EnvironmentName"
