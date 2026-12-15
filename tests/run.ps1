$ErrorActionPreference='Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    New-Item -ItemType Directory -Force work/dynamic,work/quota | Out-Null
    $csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    foreach($case in 'windows','plan','turntests','looptest','sequence'){
        $folder=if($case -eq 'looptest'){'quota'}else{'dynamic'}
        $exe="work\$folder\$case.exe"
        & $csc /nologo /codepage:65001 /r:System.Web.Extensions.dll "/out:$exe" src\Quota.cs src\TurnMonitor.cs src\PollPlan.cs "tests\$case.cs"
        if($LASTEXITCODE){throw "Build failed $case"}
        & (Join-Path $PWD.Path $exe)
        if($LASTEXITCODE){throw "Test failed $case"}
    }
}finally{Pop-Location}

