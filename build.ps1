param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,

    [string]$CompilerPath
)

$ErrorActionPreference = "Stop"

$resolvedGameDir = (Resolve-Path -LiteralPath $GameDir).Path
$managedDir = Join-Path $resolvedGameDir "Mortal_Data\Managed"
$bepInExCoreDir = Join-Path $resolvedGameDir "BepInEx\core"
$outputDir = Join-Path $PSScriptRoot "BepInEx\plugins"
$localRoslynCompiler = Join-Path `
    $PSScriptRoot `
    ".tools\roslyn-4.12.0\tasks\net472\csc.exe"
$compiler = if ($CompilerPath) {
    (Resolve-Path -LiteralPath $CompilerPath).Path
} elseif (Test-Path -LiteralPath $localRoslynCompiler) {
    $localRoslynCompiler
} else {
    throw "Roslyn compiler is required. Run .\setup-build-tools.ps1 or pass -CompilerPath."
}

$requiredFiles = @(
    $compiler,
    (Join-Path $bepInExCoreDir "0Harmony.dll"),
    (Join-Path $bepInExCoreDir "BepInEx.Core.dll"),
    (Join-Path $bepInExCoreDir "BepInEx.Unity.Common.dll"),
    (Join-Path $bepInExCoreDir "BepInEx.Unity.Mono.dll"),
    (Join-Path $managedDir "Mortal.Battle.dll"),
    (Join-Path $managedDir "Mortal.Combat.dll"),
    (Join-Path $managedDir "Mortal.Core.dll"),
    (Join-Path $managedDir "Mortal.Free.dll"),
    (Join-Path $managedDir "Mortal.Story.dll"),
    (Join-Path $managedDir "Fungus.dll"),
    (Join-Path $managedDir "OBB.Framework.dll"),
    (Join-Path $managedDir "Unity.Addressables.dll"),
    (Join-Path $managedDir "Unity.ResourceManager.dll"),
    (Join-Path $managedDir "UnityEngine.dll"),
    (Join-Path $managedDir "UnityEngine.AssetBundleModule.dll"),
    (Join-Path $managedDir "UnityEngine.CoreModule.dll"),
    (Join-Path $managedDir "UnityEngine.InputLegacyModule.dll"),
    (Join-Path $managedDir "UnityEngine.IMGUIModule.dll"),
    (Join-Path $managedDir "UnityEngine.TextRenderingModule.dll"),
    (Join-Path $managedDir "UnityEngine.UI.dll"),
    (Join-Path $managedDir "UnityEngine.UIModule.dll"),
    (Join-Path $managedDir "Unity.InputSystem.dll"),
    (Join-Path $managedDir "netstandard.dll")
)

foreach ($path in $requiredFiles) {
    if (-not (Test-Path -LiteralPath $path)) {
        throw "Missing build dependency: $path"
    }
}

New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$diceMasterOutputDir = Join-Path $outputDir "DiceMaster"
New-Item -ItemType Directory -Force -Path $diceMasterOutputDir | Out-Null
$combatDifficultyOutputDir = Join-Path $outputDir "CombatDifficulty"
New-Item -ItemType Directory -Force -Path $combatDifficultyOutputDir | Out-Null
$mortalCheatOutputDir = Join-Path $outputDir "MortalCheat"
New-Item -ItemType Directory -Force -Path $mortalCheatOutputDir | Out-Null
$pictureGalleryOutputDir = Join-Path $outputDir "LOM_PictureGallery"
New-Item -ItemType Directory -Force -Path $pictureGalleryOutputDir | Out-Null
$saveSlotExpanderOutputDir = Join-Path $outputDir "LOM_SaveSlotExpander"
New-Item -ItemType Directory -Force -Path $saveSlotExpanderOutputDir | Out-Null
$quickSaveLoadOutputDir = Join-Path $outputDir "QuickSaveLoad"
New-Item -ItemType Directory -Force -Path $quickSaveLoadOutputDir | Out-Null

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
    "/reference:$managedDir\Mortal.Story.dll",
    "/reference:$managedDir\Fungus.dll",
    "/reference:$managedDir\UnityEngine.UI.dll"
) + $commonReferences + @(
    (Join-Path $PSScriptRoot "src\FlagEditor.cs"),
    (Join-Path $PSScriptRoot "src\StoryScriptLauncher.cs")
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

$diceMasterSources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\DiceMaster") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$diceMasterArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:7.3",
    "/optimize+",
    "/out:$diceMasterOutputDir\DiceMaster_Fix.dll",
    "/resource:$PSScriptRoot\assets\DiceMaster\Assets.mortaldice,DiceMaster.Assets.mortaldice",
    "/reference:$bepInExCoreDir\0Harmony.dll",
    "/reference:$managedDir\Mortal.Free.dll",
    "/reference:$managedDir\Mortal.Story.dll",
    "/reference:$managedDir\Fungus.dll",
    "/reference:$managedDir\OBB.Framework.dll",
    "/reference:$managedDir\UnityEngine.AssetBundleModule.dll",
    "/reference:$managedDir\UnityEngine.TextRenderingModule.dll",
    "/reference:$managedDir\UnityEngine.UI.dll"
) + $commonReferences + $diceMasterSources

& $compiler $diceMasterArguments
if ($LASTEXITCODE -ne 0) {
    throw "DiceMaster build failed with exit code: $LASTEXITCODE"
}

$combatDifficultySources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\CombatDifficulty") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$combatDifficultyArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:7.3",
    "/optimize+",
    "/out:$combatDifficultyOutputDir\CombatDifficulty.dll",
    "/reference:$bepInExCoreDir\0Harmony.dll",
    "/reference:$managedDir\Mortal.Combat.dll"
) + $commonReferences + $combatDifficultySources

& $compiler $combatDifficultyArguments
if ($LASTEXITCODE -ne 0) {
    throw "CombatDifficulty build failed with exit code: $LASTEXITCODE"
}

$mortalCheatSources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\MortalCheat") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$mortalCheatArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:7.3",
    "/optimize+",
    "/out:$mortalCheatOutputDir\MortalCheat.dll"
) + $commonReferences + $mortalCheatSources

& $compiler $mortalCheatArguments
if ($LASTEXITCODE -ne 0) {
    throw "MortalCheat build failed with exit code: $LASTEXITCODE"
}

$pictureGallerySources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\PictureGallery") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$pictureGalleryArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:7.3",
    "/optimize+",
    "/out:$pictureGalleryOutputDir\LOM_PictureGallery.dll",
    "/reference:$bepInExCoreDir\0Harmony.dll",
    "/reference:$bepInExCoreDir\BepInEx.Unity.Common.dll",
    "/reference:$managedDir\Mortal.Story.dll",
    "/reference:$managedDir\Unity.Addressables.dll",
    "/reference:$managedDir\Unity.ResourceManager.dll",
    "/reference:$managedDir\UnityEngine.TextRenderingModule.dll",
    "/reference:$managedDir\UnityEngine.UI.dll",
    "/reference:$managedDir\UnityEngine.UIModule.dll",
    "/reference:$managedDir\Unity.InputSystem.dll"
) + $commonReferences + $pictureGallerySources

& $compiler $pictureGalleryArguments
if ($LASTEXITCODE -ne 0) {
    throw "PictureGallery build failed with exit code: $LASTEXITCODE"
}

$saveSlotExpanderSources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\SaveSlotExpander") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$saveSlotExpanderArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:9.0",
    "/optimize+",
    "/out:$saveSlotExpanderOutputDir\LOM_SaveSlotExpander.dll",
    "/reference:$bepInExCoreDir\0Harmony.dll",
    "/reference:$bepInExCoreDir\BepInEx.Unity.Common.dll",
    "/reference:$managedDir\UnityEngine.UI.dll",
    "/reference:$managedDir\UnityEngine.UIModule.dll",
    "/reference:$managedDir\UnityEngine.TextRenderingModule.dll",
    "/reference:$managedDir\Unity.InputSystem.dll"
) + $commonReferences + $saveSlotExpanderSources

& $compiler $saveSlotExpanderArguments
if ($LASTEXITCODE -ne 0) {
    throw "SaveSlotExpander build failed with exit code: $LASTEXITCODE"
}

$quickSaveLoadSources = Get-ChildItem `
    -LiteralPath (Join-Path $PSScriptRoot "src\QuickSaveLoad") `
    -Recurse `
    -Filter "*.cs" |
    Select-Object -ExpandProperty FullName

$quickSaveLoadArguments = @(
    "/nologo",
    "/target:library",
    "/langversion:7.3",
    "/optimize+",
    "/out:$quickSaveLoadOutputDir\QuickSaveLoad.dll.disabled",
    "/reference:$managedDir\Mortal.Story.dll",
    "/reference:$managedDir\Mortal.Free.dll",
    "/reference:$managedDir\UnityEngine.UI.dll",
    "/reference:$managedDir\Fungus.dll",
    "/reference:$managedDir\UnityEngine.TextRenderingModule.dll"
) + $commonReferences + $quickSaveLoadSources

& $compiler $quickSaveLoadArguments
if ($LASTEXITCODE -ne 0) {
    throw "QuickSaveLoad build failed with exit code: $LASTEXITCODE"
}

Copy-Item `
    -LiteralPath (Join-Path $PSScriptRoot "src\SaveSlotExpander\LICENSE.txt") `
    -Destination (Join-Path $saveSlotExpanderOutputDir "LICENSE.txt") `
    -Force

Write-Host "Build completed:"
Write-Host "  $outputDir\FlagEditor.dll"
Write-Host "  $outputDir\FlagMappingDumper.dll"
Write-Host "  $diceMasterOutputDir\DiceMaster_Fix.dll"
Write-Host "  $combatDifficultyOutputDir\CombatDifficulty.dll"
Write-Host "  $mortalCheatOutputDir\MortalCheat.dll"
Write-Host "  $pictureGalleryOutputDir\LOM_PictureGallery.dll"
Write-Host "  $saveSlotExpanderOutputDir\LOM_SaveSlotExpander.dll"
Write-Host "  $quickSaveLoadOutputDir\QuickSaveLoad.dll.disabled (disabled by default)"
