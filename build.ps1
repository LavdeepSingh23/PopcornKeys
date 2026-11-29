param(
    [switch]$Run,
    [switch]$SelfTest
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fxDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fxDir "csc.exe"
$wpfDir = Join-Path $fxDir "WPF"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found at $csc"
}

$outDir = Join-Path $root "build"
if (-not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir | Out-Null
}

$exePath = Join-Path $outDir "PopcornKeys.exe"
$sources = Get-ChildItem (Join-Path $root "src") -Filter "*.cs" | ForEach-Object { $_.FullName }

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:anycpu",
    "/out:$exePath",
    "/r:$fxDir\System.dll",
    "/r:$fxDir\System.Core.dll",
    "/r:$fxDir\System.Drawing.dll",
    "/r:$fxDir\System.Windows.Forms.dll",
    "/r:$fxDir\System.Xaml.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll"
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Write-Host "Built $exePath"

if ($SelfTest) {
    $testExe = Join-Path $outDir "PopcornKeysTest.exe"
    $testArgs = $argsList | ForEach-Object {
        if ($_ -eq "/target:winexe") { "/target:exe" }
        elseif ($_ -eq "/out:$exePath") { "/out:$testExe" }
        else { $_ }
    }
    & $csc @testArgs
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    & $testExe --self-test
    $code = $LASTEXITCODE
    Remove-Item $testExe -ErrorAction SilentlyContinue
    if ($code -ne 0) { exit $code }
}

if ($Run) {
    Start-Process $exePath
}
