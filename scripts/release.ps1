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
$filter = '.[] | select(.tag_name == "{0}")' -f $Tag
$json = & gh api "repos/$repository/releases?per_page=100" --paginate --jq $filter
if ($LASTEXITCODE -ne 0) { throw 'Could not list releases.' }
$release = if ($json) { $json | ConvertFrom-Json } else { $null }
if ($release -and !$release.draft) { throw 'Release is already published; refusing to overwrite it.' }
if (!$release) {
    & gh release create $Tag @paths --repo $repository --verify-tag --draft --generate-notes
    if ($LASTEXITCODE -ne 0) { throw 'Could not create draft release.' }
    $json = & gh api "repos/$repository/releases?per_page=100" --paginate --jq $filter
    if ($LASTEXITCODE -ne 0 -or !$json) { throw 'Could not find draft release.' }
    $release = $json | ConvertFrom-Json
}
$releaseId = $release.id
$valid = $false
for ($attempt = 0; $attempt -lt 6; $attempt++) {
    $json = & gh api "repos/$repository/releases/$releaseId"
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect draft release.' }
    $release = $json | ConvertFrom-Json
    $valid = $release.draft -and !$release.prerelease -and $release.tag_name -ceq $Tag -and @($release.assets).Count -eq 2
    $draftRef = $null
    foreach ($path in $paths) {
        $file = Get-Item -LiteralPath $path
        $asset = @($release.assets | Where-Object name -CEQ $file.Name)
        $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
        $urlPattern = '^https://github\.com/' + [regex]::Escape($repository) + '/releases/download/(untagged-[0-9a-f]+|' + [regex]::Escape($Tag) + ')/' + [regex]::Escape($file.Name) + '$'
        if ($asset.Count -ne 1 -or $asset[0].state -cne 'uploaded' -or $asset[0].size -ne $file.Length -or $asset[0].digest -cne "sha256:$hash" -or $asset[0].browser_download_url -cnotmatch $urlPattern) { $valid = $false; continue }
        if ($draftRef -and $draftRef -cne $Matches[1]) { $valid = $false }
        $draftRef = $Matches[1]
    }
    if ($valid) { break }
    Start-Sleep -Seconds 5
}
if (!$valid) { throw 'Draft asset verification failed; draft retained, latest unchanged.' }
$published = & gh api --method PATCH "repos/$repository/releases/$releaseId" -F draft=false -F prerelease=false -f make_latest=true
if ($LASTEXITCODE -ne 0) { throw 'Could not publish verified release.' }
$published = $published | ConvertFrom-Json
if ($published.draft -or $published.tag_name -cne $Tag) { throw 'Published release state is unexpected.' }
foreach ($name in $names) {
    $asset = @($published.assets | Where-Object name -CEQ $name)
    if ($asset.Count -ne 1 -or $asset[0].browser_download_url -cne "https://github.com/$repository/releases/download/$Tag/$name") { throw 'Published asset URL is unexpected.' }
}
