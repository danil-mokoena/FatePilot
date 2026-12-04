param(
    [string]$Owner = 'danil-mokoena',
    [string]$Repository = 'FatePilot',
    [string]$ReleaseDirectory = (Join-Path $PSScriptRoot 'artifacts'),
    [string]$Tag = 'v0.3.0'
)
$ErrorActionPreference = 'Stop'
if ($Owner -notmatch '^[A-Za-z0-9][A-Za-z0-9-]*$' -or $Repository -notmatch '^[A-Za-z0-9_.-]+$' -or $Tag -notmatch '^v[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Invalid repository or tag.' }
$version = $Tag.Substring(1)
$packageRoot = Join-Path $ReleaseDirectory "FatePilot-$version"
$manifest = Get-Content -LiteralPath (Join-Path $packageRoot 'FatePilot.json') -Raw | ConvertFrom-Json
$dllVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $packageRoot 'FatePilot.dll')).Version.ToString()
if ($manifest.AssemblyVersion -ne $dllVersion -or [Version]$dllVersion -ne [Version]"$version.0") { throw 'Release tag, manifest and DLL versions must agree.' }
$zipName = "FatePilot-$version-plugin.zip"
if (!(Test-Path -LiteralPath (Join-Path $ReleaseDirectory $zipName))) { throw 'Run build.ps1 before preparing the catalog.' }
$repoUrl = "https://github.com/$Owner/$Repository"
$downloadUrl = "$repoUrl/releases/download/$Tag/$zipName"
$entry = [ordered]@{
    Author = 'Mokoena'
    Name = 'FatePilot'
    InternalName = 'FatePilot'
    AssemblyVersion = $dllVersion
    Description = $manifest.Description
    Punchline = 'Chart your route. Find your destiny. By Mokoena.'
    RepoUrl = $repoUrl
    IconUrl = $manifest.IconUrl
    ApplicableVersion = 'any'
    DalamudApiLevel = $manifest.DalamudApiLevel
    Tags = @('fate', 'automation', 'experimental')
    IsHide = $false
    IsTestingExclusive = $false
    AcceptsFeedback = $false
    DownloadLinkInstall = $downloadUrl
    DownloadLinkUpdate = $downloadUrl
    DownloadLinkTesting = $downloadUrl
    LastUpdate = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
}
$catalogPath = Join-Path $PSScriptRoot 'pluginmaster.json'
# The catalog is shared with the author's other plugins (GardenPilot): keep their entries and
# replace only FatePilot's. Copy the live catalog from main to pluginmaster.json before building.
$others = @()
if (Test-Path -LiteralPath $catalogPath) {
    $text = Get-Content -LiteralPath $catalogPath -Raw -Encoding utf8
    # An empty file means the live catalog failed to download: never publish a catalog built from it.
    if ([string]::IsNullOrWhiteSpace($text)) { throw 'pluginmaster.json is empty; download the live catalog again before preparing it.' }
    $existing = @($text | ConvertFrom-Json)
    foreach ($item in $existing) {
        if (-not $item.InternalName -or -not $item.AssemblyVersion -or -not $item.DownloadLinkInstall) { throw 'The existing pluginmaster.json has an invalid entry; fix it before preparing the catalog.' }
        if ($item.InternalName -ne 'FatePilot') { $others += $item }
    }
}
$all = @(@($entry) + $others | Sort-Object { if ($_ -is [System.Collections.IDictionary]) { $_['Name'] } else { $_.Name } })
$json = ConvertTo-Json -InputObject $all -Depth 5
if ($others.Count -gt 0) { Write-Output ('Kept in the catalog: ' + (($others | ForEach-Object { "$($_.InternalName) $($_.AssemblyVersion)" }) -join ', ')) }
[IO.File]::WriteAllText($catalogPath, $json + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
Write-Output ('Prepared catalog: ' + $catalogPath)
Write-Output ('After publication: https://raw.githubusercontent.com/' + $Owner + '/' + $Repository + '/main/pluginmaster.json')
