param(
    [string]$Dotnet = 'dotnet',
    [string]$Output,
    [ValidateSet('x64','arm64')][string[]]$Architecture = @('x64','arm64')
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$project = Join-Path $root 'src/RecycleBinStudio/RecycleBinStudio.csproj'
$version = ([xml](Get-Content -Raw -LiteralPath $project)).Project.PropertyGroup.Version
if (!$Output) { $Output = Join-Path $root "artifacts/portable-$version" }
$target = (New-Item -ItemType Directory -Force -Path $Output).FullName
foreach ($arch in $Architecture) {
    $stage = Join-Path $target ".build/win-$arch"
    & $Dotnet publish $project -c Release -r "win-$arch" --self-contained true -warnaserror -o $stage '-p:DebugType=embedded'
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for win-$arch." }
    $source = Join-Path $stage 'RecycleBinStudio.exe'
    if (!(Test-Path -LiteralPath $source -PathType Leaf) -or (Get-Item -LiteralPath $source).Length -le 0) { throw "Missing portable executable for win-$arch." }
    Copy-Item -LiteralPath $source -Destination (Join-Path $target "RecycleBinStudio-Portable-win-$arch.exe") -Force
}
