[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Push-Location $repositoryRoot
try {
    $npm = if (Get-Command npm.cmd -CommandType Application -ErrorAction SilentlyContinue) { 'npm.cmd' } else { 'npm' }
    $nuGetConfig = 'NuGet.config'
    $restoreSecurityArguments = @()
    if ($env:UMBFY_NUGET_AUDIT_VERIFIED -eq '1') {
        if ($env:UMBFY_REPOSITORY_GATE_EXECUTION -ne '1' -or [string]::IsNullOrWhiteSpace($env:NUGET_PACKAGES)) { throw 'The external NuGet audit marker is restricted to the governed repository-gate boundary.' }
        $cachePath = [IO.Path]::GetFullPath($env:NUGET_PACKAGES)
        $temporaryPrefix = [IO.Path]::GetFullPath((Join-Path $repositoryRoot '.umbfy-repository-gate-temp-'))
        if (-not $cachePath.StartsWith($temporaryPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'The verified NuGet cache is outside the disposable repository-gate boundary.' }
        $restoreSecurityArguments = @('-p:NuGetAudit=false')
    }
    $commands = @(
        @($npm, 'ci'),
        @($npm, 'run', 'lint'),
        @($npm, 'run', 'check'),
        @($npm, 'test'),
        @($npm, 'run', 'build'),
        (@('dotnet', 'restore', 'src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests.csproj', '--configfile', $nuGetConfig, '--locked-mode', '-p:UmbracoChannel=17') + $restoreSecurityArguments),
        @('dotnet', 'test', 'src/Extensions/MediaOrder/tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests/UMBFY.Umbraco.MediaOrder.Umbraco17.Tests.csproj', '-c', 'Release', '-p:UmbracoChannel=17', '--no-restore'),
        (@('dotnet', 'restore', 'src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj', '--configfile', $nuGetConfig, '--locked-mode', '-p:UmbracoChannel=17') + $restoreSecurityArguments),
        @('dotnet', 'test', 'src/Extensions/Collaboration/tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests/UMBFY.Umbraco.Collaboration.Umbraco17.Tests.csproj', '-c', 'Release', '-p:UmbracoChannel=17', '--no-restore'),
        (@('dotnet', 'restore', 'UMBFY.Umbraco.Ecosystem.sln', '--configfile', $nuGetConfig, '--locked-mode', '-p:UmbracoChannel=18') + $restoreSecurityArguments),
        @('dotnet', 'build', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-restore', '-p:UmbracoChannel=18'),
        @('dotnet', 'test', 'UMBFY.Umbraco.Ecosystem.sln', '-c', 'Release', '--no-build', '-p:UmbracoChannel=18'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'MediaOrder', '-SkipRestore'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'MediaOrder'),
        @('pwsh', './scripts/Pack-Extension.ps1', '-Name', 'Collaboration', '-SkipRestore'),
        @('pwsh', './scripts/Validate-Package.ps1', '-Name', 'Collaboration')
    )
    foreach ($command in $commands) {
        $executable = [string]$command[0]
        $arguments = @($command | Select-Object -Skip 1)
        & $executable @arguments
        if ($LASTEXITCODE -ne 0) { throw "Product validation command failed ($LASTEXITCODE): $executable $($arguments -join ' ')" }
    }
}
finally {
    & dotnet build-server shutdown *> $null
    Pop-Location
}
