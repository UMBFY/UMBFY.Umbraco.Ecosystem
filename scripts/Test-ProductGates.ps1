[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repositoryRoot
try {
    $npm = if (Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue) { 'npm.cmd' } else { 'npm' }
    $commands = @(
        @($npm, 'ci'),
        @($npm, 'run', 'lint'),
        @($npm, 'run', 'check'),
        @($npm, 'test'),
        @($npm, 'run', 'build'),
        @('dotnet', 'restore', 'src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests.csproj', '--configfile', 'NuGet.config', '-p:UmbracoChannel=17'),
        @('dotnet', 'test', 'src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests.csproj', '-c', 'Release', '-p:UmbracoChannel=17', '--no-restore'),
        @('dotnet', 'restore', 'src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj', '--configfile', 'NuGet.config', '-p:UmbracoChannel=17'),
        @('dotnet', 'test', 'src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj', '-c', 'Release', '-p:UmbracoChannel=17', '--no-restore'),
        @('dotnet', 'restore', 'UMBFY.Umbraco.Ecosystem.sln', '--configfile', 'NuGet.config', '-p:UmbracoChannel=18'),
        @('dotnet', 'build', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-restore', '-p:UmbracoChannel=18'),
        @('dotnet', 'test', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-build', '-p:UmbracoChannel=18'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'MediaOrder'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'MediaOrder'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'Collaboration'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'Collaboration')
    )
    foreach ($command in $commands) {
        $executable = [string]$command[0]
        $arguments = @($command | Select-Object -Skip 1)
        & $executable @arguments
        if ($LASTEXITCODE -ne 0) { throw "Product validation command failed ($LASTEXITCODE): $executable $($arguments -join ' ')" }
    }
}
finally { Pop-Location }
