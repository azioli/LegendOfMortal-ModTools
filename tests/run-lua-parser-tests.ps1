param(
    [string]$CompilerPath,
    [string]$ScriptDirectory
)

$ErrorActionPreference = 'Stop'
$repoDir = Split-Path -Parent $PSScriptRoot
if (-not $CompilerPath) {
    $CompilerPath = Join-Path $repoDir '.tools\roslyn-4.12.0\tasks\net472\csc.exe'
}
if (-not (Test-Path -LiteralPath $CompilerPath)) {
    throw 'Run setup-build-tools.ps1 first, or pass -CompilerPath with a Roslyn compiler.'
}
$outputDir = Join-Path $repoDir '.tools\lua-parser-tests'
New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
$executable = Join-Path $outputDir 'LuaParserTests.exe'
& $CompilerPath /nologo /target:exe /langversion:7.3 "/out:$executable" `
    (Join-Path $PSScriptRoot 'LuaParserTests.cs') `
    (Join-Path $PSScriptRoot 'LuaParseTestStubs.cs') `
    (Join-Path $repoDir 'src\DiceMaster\LuaParse\LuaParser.cs') `
    (Join-Path $repoDir 'src\DiceMaster\LuaParse\LuaOptionAnalyzer.cs') `
    (Join-Path $repoDir 'src\DiceMaster\LuaParse\ActionType.cs')
if ($LASTEXITCODE -ne 0) { throw 'Parser test compilation failed.' }
if ($ScriptDirectory) { & $executable $ScriptDirectory }
else { & $executable }
if ($LASTEXITCODE -ne 0) { throw 'Parser regression tests failed.' }
