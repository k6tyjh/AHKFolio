param(
    [string]$DotNet = 'dotnet',
    [switch]$WindowsTests
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$version = ([xml](Get-Content -Raw -LiteralPath (Join-Path $root 'Directory.Build.props'))).SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
function Invoke-DotNet {
    & $DotNet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE): $($args -join ' ')" }
}
Push-Location -LiteralPath $root
try {
    if ((& $DotNet --version) -notmatch '^10\.') { throw '请指定 .NET 10 SDK 的 dotnet.exe。' }
    if ([Runtime.InteropServices.RuntimeInformation]::OSArchitecture -ne 'X64') { throw '此发布脚本面向 Windows x64。' }
    Invoke-DotNet restore AHKFolio.slnx --configfile (Join-Path $PSScriptRoot 'offline.nuget.config')
    Invoke-DotNet build AHKFolio.slnx -c Release --no-restore --no-incremental
    $tests = 'artifacts/build/bin/AHKFolio.Tests/release/AHKFolio.Tests.dll'
    if ($WindowsTests) { Invoke-DotNet $tests --windows --screenshot 'artifacts/test-results/management.png' }
    else { Invoke-DotNet $tests }
    $output = Join-Path $root "artifacts/publish/$version/win-x64"
    Invoke-DotNet publish src/AHKFolio.Desktop/AHKFolio.Desktop.csproj -c Release --no-restore --no-build -o $output
    Write-Host "桌面程序：$(Join-Path $output 'AHKFolio.exe')"
} finally { Pop-Location }
