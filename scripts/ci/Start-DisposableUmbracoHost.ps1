#requires -Version 7.2
[CmdletBinding()]
param(
    [ValidateSet('17', '18')][string]$Channel = '18',
    [ValidateSet('A', 'B')][string]$Role = 'A',
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [string]$WorkspaceRoot = '',
    [int]$StartupTimeoutSeconds = 480,
    [switch]$IncludeInqivoPreview
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. (Join-Path $PSScriptRoot 'Ci.Common.ps1')

$repo = Get-CiRepoRoot
$evidence = [IO.Path]::GetFullPath($EvidenceDirectory)
$runId = Split-Path -Leaf $evidence
if ([string]::IsNullOrWhiteSpace($WorkspaceRoot)) {
    $WorkspaceRoot = Join-Path $repo "artifacts/ci-workspaces/$runId-$Role"
}
$workspace = [IO.Path]::GetFullPath($WorkspaceRoot)
$publishDir = Join-Path $workspace 'app'
$sqlite = Join-Path $workspace "data/ci-$Role.sqlite.db"
$seed = Join-Path $evidence 'seed.json'
$logs = Join-Path $evidence 'logs'
New-Item -ItemType Directory -Path $publishDir, (Split-Path $sqlite), $logs, (Join-Path $evidence 'summary') -Force | Out-Null

$hostVersion = if ($Channel -eq '17') { '17.9.0' } else { '18.4.0' }
$project = Join-Path $repo 'src/Platform/UMBFY.Umbraco.Web/UMBFY.Umbraco.Web.csproj'
$publishLog = Join-Path $logs "publish-$Role.log"
Write-Host "Publishing validation host channel $Channel role $Role."
Push-Location $repo
try {
    $previewArgs = @()
    if ($IncludeInqivoPreview) { $previewArgs += '-p:IncludeInqivoPreview=true' }
    & dotnet publish $project -c Release -o $publishDir -r (Get-CiRuntimeIdentifier) --self-contained false --configfile (Join-Path $repo 'NuGet.config') `
        "-p:UmbracoChannel=$Channel" "-p:UmbracoHostVersion=$hostVersion" @previewArgs 2>&1 |
        Tee-Object -FilePath $publishLog | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }
}
finally { Pop-Location }

$email = 'ci-admin@umbfy.test'
$password = New-CiPassword
$port = Get-FreeTcpPort
$baseUrl = "http://127.0.0.1:$port"
$dll = Join-Path $publishDir 'UMBFY.Umbraco.Web.dll'
# Windows starts the published .exe; elsewhere the host runs through dotnet, which needs no execute bit.
$exe = Join-Path $publishDir 'UMBFY.Umbraco.Web.exe'
if (-not (Test-Path -LiteralPath $exe) -and -not (Test-Path -LiteralPath $dll)) {
    throw "Published host was not found at $publishDir."
}
$sqliteNative = if ($IsWindows) { 'e_sqlite3.dll' } elseif ($IsMacOS) { 'libe_sqlite3.dylib' } else { 'libe_sqlite3.so' }
if (-not (Test-Path -LiteralPath (Join-Path $publishDir $sqliteNative))) {
    throw "Published host is missing $sqliteNative. SQLite cannot boot. Screenshots were not captured."
}

$stdout = Join-Path $logs "host-$Role.stdout.log"
$stderr = Join-Path $logs "host-$Role.stderr.log"
$env:ASPNETCORE_ENVIRONMENT = 'Production'
$env:ASPNETCORE_URLS = $baseUrl
$env:UMBFY_CI_DISPOSABLE = 'true'
$env:UMBFY_CI_PUBLIC_URL = "$baseUrl/"
$env:UMBFY_CI_ADMIN_EMAIL = $email
$env:UMBFY_CI_ADMIN_PASSWORD = $password
$env:UMBFY_CI_SEED_MANIFEST = $seed
$env:UMBFY_CI_ROLE = $Role
# Umbraco updates relations after a save in a transaction that reads first, and SQLite then refuses its write for good
# when a package writes in between. The seeding starts over after such a failure, so let it fail in seconds, not minutes.
$env:ConnectionStrings__umbracoDbDSN = "Data Source=$sqlite;Cache=Shared;Foreign Keys=True;Pooling=True;Default Timeout=5"
$env:ConnectionStrings__umbracoDbDSN_ProviderName = 'Microsoft.Data.Sqlite'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$hostFile = if ($IsWindows -and (Test-Path -LiteralPath $exe)) { $exe } else { 'dotnet' }
$hostArgs = if ($hostFile -eq 'dotnet') { @($dll, '--urls', $baseUrl) } else { @('--urls', $baseUrl) }
$startArgs = @{
    FilePath = $hostFile; ArgumentList = $hostArgs; WorkingDirectory = $publishDir; PassThru = $true
    RedirectStandardOutput = $stdout; RedirectStandardError = $stderr
}
if ($IsWindows) { $startArgs.WindowStyle = 'Hidden' }
$process = Start-Process @startArgs

$state = [ordered]@{
    pid = $process.Id
    role = $Role
    channel = $Channel
    umbracoVersion = $hostVersion
    baseUrl = $baseUrl
    publishDir = $publishDir
    sqlite = $sqlite
    workspace = $workspace
    evidence = $evidence
    seed = $seed
    hostKind = 'validation-host-project-reference'
}
$state | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $workspace 'run.json')

$deadline = [DateTime]::UtcNow.AddSeconds($StartupTimeoutSeconds)
$ready = $false
$probeLog = Join-Path $logs "readiness-$Role.log"
$probes = 0
$bootFailedProbes = 0
$frontendFailedProbes = 0
try {
    while ([DateTime]::UtcNow -lt $deadline) {
        $process.Refresh()
        if ($process.HasExited) { throw "Host process $($process.Id) exited with code $($process.ExitCode) before readiness. Screenshots were not captured." }
        $probes++
        try {
            $homePage = Invoke-WebRequest -Uri "$baseUrl/" -UseBasicParsing -TimeoutSec 10 -SkipHttpErrorCheck
            $loginPage = Invoke-WebRequest -Uri "$baseUrl/umbraco/login" -UseBasicParsing -TimeoutSec 10 -SkipHttpErrorCheck
            if ($homePage.StatusCode -ge 500 -and $homePage.Content -match 'Boot Failed') {
                $bootFailedProbes++
                if ($bootFailedProbes -ge 5) {
                    $reason = 'Boot Failed page. See evidence logs.'
                    if (Test-Path -LiteralPath $stdout) {
                        $hit = @(Select-String -LiteralPath $stdout -Pattern 'CI seed failed:|CI boot exception:' | Select-Object -Last 1)
                        if ($hit.Count -eq 1) {
                            $line = [string]$hit[0].Line
                            $reason = $line.Substring(0, [Math]::Min(400, $line.Length))
                        }
                    }
                    throw "Host boot failed before the UI was available. Screenshots were not captured. $(Protect-CiText -Text $reason -Secrets @($password))"
                }
            }
            else {
                $bootFailedProbes = 0
            }
            if (Test-Path -LiteralPath $stdout) {
                $seedFailed = @(Select-String -LiteralPath $stdout -Pattern 'CI seed failed:' | Select-Object -Last 1)
                if ($seedFailed.Count -eq 1) {
                    $line = [string]$seedFailed[0].Line
                    $reason = $line.Substring(0, [Math]::Min(400, $line.Length))
                    throw "Host boot failed before the UI was available. Screenshots were not captured. $(Protect-CiText -Text $reason -Secrets @($password))"
                }
            }
            if ((Test-Path -LiteralPath $seed) -and $homePage.StatusCode -ge 500) {
                $frontendFailedProbes++
                if ($frontendFailedProbes -ge 8) {
                    throw "Frontend returned HTTP $($homePage.StatusCode) after the seed was written. Screenshots were not captured. See evidence logs."
                }
            }
            else {
                $frontendFailedProbes = 0
            }
            if ($probes % 5 -eq 1 -or $homePage.StatusCode -ge 500) {
                $snippet = ''
                if ($homePage.Content) { $snippet = (($homePage.Content -replace '\s+', ' ').Substring(0, [Math]::Min(800, $homePage.Content.Length))) }
                Add-Content -LiteralPath $probeLog -Value "probe home=$($homePage.StatusCode) login=$($loginPage.StatusCode) seed=$(Test-Path -LiteralPath $seed) body=$snippet"
            }
            if ($homePage.StatusCode -eq 200 -and $homePage.Content -match 'data-testid="ci-ready"' -and
                $homePage.Content -match 'UMBFY CI Home' -and $loginPage.StatusCode -eq 200 -and (Test-Path -LiteralPath $seed)) {
                $ready = $true
                break
            }
        }
        catch {
            if ($_.Exception.Message -like 'Host boot failed*' -or $_.Exception.Message -like 'Frontend returned HTTP*') { throw }
            if ($probes % 10 -eq 1) {
                Add-Content -LiteralPath $probeLog -Value "probe failed: $($_.Exception.Message)"
            }
        }
        Start-Sleep -Seconds 3
    }
    if (-not $ready) {
        $listening = if ($IsWindows) {
            @(Get-NetTCPConnection -OwningProcess $process.Id -State Listen -ErrorAction SilentlyContinue | ForEach-Object { $_.LocalPort })
        }
        else {
            @(& ss -ltnpH 2>$null | Where-Object { $_ -match "pid=$($process.Id)," } | ForEach-Object { ($_ -split '\s+')[3] })
        }
        Add-Content -LiteralPath $probeLog -Value "not ready. listening ports: $($listening -join ',')"
        $umbracoLogs = Join-Path $publishDir 'umbraco/Logs'
        if (Test-Path -LiteralPath $umbracoLogs) {
            Copy-Item -LiteralPath $umbracoLogs -Destination (Join-Path $logs 'umbraco') -Recurse -Force
        }
        throw "Host did not become ready within $StartupTimeoutSeconds seconds. Screenshots were not captured."
    }
}
catch {
    $umbracoLogs = Join-Path $publishDir 'umbraco/Logs'
    if (Test-Path -LiteralPath $umbracoLogs) {
        Copy-Item -LiteralPath $umbracoLogs -Destination (Join-Path $logs 'umbraco') -Recurse -Force -ErrorAction SilentlyContinue
    }
    & (Join-Path $PSScriptRoot 'Stop-DisposableUmbracoHost.ps1') -Workspace $workspace
    Remove-Item Env:UMBFY_CI_ADMIN_PASSWORD -ErrorAction SilentlyContinue
    throw
}

$credentialFile = Join-Path $workspace 'credential.env'
@(
    "UMBFY_CI_BASE_URL=$baseUrl"
    "UMBFY_CI_ADMIN_EMAIL=$email"
    "UMBFY_CI_ADMIN_PASSWORD=$password"
    "UMBFY_CI_SEED_MANIFEST=$seed"
    "UMBFY_CI_EVIDENCE=$evidence"
    "UMBFY_CI_UMBRACO_CHANNEL=$Channel"
) | Set-Content -LiteralPath $credentialFile
Remove-Item Env:UMBFY_CI_ADMIN_PASSWORD -ErrorAction SilentlyContinue
Write-Host "Disposable host $Role is ready at $baseUrl (pid $($process.Id)). Credentials are in the workspace file and are not printed."
return [pscustomobject]$state
