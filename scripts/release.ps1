param([Parameter(Mandatory)][string]$Directory, [Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '^v\d+\.\d+\.\d+$') { throw 'Invalid release tag.' }
$project = Join-Path (Split-Path $PSScriptRoot) 'src/RecycleBinStudio/RecycleBinStudio.csproj'
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
if ($Tag -cne "v$version") { throw 'Tag and project version differ.' }
$names = @('RecycleBinStudio-Portable-win-x64.exe', 'RecycleBinStudio-Portable-win-arm64.exe')
$paths = foreach ($name in $names) {
    $path = Join-Path $Directory $name
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or (Get-Item -LiteralPath $path).Length -le 0) { throw "Missing or empty portable executable: $name" }
    $path
}
if ($env:RBS_VALIDATE_ONLY -eq '1') { return }
$repository = $env:GITHUB_REPOSITORY
if (!$repository -or !$env:GH_TOKEN) { throw 'GitHub repository and token are required.' }
$existing = & gh api "repos/$repository/releases/tags/$Tag" 2>$null
if ($LASTEXITCODE -eq 0) { throw 'Release already exists; refusing to overwrite it.' }
& gh release create $Tag @paths --repo $repository --verify-tag --draft --generate-notes
if ($LASTEXITCODE -ne 0) { throw 'Could not create draft release.' }
for ($attempt = 0; $attempt -lt 6; $attempt++) {
    $json = & gh api "repos/$repository/releases/tags/$Tag"
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect draft release.' }
    $release = $json | ConvertFrom-Json
    $valid = $release.draft -and !$release.prerelease -and @($release.assets).Count -eq 2
    foreach ($path in $paths) {
        $file = Get-Item -LiteralPath $path
        $asset = @($release.assets | Where-Object name -CEQ $file.Name)
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        $expectedUrl = "https://github.com/$repository/releases/download/$Tag/$($file.Name)"
        if ($asset.Count -ne 1 -or $asset[0].state -cne 'uploaded' -or $asset[0].size -ne $file.Length -or $asset[0].digest -cne "sha256:$hash" -or $asset[0].browser_download_url -cne $expectedUrl) { $valid = $false }
    }
    if ($valid) { break }
    Start-Sleep -Seconds 5
}
if (!$valid) { throw 'Draft asset verification failed; draft retained, latest unchanged.' }
& gh release edit $Tag --repo $repository --draft=false --latest
if ($LASTEXITCODE -ne 0) { throw 'Could not publish verified release.' }
