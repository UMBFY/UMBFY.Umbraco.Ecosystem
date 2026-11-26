<#
.SYNOPSIS
    Syncs one published Ecosystem host folder to its IIS site with Web Deploy, then waits for health.

.DESCRIPTION
    Used by .github/workflows/deploy-ecosystem.yml, one call per host. Deliberately written for
    Windows PowerShell 5.1 as well as 7.x: it runs on whatever shell the runner has, and the deploy
    path should not be the thing that fails first on a new machine.

    Secrets are never written to the log. The msdeploy argument list is built but only a redacted
    form is echoed.

.PARAMETER SourcePath
    Publish folder for this host, e.g. artifacts/publish/api.

.PARAMETER SiteName
    IIS site name on the remote host (the -dest:contentPath value).

.PARAMETER ComputerName
    Web Deploy endpoint, e.g. https://<server>:8172/msdeploy.axd. Any site= query value is replaced
    with -SiteName: the Web Management Service authorizes by that query value, not by the destination
    content path, so one endpoint shared by three sites must be rewritten per site.

.PARAMETER HealthUrl
    Optional. Polled until it returns 200 after the sync. The API must be healthy before Portal and
    Admin are deployed, because the API owns the database and runs migrations at startup.

.PARAMETER HealthTimeoutSeconds
    How long to wait for HealthUrl. Cold start on shared IIS is slow; 300 is not generous.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $SourcePath,
    [Parameter(Mandatory)][string] $SiteName,
    [Parameter(Mandatory)][string] $ComputerName,
    [Parameter(Mandatory)][string] $UserName,
    # Read from MSDEPLOY_PASSWORD by default so the secret is never a command-line argument, where
    # it would be visible in the runner's process list.
    [string] $Password = $env:MSDEPLOY_PASSWORD,
    [string] $HealthUrl,
    [int]    $HealthTimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $SourcePath)) {
    throw "Publish folder not found: $SourcePath. Run scripts/Publish-EcosystemHosts.ps1 first."
}

if ([string]::IsNullOrWhiteSpace($Password)) {
    throw 'No Web Deploy password. Pass -Password or set MSDEPLOY_PASSWORD.'
}

$candidates = @(
    'C:\Program Files\IIS\Microsoft Web Deploy V3\msdeploy.exe',
    'C:\Program Files (x86)\IIS\Microsoft Web Deploy V3\msdeploy.exe',
    'C:\Program Files\IIS\Microsoft Web Deploy\msdeploy.exe'
)
$msdeploy = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $msdeploy) {
    throw "msdeploy.exe not found. Install Web Deploy 3.6 on the runner. Looked in:`n  $($candidates -join "`n  ")"
}

$full = [System.IO.Path]::GetFullPath($SourcePath)

# The Web Management Service decides which site a request may touch from the site= query value on
# the endpoint, NOT from -dest:contentPath. On shared hosting each Web Deploy user is delegated to
# exactly one site, so a single endpoint with a fixed site= refuses every other host with
#
#     ERROR_USER_NOT_AUTHORIZED_FOR_CONTENTPATH
#
# which reads like a credential problem and is not one. Rewrite site= to the site being deployed and
# keep any other query parameters the panel issued.
$endpoint = $ComputerName
if ($endpoint -match 'msdeploy\.axd') {
    # IndexOf/Substring rather than Split, so the overload PowerShell 5.1 picks is not part of the
    # contract: Split(string, int) does not exist on .NET Framework.
    $mark = $endpoint.IndexOf('?')
    $base = if ($mark -ge 0) { $endpoint.Substring(0, $mark) } else { $endpoint }
    $rest = if ($mark -ge 0) { $endpoint.Substring($mark + 1) } else { '' }

    $keep = @()
    if ($rest) { $keep = @($rest -split '&' | Where-Object { $_ -and $_ -notlike 'site=*' }) }

    $endpoint = '{0}?{1}' -f $base, ((@("site=$([Uri]::EscapeDataString($SiteName))") + $keep) -join '&')
}

# These skip rules are load-bearing. Without them a sync deletes live state that only exists on the
# server and is never in the publish output:
#
#   App_Data  - the data-protection key ring and support attachments. Deleting it signs every user
#               out; leaking it lets someone forge auth cookies. Back it up separately.
#   logs      - stdout logs written at runtime when diagnosing a 500.30.
#   appsettings.Production.json / appsettings.Staging.json
#             - shared IIS has no secret store, so production values are edited in place on the
#               server. The copies in the repository are empty placeholders; a sync without these
#               rules would overwrite real secrets with blanks and the host would refuse to boot.
$skips = @(
    '-skip:Directory="\\App_Data"',
    '-skip:Directory="\\logs"',
    '-skip:objectName=filePath,absolutePath=".*appsettings\.Production\.json$"',
    '-skip:objectName=filePath,absolutePath=".*appsettings\.Staging\.json$"'
)

$dest = '-dest:contentPath="{0}",computerName="{1}",userName="{2}",password="{3}",authType="Basic"' -f `
    $SiteName, $endpoint, $UserName, $Password

$arguments = @(
    '-verb:sync',
    ('-source:contentPath="{0}"' -f $full),
    $dest,
    '-enableRule:AppOffline',
    '-allowUntrusted',
    '-retryAttempts:3'
) + $skips

Write-Host "Deploying $full -> $SiteName"
Write-Host "  endpoint: $($endpoint.Split('?')[0])?site=$SiteName"
Write-Host "  skips   : App_Data, logs, appsettings.{Production,Staging}.json"

& $msdeploy @arguments
if ($LASTEXITCODE -ne 0) {
    # AppOffline has written app_offline.htm to the site root and does NOT remove it when the sync
    # fails, so the site serves 503 until someone deletes it. That is deliberate — a half-synced
    # host should not come back on its own — but it must be said, or the next person sees a dark
    # site and a green pipeline.
    throw "Web Deploy failed for $SiteName (exit $LASTEXITCODE). app_offline.htm is left in the site root; delete it once the cause is fixed."
}

Write-Host "Sync complete: $SiteName"

if (-not $HealthUrl) { return }

# The workflow builds this from a repository variable. If that variable is not set yet the value
# arrives as a bare path, which is not something to fail a successful sync over — say so and stop.
$parsed = $null
if (-not [Uri]::TryCreate($HealthUrl, [UriKind]::Absolute, [ref]$parsed)) {
    Write-Host "::warning::Skipping health check: '$HealthUrl' is not an absolute URL. Set the ECOSYSTEM_*_URL repository variables to enable it."
    return
}

Write-Host "Waiting for $HealthUrl (up to $HealthTimeoutSeconds s)"
$deadline = (Get-Date).AddSeconds($HealthTimeoutSeconds)
$lastDetail = '(no response yet)'

while ((Get-Date) -lt $deadline) {
    try {
        $response = Invoke-WebRequest -Uri $HealthUrl -UseBasicParsing -TimeoutSec 30
        if ($response.StatusCode -eq 200) {
            Write-Host "Healthy: $HealthUrl"
            return
        }
        $lastDetail = "HTTP $($response.StatusCode)"
    }
    catch {
        $lastDetail = $_.Exception.Message
    }

    Write-Host "  not ready yet: $lastDetail"
    Start-Sleep -Seconds 15
}

throw "Timed out waiting for $HealthUrl after $HealthTimeoutSeconds s. Last response: $lastDetail"
