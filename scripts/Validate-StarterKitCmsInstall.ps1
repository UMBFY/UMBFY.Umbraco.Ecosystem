[CmdletBinding()]
param(
    [ValidateSet('17', '18', 'Both')]
    [string]$UmbracoMajor = 'Both',

    [string]$NupkgPath = '',

    [int]$StartupTimeoutSeconds = 240,

    # Budget for the first-start schema install, which answers 503 until it finishes. Separate from
    # $StartupTimeoutSeconds: the runtime reports Run long before the install does, and on a cold machine
    # running both channels the install alone can outlast the runtime probe's budget (V1 issue #266).
    [int]$InstallTimeoutSeconds = 900,

    [switch]$SkipSmoke,

    [switch]$KeepRuns
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'common.ps1')

$repo = Get-RepoRoot
$templatesRoot = Join-Path $repo 'tests/StarterKit/CleanHost'
$runId = [DateTimeOffset]::UtcNow.ToString('yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$reportRoot = Join-Path $repo "artifacts/starter-kit/runs/$runId/reports"
$aggregateReport = Join-Path $repo "artifacts/starter-kit/reports/$runId.json"
New-Item -ItemType Directory -Force -Path $reportRoot | Out-Null
New-Item -ItemType Directory -Force -Path (Split-Path $aggregateReport -Parent) | Out-Null

$adminUser = if ($env:UMBFY_SK001_ADMIN_EMAIL) { $env:UMBFY_SK001_ADMIN_EMAIL } else { 'admin@local.test' }
$adminPassword = if ($env:UMBFY_SK001_ADMIN_PASSWORD) { $env:UMBFY_SK001_ADMIN_PASSWORD } else {
    if ($env:UMBFY_ENV021_ADMIN_PASSWORD) { $env:UMBFY_ENV021_ADMIN_PASSWORD } else { 'Sk00_1_Val!dation_P@ss1' }
}

$channels = @()
if ($UmbracoMajor -in @('17', 'Both')) { $channels += '17' }
if ($UmbracoMajor -in @('18', 'Both')) { $channels += '18' }

$baselineFixture = Get-Content -LiteralPath (Join-Path $templatesRoot 'Fixtures/expected-baseline.json') -Raw | ConvertFrom-Json
$installedFixture = Get-Content -LiteralPath (Join-Path $templatesRoot 'Fixtures/expected-installed.json') -Raw | ConvertFrom-Json

function Write-Step([string]$Message) {
    Write-Host ""
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Stop-HostProcess([System.Diagnostics.Process]$Proc) {
    if ($null -eq $Proc) { return }
    try {
        if (-not $Proc.HasExited) {
            $Proc.Kill($true)
            $null = $Proc.WaitForExit(15000)
        }
    }
    catch {
        Write-Warning "Failed to stop process $($Proc.Id): $($_.Exception.Message)"
    }
}

function Wait-RuntimeRun([string]$BaseUrl, [string]$Label, [string]$LogFile) {
    Write-Step "Waiting for $Label RuntimeLevel.Run (timeout ${StartupTimeoutSeconds}s)"
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($StartupTimeoutSeconds)
    $lastError = $null
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        try {
            $raw = Invoke-WebRequest -Uri "$BaseUrl/__umbfy/validation/runtime" -UseBasicParsing -TimeoutSec 5
            $status = $raw.Content | ConvertFrom-Json
            if ($status.isRun -eq $true -or $status.runtimeLevel -eq 'Run') {
                Write-Host "$Label ready: RuntimeLevel=$($status.runtimeLevel)"
                return $status
            }
            Write-Host "  current=$($status.runtimeLevel)"
        }
        catch {
            $lastError = $_.Exception.Message
            Write-Host "  waiting... $lastError"
        }
        Start-Sleep -Seconds 3
    }

    $tail = ''
    if (Test-Path $LogFile) {
        $tail = (Get-Content -LiteralPath $LogFile -Tail 80) -join "`n"
    }
    throw "$Label did not reach RuntimeLevel.Run within ${StartupTimeoutSeconds}s. Last=$lastError`nLOG TAIL:`n$tail"
}

function Test-BackOfficeAuth([string]$BaseUrl) {
    # The Starter Kit answers 503 (Retry-After) while its first-start upgrade runs. On a fresh database the runtime
    # probe can get through before that gate closes, so a 503 here means "not ready yet", not a failed login.
    $started = [DateTimeOffset]::UtcNow
    $deadline = $started.AddSeconds($InstallTimeoutSeconds)
    $announced = $false
    while ($true) {
        $auth = Invoke-BackOfficeAuthOnce -BaseUrl $BaseUrl
        $waited = [int][Math]::Round(([DateTimeOffset]::UtcNow - $started).TotalSeconds)
        if ($auth['ok'] -or $auth['statusCode'] -ne 503 -or [DateTimeOffset]::UtcNow -ge $deadline) {
            $auth['waitedSeconds'] = $waited
            if ($auth['ok'] -and $waited -ge 10) {
                Write-Host "  backoffice ready after ${waited}s (first-start install)"
            }
            if (-not $auth['ok'] -and $auth['statusCode'] -eq 503) {
                $auth['detail'] = "still 503 after ${waited}s; the first-start install did not finish inside " +
                    "InstallTimeoutSeconds ($InstallTimeoutSeconds). Raise it, or look for an install that never completes."
            }
            return $auth
        }
        if (-not $announced) {
            Write-Host "  backoffice busy (503): the first-start install is running, waiting up to ${InstallTimeoutSeconds}s"
            $announced = $true
        }
        Start-Sleep -Seconds 3
    }
}

function Invoke-BackOfficeAuthOnce([string]$BaseUrl) {
    $loginUri = "$BaseUrl/umbraco/management/api/v1/security/back-office/login"
    $body = @{ username = $adminUser; password = $adminPassword } | ConvertTo-Json -Compress
    try {
        $resp = Invoke-WebRequest -Uri $loginUri -Method POST -Body $body -ContentType 'application/json' -UseBasicParsing -TimeoutSec 30
        if ($resp.StatusCode -ge 200 -and $resp.StatusCode -lt 300) {
            return @{ ok = $true; statusCode = [int]$resp.StatusCode; detail = 'login succeeded'; pendingUi = $true }
        }
        return @{ ok = $false; statusCode = [int]$resp.StatusCode; detail = "unexpected status $($resp.StatusCode)"; pendingUi = $false }
    }
    catch {
        $code = $null
        if ($_.Exception.Response) {
            try { $code = [int]$_.Exception.Response.StatusCode } catch { }
        }
        # Umbraco may require antiforgery / different payload shape across channels.
        # Treat 400 with validation body differently from connection failures.
        if ($code -eq 400 -or $code -eq 401) {
            # Fallback: backoffice shell must be reachable after Run.
            try {
                $bo = Invoke-WebRequest -Uri "$BaseUrl/umbraco" -UseBasicParsing -TimeoutSec 15 -MaximumRedirection 5
                if ($bo.StatusCode -ge 200 -and $bo.StatusCode -lt 400) {
                    return @{
                        ok         = $true
                        statusCode = [int]$bo.StatusCode
                        detail     = "login endpoint returned $code; backoffice shell reachable (browser UI verification pending)"
                        pendingUi  = $true
                    }
                }
            }
            catch { }
        }
        return @{ ok = $false; statusCode = $code; detail = $_.Exception.Message; pendingUi = $false }
    }
}

# Optional smoke sections of the validation host's /starter-kit payload. Under Set-StrictMode a missing
# property throws, so read them through PSObject.Properties: absent sections are recorded as pending.
function Get-OptionalProperty($Object, [string]$Name) {
    $prop = $Object.PSObject.Properties[$Name]
    if ($null -eq $prop) { return $null }
    return $prop.Value
}

function Assert-InventoryClean($Inventory, $Label) {
    if ($Inventory.cleanStarterKitDetected -eq $true) {
        throw "${Label}: third-party Clean starter kit schema/content detected. unexpectedDocTypes=$($Inventory.unexpectedDocumentTypes | ConvertTo-Json -Compress) unexpectedTemplates=$($Inventory.unexpectedTemplates | ConvertTo-Json -Compress)"
    }
    if ([int]$Inventory.rootContentCount -gt [int]$baselineFixture.maxRootContentCount) {
        throw "${Label}: unexpected root content count $($Inventory.rootContentCount)"
    }
}

function Invoke-CleanHost {
    <#
        Runs Run-StarterKitCleanHost.ps1 and returns its metadata.

        The child's output deliberately goes to the log instead of being captured.
        It used to be captured into a variable and parsed with Select-Object -Last 1,
        so a nested failure (for example Add-UmbfyDependenciesToFeed packing Hub into
        the local feed) never reached the log: the script died before writing its
        JSON, and the last line of the swallowed build output was parsed instead,
        reporting "Conversion from JSON failed ... Unexpected character ... value: T"
        rather than the actual error. The metadata is read from host-meta.json, which
        the child already writes to the scenario directory.
    #>
    param(
        [Parameter(Mandatory)][string[]]$ScriptArgs,
        [Parameter(Mandatory)][string]$Channel,
        [Parameter(Mandatory)][string]$Scenario,
        [Parameter(Mandatory)][string]$Label
    )

    # Out-Host, not a bare call: the child's success stream would otherwise become
    # part of this function's return value and the caller would get an array of log
    # lines with the metadata object buried at the end.
    & pwsh @ScriptArgs | Out-Host
    $exit = $LASTEXITCODE

    if ($exit -ne 0) {
        throw "Clean host run failed (exit $exit) for $Label. The cause is in the output above."
    }

    $metaPath = Join-Path $repo "artifacts/starter-kit/runs/$runId/u$Channel/$Scenario/host-meta.json"
    if (-not (Test-Path -LiteralPath $metaPath)) {
        throw "Clean host run for $Label reported success but wrote no metadata at $metaPath."
    }

    return (Get-Content -LiteralPath $metaPath -Raw | ConvertFrom-Json)
}

function Start-ScenarioHost {
    param(
        [string]$Channel,
        [string]$Scenario,
        [string]$Urls
    )

    Write-Step "Initialize DB $Channel/$Scenario"
    $null = & (Join-Path $PSScriptRoot 'Initialize-StarterKitTestDb.ps1') -Channel $Channel -Scenario $Scenario -RunId $runId

    Write-Step "Build & start host $Channel/$Scenario"
    $args = @(
        '-File', (Join-Path $PSScriptRoot 'Run-StarterKitCleanHost.ps1'),
        '-Channel', $Channel,
        '-Scenario', $Scenario,
        '-RunId', $runId,
        '-Urls', $Urls,
        '-StartupTimeoutSeconds', "$StartupTimeoutSeconds"
    )
    if ($NupkgPath) {
        $args += @('-NupkgPath', $NupkgPath)
    }
    $meta = Invoke-CleanHost -ScriptArgs $args -Channel $Channel -Scenario $Scenario -Label "$Channel/$Scenario"
    $proc = Get-Process -Id ([int]$meta.processId) -ErrorAction SilentlyContinue
    if ($null -eq $proc) {
        throw "Host process $($meta.processId) exited immediately. See $($meta.logFile)"
    }
    return @{ Meta = $meta; Process = $proc; BaseUrl = $Urls.TrimEnd('/') }
}

function Invoke-ScenarioValidation {
    param(
        [string]$Channel,
        [ValidateSet('baseline', 'installed')]
        [string]$Scenario
    )

    $httpPort = Get-Random -Minimum 45000 -Maximum 56000
    $urls = "http://127.0.0.1:$httpPort"
    $hostInfo = $null
    $result = [ordered]@{
        channel  = $Channel
        scenario = $Scenario
        passed   = $false
        checks   = [ordered]@{}
        pending  = @()
        errors   = @()
    }

    try {
        $hostInfo = Start-ScenarioHost -Channel $Channel -Scenario $Scenario -Urls $urls
        $base = $hostInfo.BaseUrl
        $logFile = [string]$hostInfo.Meta.logFile

        $runtime = Wait-RuntimeRun -BaseUrl $base -Label "$Channel/$Scenario" -LogFile $logFile
        $result.checks.runtimeLevel = $runtime.runtimeLevel
        $result.checks.isRun = $true

        $auth = Test-BackOfficeAuth -BaseUrl $base
        $result.checks.backofficeAuth = $auth
        if (-not $auth['ok']) {
            throw "Backoffice authentication failed: $($auth['detail'])"
        }
        if ($auth.ContainsKey('pendingUi') -and $auth['pendingUi']) {
            $result.pending += 'Browser UI backoffice verification'
        }

        $result.checks.package = @{
            version  = [string]$hostInfo.Meta.packageVersion
            sha256   = [string]$hostInfo.Meta.packageSha256
            sourceId = [string]$hostInfo.Meta.packageSourceId
            builtUtc = [string]$hostInfo.Meta.packageBuiltUtc
        }

        $invRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/inventory" -UseBasicParsing -TimeoutSec 30
        $inventory = $invRaw.Content | ConvertFrom-Json
        $result.checks.inventory = $inventory
        Assert-InventoryClean -Inventory $inventory -Label "$Channel/$Scenario"

        if ($Scenario -eq 'installed') {
            # V1 issue #266: the inventory read above is a snapshot taken as soon as the runtime answers, and
            # the package's schema install can still be running then: earlier runs reported zero document
            # types on one channel and a partial count on the other while both databases actually held the
            # full set, and nothing failed, because the assertions that read the inventory sat behind
            # endpoint-shape checks that never matched. Drive the install to completion through the one
            # endpoint that reports it, then re-read the inventory and assert it, so an install that does not
            # provision its schema fails the gate instead of passing quietly.
            $fcSmokeRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/foundation-components/smoke" -UseBasicParsing -TimeoutSec 300
            $fcSmoke = $fcSmokeRaw.Content | ConvertFrom-Json
            if ($fcSmoke.schemaSuccess -ne $true) {
                throw "${Channel}/${Scenario}: component schema install did not succeed: $($fcSmoke | ConvertTo-Json -Compress)"
            }
            if ($fcSmoke.hasHeader -ne $true -or $fcSmoke.hasHero -ne $true -or $fcSmoke.hasFooter -ne $true) {
                throw "${Channel}/${Scenario}: site chrome did not render on a clean install: $($fcSmoke | ConvertTo-Json -Compress)"
            }
            if ($fcSmoke.containsUnsafeScriptInjection -eq $true) {
                throw "${Channel}/${Scenario}: rendered markup contains a javascript: URL"
            }

            $invRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/inventory" -UseBasicParsing -TimeoutSec 60
            $inventory = $invRaw.Content | ConvertFrom-Json
            $result.checks.inventory = $inventory
            Assert-InventoryClean -Inventory $inventory -Label "$Channel/$Scenario"

            $invTypes = @($inventory.documentTypeAliases)
            foreach ($alias in @($installedFixture.requiredDocumentTypeAliases)) {
                if ($invTypes -notcontains $alias) {
                    throw "${Channel}/${Scenario}: Element/Document Type '$alias' missing after install. Installed schema version '$($fcSmoke.schemaVersion)'; inventory held $($invTypes.Count) types."
                }
            }
            if ([int]$invTypes.Count -lt [int]$installedFixture.minDocumentTypeCount) {
                throw "${Channel}/${Scenario}: only $($invTypes.Count) document types after install, expected at least $($installedFixture.minDocumentTypeCount). Installed schema version '$($fcSmoke.schemaVersion)'."
            }
            $result.checks.schemaInstall = @{
                schemaVersion = $fcSmoke.schemaVersion
                documentTypeCount = $invTypes.Count
                headerHtmlBytes = $fcSmoke.headerHtmlBytes
                heroHtmlBytes = $fcSmoke.pageHtmlBytes
                footerHtmlBytes = $fcSmoke.footerHtmlBytes
            }

            $skRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/starter-kit" -UseBasicParsing -TimeoutSec 30
            $sk = $skRaw.Content | ConvertFrom-Json
            $result.checks.starterKit = $sk
            if ($sk.packageId -ne $installedFixture.packageId) {
                throw "Package id mismatch: $($sk.packageId)"
            }
            if ($sk.activeThemeId -ne $installedFixture.defaultThemeId -and $sk.defaultThemeId -ne $installedFixture.defaultThemeId) {
                throw "Neutral theme not active/default: $($sk | ConvertTo-Json -Compress)"
            }
            if ($sk.textSectionComponentId -ne $installedFixture.textSectionComponentId) {
                throw "Text section component missing: $($sk | ConvertTo-Json -Compress)"
            }
            if ($null -ne (Get-OptionalProperty $sk 'designSystem')) {
                if ($sk.designSystem.lightValid -ne $true -or $sk.designSystem.darkValid -ne $true) {
                    throw "Design System presets failed validation: $($sk.designSystem | ConvertTo-Json -Compress)"
                }
                if ($sk.designSystem.cssContainsPrimary -ne $true) {
                    throw "CSS generation missing --umbfy-color-primary"
                }
            }
            if ($null -ne (Get-OptionalProperty $sk 'themeEngine')) {
                if ([int]$sk.themeEngine.inheritanceChainLength -lt 1) {
                    throw "Theme Engine inheritance missing: $($sk.themeEngine | ConvertTo-Json -Compress)"
                }
                if ([int]$sk.themeEngine.buttonPresetCount -lt 1) {
                    throw "Theme Engine button presets missing: $($sk.themeEngine | ConvertTo-Json -Compress)"
                }
                if ($sk.themeEngine.siteFallbackThemeId -ne $installedFixture.defaultThemeId) {
                    throw "Theme Engine site fallback expected neutral: $($sk.themeEngine | ConvertTo-Json -Compress)"
                }
            }
            if ($null -ne (Get-OptionalProperty $sk 'propertyEditors')) {
                if ([int]$sk.propertyEditors.catalogCount -lt 10) {
                    throw "Property editor catalog incomplete: $($sk.propertyEditors | ConvertTo-Json -Compress)"
                }
                if ($sk.propertyEditors.colorPresetValid -ne $true) {
                    throw "Property editor color preset validation failed"
                }
                if ($sk.propertyEditors.mutationGateIsBackofficeAware -ne $true -or $sk.propertyEditors.mutationGateIsNotPermissive -ne $true) {
                    throw "Permissive theme mutation gate still registered: $($sk.propertyEditors | ConvertTo-Json -Compress)"
                }
                $harness = Invoke-WebRequest -Uri "$base/__umbfy/validation/property-editors/harness" -UseBasicParsing -TimeoutSec 30
                if ($harness.StatusCode -ne 200 -or $harness.Content -notmatch 'UMBFY Property Editor Asset Harness') {
                    throw "Property editor harness page missing"
                }
            }
            if ($null -ne (Get-OptionalProperty $sk 'assetPipeline')) {
                if ($sk.assetPipeline.assetExists -ne $true -or $sk.assetPipeline.hashesMatch -ne $true) {
                    throw "Asset pipeline publish/resolve failed: $($sk.assetPipeline | ConvertTo-Json -Compress)"
                }
                if ($sk.assetPipeline.scopedThemeSelector -ne $true -or $sk.assetPipeline.buttonPresetCss -ne $true) {
                    throw "Compiled theme CSS missing scope/button presets: $($sk.assetPipeline | ConvertTo-Json -Compress)"
                }
                $smokeRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/asset-pipeline/smoke" -UseBasicParsing -TimeoutSec 30
                $smoke = $smokeRaw.Content | ConvertFrom-Json
                $cssResp = Invoke-WebRequest -Uri "$base$($smoke.fetchUrl)" -UseBasicParsing -TimeoutSec 30
                if ($cssResp.StatusCode -ne 200) {
                    throw "Theme CSS asset HTTP fetch failed: $($cssResp.StatusCode)"
                }
                $cc = [string]$cssResp.Headers['Cache-Control']
                if ($cc -notmatch 'immutable' -or $cc -notmatch 'max-age=31536000') {
                    throw "Theme CSS missing immutable Cache-Control: $cc"
                }
                if ($cssResp.Headers['Content-Type'] -notmatch 'text/css') {
                    throw "Theme CSS Content-Type incorrect: $($cssResp.Headers['Content-Type'])"
                }
                $result.checks.assetPipeline = @{
                    contentHash = $sk.assetPipeline.contentHash
                    fetchUrl = $smoke.fetchUrl
                    cacheControl = $cc
                    bytes = $cssResp.RawContentLength
                }
            }
            else {
                $result.pending += 'SK-04 asset pipeline: the clean host does not report compiled theme CSS, so publish/serve is not asserted here'
            }

            if ($null -ne (Get-OptionalProperty $sk 'componentFramework')) {
                $cf = $sk.componentFramework
                if ($cf.schemaSuccess -ne $true) {
                    throw "Component schema install failed: $($cf | ConvertTo-Json -Depth 6 -Compress)"
                }
                if ($cf.renderSuccess -ne $true -or $cf.markupContainsHeading -ne $true -or $cf.markupContainsButton -ne $true) {
                    throw "Component render smoke failed: $($cf | ConvertTo-Json -Compress)"
                }
                if ($cf.contentElementAlias -ne 'umbfyTextSection' -or $cf.settingsElementAlias -ne 'umbfyTextSectionSettings') {
                    throw "Block Grid element alias mapping incorrect: $($cf | ConvertTo-Json -Compress)"
                }
                # Re-fetch inventory after schema ensure — U18 content-type cache can lag GetAll()
                # behind Get(key) immediately after Element/Document Type creation.
                $invRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/inventory" -UseBasicParsing -TimeoutSec 30
                $inventory = $invRaw.Content | ConvertFrom-Json
                $result.checks.inventory = $inventory
                $invTypes = @($inventory.documentTypeAliases)
                foreach ($alias in @('umbfyTextSection','umbfyTextSectionSettings','umbfyButton','umbfySk05DemoPage','umbfySk06DemoPage','umbfySk07DemoPage')) {
                    if ($invTypes -notcontains $alias) {
                        throw "Expected Element/Document Type '$alias' missing after schema install. inventory=$($invTypes -join ',')"
                    }
                }
                $cfSmokeRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/component-framework/smoke" -UseBasicParsing -TimeoutSec 30
                $cfSmoke = $cfSmokeRaw.Content | ConvertFrom-Json
                if ($cfSmoke.renderSuccess -ne $true -or $cfSmoke.containsSection -ne $true -or $cfSmoke.containsUnsafeScript -eq $true) {
                    throw "Component framework smoke endpoint failed: $($cfSmoke | ConvertTo-Json -Compress)"
                }
                $result.checks.componentFramework = @{
                    schemaVersion = $cf.schemaVersion
                    renderLatencyMs = $cf.renderLatencyMs
                    markupHtmlBytes = $cf.markupHtmlBytes
                    stylesheetUrl = $cf.stylesheetUrl
                    assetDependencyCount = $cf.assetDependencyCount
                    smokeHtmlBytes = $cfSmoke.htmlBytes
                }
            }
            else {
                $result.pending += 'SK-05 component framework: Block Grid element aliases are asserted from the inventory, the render is not'
            }

            if ($null -ne (Get-OptionalProperty $sk 'foundationComponents')) {
                $fc = $sk.foundationComponents
                if ($fc.heroRegistered -ne $true -or $fc.headerRegistered -ne $true -or $fc.footerRegistered -ne $true) {
                    throw "Foundation components missing from registry: $($fc | ConvertTo-Json -Compress)"
                }
                if ($fc.headerHasMobileToggle -ne $true -or $fc.heroHasTwoButtons -ne $true -or $fc.footerHasSocial -ne $true) {
                    throw "Foundation render smoke failed: $($fc | ConvertTo-Json -Compress)"
                }
                if ($fc.heroElementAlias -ne 'umbfyHero') {
                    throw "Hero Block Grid alias incorrect: $($fc.heroElementAlias)"
                }
                $fcSmokeRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/foundation-components/smoke" -UseBasicParsing -TimeoutSec 30
                $fcSmoke = $fcSmokeRaw.Content | ConvertFrom-Json
                if ($fcSmoke.schemaSuccess -ne $true -or $fcSmoke.hasHeader -ne $true -or $fcSmoke.hasHero -ne $true -or $fcSmoke.hasFooter -ne $true -or $fcSmoke.containsUnsafeScriptInjection -eq $true) {
                    throw "Foundation components smoke endpoint failed: $($fcSmoke | ConvertTo-Json -Compress)"
                }
                $result.checks.foundationComponents = @{
                    registeredComponentCount = $fc.registeredComponentCount
                    headerHtmlBytes = $fc.headerHtmlBytes
                    heroHtmlBytes = $fc.heroHtmlBytes
                    footerHtmlBytes = $fc.footerHtmlBytes
                    smokePageHtmlBytes = $fcSmoke.pageHtmlBytes
                    hasMobileNavScript = $fcSmoke.hasMobileNavScript
                }
                $result.pending += 'Authenticated Block Grid document workspace browser UI'
            }
            else {
                $result.pending += 'SK-06 foundation components: schema install and header/hero/footer render are asserted above'
            }

            if ($null -ne (Get-OptionalProperty $sk 'marketingComponents')) {
                $mc = $sk.marketingComponents
                if ($mc.featureGridRegistered -ne $true -or $mc.ctaRegistered -ne $true -or $mc.faqRegistered -ne $true) {
                    throw "Marketing components missing from registry: $($mc | ConvertTo-Json -Compress)"
                }
                if ($mc.featureHasThreeItems -ne $true -or $mc.ctaHasTwoButtons -ne $true -or $mc.faqUsesDetails -ne $true) {
                    throw "Marketing render smoke failed: $($mc | ConvertTo-Json -Compress)"
                }
                if ($mc.featureElementAlias -ne 'umbfyFeatureGrid' -or $mc.ctaElementAlias -ne 'umbfyCtaBanner') {
                    throw "Marketing Block Grid aliases incorrect: $($mc | ConvertTo-Json -Compress)"
                }
                $mcSmokeRaw = Invoke-WebRequest -Uri "$base/__umbfy/validation/marketing-components/smoke" -UseBasicParsing -TimeoutSec 30
                $mcSmoke = $mcSmokeRaw.Content | ConvertFrom-Json
                if ($mcSmoke.hasFeatureGrid -ne $true -or $mcSmoke.hasCta -ne $true -or $mcSmoke.hasTwoButtonStyles -ne $true -or $mcSmoke.containsUnsafeScriptInjection -eq $true) {
                    throw "Marketing components smoke endpoint failed: $($mcSmoke | ConvertTo-Json -Compress)"
                }
                $result.checks.marketingComponents = @{
                    registeredMarketingCount = $mc.registeredMarketingCount
                    featureHtmlBytes = $mc.featureHtmlBytes
                    ctaHtmlBytes = $mc.ctaHtmlBytes
                    schemaVersion = $mc.schemaVersion
                    smokePageHtmlBytes = $mcSmoke.pageHtmlBytes
                    hasTabsScript = $mcSmoke.hasTabsScript
                }
                $result.pending += 'Authenticated Block Grid document workspace browser UI'
            }
            else {
                $result.pending += 'SK-07 marketing components: the clean host does not report the marketing registry'
            }

            # Static web assets / manifests from build output
            $hostScratch = [string]$hostInfo.Meta.hostScratch
            $swaFiles = @(Get-ChildItem -Path (Join-Path $hostScratch 'obj') -Recurse -File -ErrorAction SilentlyContinue |
                Where-Object { $_.Name -like 'staticwebassets*.json' -or ($_.Extension -eq '.props' -and $_.Name -match 'StaticWebAssets|staticwebassets') })
            if ($swaFiles.Count -eq 0) {
                throw "${Channel}/${Scenario}: no static web asset manifests after NuGet install"
            }
            $swaText = (@($swaFiles | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw -ErrorAction SilentlyContinue }) -join "`n")
            foreach ($asset in $installedFixture.requiredStaticAssets) {
                # Build a separator-flexible regex: Escape each segment, join with [/\\]
                $segments = $asset -split '/'
                $pattern = ($segments | ForEach-Object { [regex]::Escape($_) }) -join '[/\\]'
                if ($swaText -notmatch $pattern) {
                    throw "${Channel}/${Scenario}: static web assets missing $asset"
                }
            }
            $result.checks.staticWebAssets = $true
            $result.pending += [string[]]$installedFixture.pendingCorporateChecks
        }
        else {
            $result.pending += [string[]]$baselineFixture.pendingCorporateChecks
        }

        # Restart / persistence: stop, relaunch against same DB without reinstall side effects.
        Write-Step "Restart persistence check $Channel/$Scenario"
        $dbFile = [string]$hostInfo.Meta.dbFile
        if (-not (Test-Path $dbFile)) {
            throw "Database file missing before restart: $dbFile"
        }
        $dbSizeBefore = (Get-Item -LiteralPath $dbFile).Length
        Stop-HostProcess -Proc $hostInfo.Process
        Start-Sleep -Seconds 2

        $restartPort = Get-Random -Minimum 45000 -Maximum 56000
        $restartUrls = "http://127.0.0.1:$restartPort"
        $restartArgs = @(
            '-File', (Join-Path $PSScriptRoot 'Run-StarterKitCleanHost.ps1'),
            '-Channel', $Channel,
            '-Scenario', $Scenario,
            '-RunId', $runId,
            '-Urls', $restartUrls,
            '-StartupTimeoutSeconds', "$StartupTimeoutSeconds",
            '-SkipRestoreBuild'
        )
        if ($NupkgPath) { $restartArgs += @('-NupkgPath', $NupkgPath) }
        # Re-init is NOT called — same RunId/scenario keeps the DB. Host scratch is recreated but DB path is unchanged.
        $restartMeta = Invoke-CleanHost -ScriptArgs $restartArgs -Channel $Channel -Scenario $Scenario -Label "$Channel/$Scenario-restart"
        $restartProc = Get-Process -Id ([int]$restartMeta.processId) -ErrorAction SilentlyContinue
        $hostInfo = @{ Meta = $restartMeta; Process = $restartProc; BaseUrl = $restartUrls.TrimEnd('/') }

        $runtime2 = Wait-RuntimeRun -BaseUrl $hostInfo.BaseUrl -Label "$Channel/$Scenario-restart" -LogFile ([string]$restartMeta.logFile)
        $dbSizeAfter = (Get-Item -LiteralPath $dbFile).Length
        if ($dbSizeAfter -le 0) {
            throw "Database empty after restart"
        }
        $result.checks.persistence = @{
            runtimeLevel     = $runtime2.runtimeLevel
            dbBytesBefore    = $dbSizeBefore
            dbBytesAfter     = $dbSizeAfter
            sameDbFile       = $true
            packageSha256    = [string]$restartMeta.packageSha256
            packageSourceId  = [string]$restartMeta.packageSourceId
        }

        if ($Scenario -eq 'installed') {
            # A restart that cannot name its artifact proves nothing about the build that survived it (#266).
            $installedId = [string]$result.checks.package.sourceId
            $restartId = [string]$restartMeta.packageSourceId
            if (-not $restartId) {
                throw "The restarted host could not name the package it is running."
            }
            if ($restartId -ne $installedId) {
                throw "The restarted host is running $restartId; the install ran $installedId."
            }
            if ([string]$restartMeta.packageSha256 -ne [string]$result.checks.package.sha256) {
                throw "The restarted host's package hashes to $($restartMeta.packageSha256); the install ran $($result.checks.package.sha256)."
            }
        }

        $result.passed = $true
        Write-Host "PASS: $Channel/$Scenario" -ForegroundColor Green
    }
    catch {
        $result.errors += $_.Exception.Message
        Write-Host "FAIL: $Channel/$Scenario — $($_.Exception.Message)" -ForegroundColor Red
        # Preserve failure artifacts (logs already under scenario root)
    }
    finally {
        if ($null -ne $hostInfo -and $null -ne $hostInfo.Process) {
            Stop-HostProcess -Proc $hostInfo.Process
        }
        # Safe cleanup of host scratch only (never development DBs)
        try {
            $scratch = if ($hostInfo -and $hostInfo.Meta) { [string]$hostInfo.Meta.hostScratch } else { $null }
            if ($scratch -and (Test-Path $scratch) -and $scratch -match 'umbfy-sk001-' -and -not $KeepRuns) {
                Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction SilentlyContinue
            }
        }
        catch { }
    }

    $scenarioReport = Join-Path $reportRoot "$Channel-$Scenario.json"
    ($result | ConvertTo-Json -Depth 10) | Set-Content -Path $scenarioReport -Encoding UTF8
    return $result
}

# --- Optional NuGet smoke (separate from CMS) ---
$smoke = $null
if (-not $SkipSmoke) {
    Write-Step 'NuGet package smoke (Validate-StarterKit-CleanInstall.ps1)'
    try {
        $smokeArgs = @('-File', (Join-Path $PSScriptRoot 'Validate-StarterKit-CleanInstall.ps1'), '-UmbracoMajor', $UmbracoMajor)
        if ($NupkgPath) { $smokeArgs += @('-NupkgPath', $NupkgPath) }
        & pwsh @smokeArgs
        $smoke = @{ passed = $true; detail = 'Validate-StarterKit-CleanInstall.ps1 succeeded' }
    }
    catch {
        $smoke = @{ passed = $false; detail = $_.Exception.Message }
        Write-Host "FAIL: NuGet smoke — $($_.Exception.Message)" -ForegroundColor Red
    }
}

$results = @()
foreach ($channel in $channels) {
    $results += Invoke-ScenarioValidation -Channel $channel -Scenario 'baseline'
    $results += Invoke-ScenarioValidation -Channel $channel -Scenario 'installed'
}

$failures = @($results | Where-Object { -not $_.passed })
$allPassed = $failures.Count -eq 0
if ($smoke -and -not $smoke['passed']) { $allPassed = $false }

# #266: name the artifact the run actually installed, so the evidence can be tied to a commit instead of to
# "whatever nupkg was in artifacts/packages that day".
$installedArtifact = $null
foreach ($r in $results) {
    if ($r.scenario -eq 'installed' -and $r.checks.Contains('package')) { $installedArtifact = $r.checks.package; break }
}

$aggregate = [ordered]@{
    runId                = $runId
    createdUtc           = [DateTimeOffset]::UtcNow.ToString('o')
    umbracoMajor         = $UmbracoMajor
    packageArtifact      = $installedArtifact
    nugetSmoke           = $smoke
    cmsScenarios         = $results
    passed               = $allPassed
    browserUiVerification = 'pending'
    pendingCorporate     = [string[]]$installedFixture.pendingCorporateChecks
    isolation            = @{
        artifactRoot = (Join-Path $repo 'artifacts/starter-kit')
        runRoot      = (Join-Path $repo "artifacts/starter-kit/runs/$runId")
        note         = 'Cleanup only targets umbfy-sk001-* temp hosts and marked artifacts/starter-kit runs. Development databases are never touched.'
    }
}

($aggregate | ConvertTo-Json -Depth 12) | Set-Content -Path $aggregateReport -Encoding UTF8
($aggregate | ConvertTo-Json -Depth 12) | Set-Content -Path (Join-Path $reportRoot 'aggregate.json') -Encoding UTF8

Write-Host ""
if ($allPassed) {
    Write-Host "VALID: Starter Kit CMS install ($runId) — all scenarios passed" -ForegroundColor Green
    exit 0
}

Write-Host "INVALID: Starter Kit CMS install ($runId) — see $aggregateReport" -ForegroundColor Red
exit 1
