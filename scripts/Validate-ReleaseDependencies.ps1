    # A standalone package (ADR-0019 D1) ships with no UMBFY dependency at all, so there is
    # nothing to require and nothing to resolve on a feed. Invert the rule: every UMBFY id
    # becomes forbidden, which still fails the release if one is ever added by accident.
    $standaloneName = $null
    if ($packageId -like 'UMBFY.Umbraco.*') {
        $standaloneName = $packageId.Substring('UMBFY.Umbraco.'.Length)
    }
    if ($standaloneName -and (Test-IsStandalonePackage $standaloneName)) {
        Write-Host "$packageId is a standalone package: requiring no UMBFY dependency."
        $RequiredPackageIds = @()
        $ForbiddenPackageIds = @($ForbiddenPackageIds + $UmbfyPackageIds | Select-Object -Unique)
    }