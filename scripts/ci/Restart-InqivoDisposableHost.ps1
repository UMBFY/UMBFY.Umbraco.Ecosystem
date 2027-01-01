#requires -Version 7.2
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')

# Only restart the fresh, explicitly owned preview host created by the Inqivo browser runner.
if ($env:UMBFY_CI_DISPOSABLE -ne 'true' -or
    $env:UMBFY__Inqivo__WorkflowProcessor__Enabled -ne 'false' -or
    -not $env:UMBFY_CI_INQIVO_WORKSPACE) {
    throw 'Restart requires an owned, delivery-disabled disposable Inqivo host.'
}
$workspace = [IO.Path]::GetFullPath($env:UMBFY_CI_INQIVO_WORKSPACE)
$root = [IO.Path]::GetFullPath((Join-Path (Get-CiRepoRoot) 'artifacts/ci-workspaces'))
if ((Split-Path -Parent $workspace) -ne $root -or
    (Split-Path -Leaf $workspace) -notmatch '^inqivo-deployment-[a-f0-9]{32}$') {
    throw 'Refusing to restart a host outside the generated Inqivo workspace.'
}
$statePath = Join-Path $workspace 'run.json'
$state = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json
$publishDir = Join-Path $workspace 'app'
$db = Join-Path $workspace 'data/ci-A.sqlite.db'
$keys = Join-Path $workspace 'keys'
$evidence = [IO.Path]::GetFullPath($env:UMBFY_CI_EVIDENCE)
$seed = Join-Path $evidence 'seed.json'
$baseUrl = [uri]$state.baseUrl
if ($state.hostKind -ne 'validation-host-project-reference' -or $state.role -ne 'A' -or
    $state.channel -ne $env:UMBFY_CI_UMBRACO_CHANNEL -or
    $state.workspace -ne $workspace -or $state.publishDir -ne $publishDir -or
    $state.sqlite -ne $db -or $state.evidence -ne $evidence -or $state.seed -ne $seed -or
    $env:UMBFY_CI_SEED_MANIFEST -ne $seed -or
    $env:UMBFY_CI_BASE_URL -ne [string]$state.baseUrl -or
    $baseUrl.Scheme -ne 'http' -or $baseUrl.Host -ne '127.0.0.1' -or
    $baseUrl.AbsolutePath -ne '/' -or $baseUrl.Query -or $baseUrl.Fragment -or $baseUrl.UserInfo -or
    $env:UMBFY__DataProtection__KeysPath -ne $keys -or
    $env:UMBFY__DataProtection__ApplicationName -ne (Split-Path -Leaf $workspace) -or
    -not (Test-Path -LiteralPath $db -PathType Leaf) -or
    -not (Test-Path -LiteralPath $keys -PathType Container) -or
    @(Get-ChildItem -LiteralPath $keys -Filter 'key-*.xml' -File).Count -eq 0) {
    throw 'Refusing to restart: disposable state, database, URL or key ring did not match.'
}

$oldSeed = Get-Content -LiteralPath $seed -Raw | ConvertFrom-Json
$oldPid = [int]$state.pid
$oldProcess = Get-Process -Id $oldPid -ErrorAction Stop
$null = $oldProcess.Handle
Stop-OwnedProcessTree -RootProcessId $oldPid -OwnedPath $publishDir
if (-not $oldProcess.WaitForExit(15000)) { throw 'The owned preview process did not stop.' }
$oldProcess.Dispose()
# Require fresh fixture readiness, not a stale seed or a response from the old process.
Remove-Item -LiteralPath $seed -Force

$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = [string]$state.baseUrl
$env:UMBFY_CI_PUBLIC_URL = "$($state.baseUrl)/"
$env:UMBFY_CI_ROLE = 'A'
$env:ConnectionStrings__umbracoDbDSN = "Data Source=$db;Cache=Shared;Foreign Keys=True;Pooling=True;Default Timeout=5"
$env:ConnectionStrings__umbracoDbDSN_ProviderName = 'Microsoft.Data.Sqlite'
$logs = Join-Path $evidence 'logs'
$dll = Join-Path $publishDir 'UMBFY.Umbraco.Web.dll'
$exe = Join-Path $publishDir 'UMBFY.Umbraco.Web.exe'
$hostFile = if ($IsWindows -and (Test-Path -LiteralPath $exe)) { $exe } else { 'dotnet' }
$hostArgs = if ($hostFile -eq 'dotnet') { @( ('"' + $dll + '"'), '--urls', [string]$state.baseUrl) } else { @('--urls', [string]$state.baseUrl) }
$startArgs = @{
    FilePath = $hostFile; ArgumentList = $hostArgs; WorkingDirectory = $publishDir; PassThru = $true
    RedirectStandardOutput = (Join-Path $logs 'host-restart.stdout.log')
    RedirectStandardError = (Join-Path $logs 'host-restart.stderr.log')
}
if ($IsWindows) { $startArgs.WindowStyle = 'Hidden' }

# Follow only a small number of redirects within the disposable loopback origin.
# Do not use $HOME (a read-only PowerShell automatic variable) for a response.
function Get-LocalProbe {
    param([uri]$Origin, [string]$Path, [System.Net.Http.HttpClient]$Client)
    $target = [uri]::new($Origin, $Path)
    for ($redirect = 0; $redirect -le 3; $redirect++) {
        $response = $Client.GetAsync($target).GetAwaiter().GetResult()
        try {
            $status = [int]$response.StatusCode
            if ($status -ge 300 -and $status -lt 400 -and $response.Headers.Location) {
                $next = [uri]::new($target, $response.Headers.Location)
                if ($next.Scheme -ne $Origin.Scheme -or $next.Host -ne $Origin.Host -or
                    $next.Port -ne $Origin.Port -or $next.UserInfo) {
                    throw 'The disposable readiness response redirected outside its loopback origin.'
                }
                $target = $next
                continue
            }
            return [pscustomobject]@{ StatusCode = $status; Content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult() }
        }
        finally { $response.Dispose() }
    }
    throw 'The disposable readiness redirect limit was exceeded.'
}

$handler = [System.Net.Http.HttpClientHandler]::new()
$handler.AllowAutoRedirect = $false
$handler.UseProxy = $false
$client = [System.Net.Http.HttpClient]::new($handler)
$client.Timeout = [TimeSpan]::FromSeconds(10)
$probeLog = Join-Path $logs 'readiness-restart.log'
$process = $null
try {
    $process = Start-Process @startArgs
    $state.pid = $process.Id
    $state | ConvertTo-Json | Set-Content -LiteralPath $statePath
    if ($process.Id -eq $oldPid) { throw 'Restart did not create a distinct process.' }

    $deadline = [DateTime]::UtcNow.AddSeconds(210)
    $ready = $false
    $probes = 0
    while ([DateTime]::UtcNow -lt $deadline) {
        $probes++
        $process.Refresh()
        if ($process.HasExited) { throw 'The restarted preview process exited before readiness.' }
        if (Test-Path -LiteralPath $seed) {
            try {
                $freshSeed = Get-Content -LiteralPath $seed -Raw | ConvertFrom-Json
                $homePage = Get-LocalProbe -Origin $baseUrl -Path '/' -Client $client
                $loginPage = Get-LocalProbe -Origin $baseUrl -Path '/umbraco/login' -Client $client
                $seedMatches = $freshSeed.hostKind -eq 'validation-host-project-reference' -and
                    $freshSeed.umbracoChannel -eq $state.channel -and $freshSeed.homeKey -eq $oldSeed.homeKey
                $homeReady = $homePage.Content -match 'data-testid="ci-ready"' -and $homePage.Content -match 'UMBFY CI Home'
                Add-Content -LiteralPath $probeLog -Value "probe home=$($homePage.StatusCode) login=$($loginPage.StatusCode) seedMatches=$seedMatches homeReady=$homeReady"
                if ($seedMatches -and $homeReady -and $homePage.StatusCode -eq 200 -and $loginPage.StatusCode -eq 200) {
                    $ready = $true
                    break
                }
            }
            catch {
                # The restarted host and newly written fixture may not yet be ready.
                # Record only an exception type; never response bodies or configuration.
                Add-Content -LiteralPath $probeLog -Value "probe error type: $($_.Exception.GetType().Name)"
            }
        }
        Start-Sleep -Seconds 2
    }
    if (-not $ready) { throw 'Restarted preview host did not become ready within the deadline.' }
    Write-Host 'The published disposable host restarted with its existing database and key ring.'
}
catch {
    if ($process -and -not $process.HasExited) {
        Stop-OwnedProcessTree -RootProcessId $process.Id -OwnedPath $publishDir
    }
    throw
}
finally {
    $client.Dispose()
}
