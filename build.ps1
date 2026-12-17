# Windows x64, .NET Framework 4.8. Build only, never launch or register tasks.
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $compiler = Join-Path $fx 'csc.exe'
    if (!(Test-Path -LiteralPath $compiler)) { throw 'The .NET Framework x64 compiler is unavailable.' }
    New-Item -ItemType Directory -Force -Path outputs | Out-Null
    $options = @(
        '/nologo', '/optimize+', '/unsafe', '/target:winexe', '/platform:x64', '/codepage:65001',
        '/win32icon:src\card.ico', '/win32manifest:src\card.manifest', '/out:outputs\CodexUsageCard.exe',
        '/r:System.Web.Extensions.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
        "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\PresentationCore.dll",
        "/r:$fx\WPF\PresentationFramework.dll", "/r:$fx\WPF\UIAutomationClient.dll", "/r:$fx\WPF\UIAutomationTypes.dll", '/r:System.Xaml.dll', 'src\*.cs'
    )
    & $compiler @options
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    Write-Host 'Built outputs\CodexUsageCard.exe'
} finally { Pop-Location }
