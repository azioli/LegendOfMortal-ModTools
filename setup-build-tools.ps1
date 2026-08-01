$ErrorActionPreference = "Stop"

$version = "4.12.0"
$expectedSha256 = "FE24EF31A6FFCB7C49383D2FD362763DEE291AD9B9D98CC0C19EF80203B99EBC"
$toolsDir = Join-Path $PSScriptRoot ".tools"
$packagePath = Join-Path $toolsDir "microsoft.net.compilers.toolset.$version.nupkg"
$installDir = Join-Path $toolsDir "roslyn-$version"
$compiler = Join-Path $installDir "tasks\net472\csc.exe"

if (Test-Path -LiteralPath $compiler) {
    Write-Host "Roslyn compiler is already installed:"
    Write-Host "  $compiler"
    exit 0
}

New-Item -ItemType Directory -Force -Path $toolsDir | Out-Null
New-Item -ItemType Directory -Force -Path $installDir | Out-Null

$downloadUrl = `
    "https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/$version/" + `
    "microsoft.net.compilers.toolset.$version.nupkg"
if (-not (Test-Path -LiteralPath $packagePath)) {
    Invoke-WebRequest -Uri $downloadUrl -OutFile $packagePath -UseBasicParsing
}

$actualSha256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $packagePath).Hash
if ($actualSha256 -ne $expectedSha256) {
    throw "Roslyn package checksum mismatch: $actualSha256"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($packagePath, $installDir)
Remove-Item -LiteralPath $packagePath

if (-not (Test-Path -LiteralPath $compiler)) {
    throw "Roslyn compiler was not found after extraction: $compiler"
}

Write-Host "Roslyn compiler installed:"
Write-Host "  $compiler"
