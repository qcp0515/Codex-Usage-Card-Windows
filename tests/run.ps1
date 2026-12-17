$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force work/dynamic,work/quota | Out-Null
    $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    foreach($case in 'settingspage','contextreader','contextroute','windows','plan','turntests','looptest','sequence'){
        $folder=if($case -eq 'looptest'){'quota'}else{'dynamic'}
        $exe="work\$folder\$case.exe"
        & $csc /nologo /codepage:65001 /r:System.Web.Extensions.dll "/out:$exe" src\SettingsPage.cs src\ContextReader.cs src\ContextRoute.cs src\Quota.cs src\TurnMonitor.cs src\PollPlan.cs "tests\$case.cs"
        if($LASTEXITCODE){throw "Build failed $case"}
        & (Join-Path $PWD.Path $exe)
        if($LASTEXITCODE){throw "Test failed $case"}
    }
    $fx=Split-Path -Parent $csc
    & $csc /nologo /unsafe /platform:x64 /main:GuideTest /codepage:65001 /out:work\dynamic\guide.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" /r:System.Xaml.dll src\*.cs tests\guide.cs
    if($LASTEXITCODE){throw 'Build failed guide'}
    & (Join-Path $PWD.Path 'work\dynamic\guide.exe')
    if($LASTEXITCODE){throw 'Test failed guide'}
    & $csc /nologo /unsafe /platform:x64 /main:PlacementTest /codepage:65001 /out:work\dynamic\placement.exe /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" /r:System.Xaml.dll src\*.cs tests\placement.cs
    if($LASTEXITCODE){throw 'Build failed placement'}
    & (Join-Path $PWD.Path 'work\dynamic\placement.exe')
    if($LASTEXITCODE){throw 'Test failed placement'}
}finally{Pop-Location}

