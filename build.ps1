param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir
)

$ErrorActionPreference = "Stop"

$resolvedGameDir = (Resolve-Path -LiteralPath $GameDir).Path
$managedDir = Join-Path $resolvedGameDir "Mortal_Data\Managed"
$bepInExCoreDir = Join-Path $resolvedGameDir "BepInEx\core"
$outputDir = Join-Path $PSScriptRoot "BepInEx\plugins"
$compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

$requiredFiles = @(
    $compiler,
    (Join-Path $bepInExCoreDir "0Harmony.dll"),
    (Join-Path $bepInExCoreDir "BepInEx.Core.dll"),
    (Join-Path $bepInExCoreDir "BepInEx.Unity.Mono.dll"),
    (Join-Path $managedDir "Mortal.Battle.dll"),
    (Join-Path $managedDir "Mortal.Core.dll"),
    (Join-Path $managedDir "Mortal.Story.dll"),
    (Join-Path $managedDir "UnityEngine.dll"),
    (Join-Path $managedDir "UnityEngine.CoreModule.dll"),
    (Join-Path $managedDir "UnityEngine.InputLegacyModule.dll"),
    (Join-Path $managedDir "UnityEngine.IMGUIModule.dll"),
    (Join-Path $managedDir "netstandard.dll")
)

foreach ($path in $requiredFiles) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing build dependency: $path"
    }
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null

$commonReferences = @(
    "/reference:$bepInExCoreDir\BepInEx.Core.dll",
    "/reference:$bepInExCoreDir\BepInEx.Unity.Mono.dll",
    "/reference:$managedDir\Mortal.Core.dll",
    "/reference:$managedDir\UnityEngine.dll",
    "/reference:$managedDir\UnityEngine.CoreModule.dll",
    "/reference:$managedDir\UnityEngine.InputLegacyModule.dll",
    "/reference:$managedDir\UnityEngine.IMGUIModule.dll",
    "/reference:$managedDir\netstandard.dll"
)

$flagEditorArguments = @(
    "/nologo",
    "/target:library",
    "/optimize+",
    "/out:$outputDir\FlagEditor.dll",
    "/reference:$bepInExCoreDir\0Harmony.dll",
    "/reference:$managedDir\Mortal.Battle.dll",
    "/reference:$managedDir\Mortal.Story.dll"
) + $commonReferences + @(
    (Join-Path $PSScriptRoot "src\FlagEditor.cs")
)

& $compiler $flagEditorArguments
if ($LASTEXITCODE -ne 0) {
    throw "FlagEditor build failed with exit code: $LASTEXITCODE"
}

$dumperArguments = @(
    "/nologo",
    "/target:library",
    "/optimize+",
    "/out:$outputDir\FlagMappingDumper.dll"
) + $commonReferences + @(
    (Join-Path $PSScriptRoot "src\FlagMappingDumper.cs")
)

& $compiler $dumperArguments
if ($LASTEXITCODE -ne 0) {
    throw "FlagMappingDumper build failed with exit code: $LASTEXITCODE"
}

Write-Host "Build completed:"
Write-Host "  $outputDir\FlagEditor.dll"
Write-Host "  $outputDir\FlagMappingDumper.dll"
