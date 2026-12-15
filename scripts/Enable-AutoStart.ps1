[CmdletBinding(SupportsShouldProcess)]
param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AutoStart.Common.ps1')

try {
    $exe = Resolve-CardExecutable (Split-Path -Parent $PSScriptRoot)
    Write-Host "Card: $exe"
    $subscription = Get-CardSubscription
    $ctx = Get-CardContext
    $old = Get-CardTask $ctx.Folder 'CodexUsageCard-ChatGPT'
    if ($old -and $old.Enabled -and (Get-CardOwnerSid $old) -eq $ctx.Sid) {
        Write-Warning 'Legacy CodexUsageCard-ChatGPT task already enabled. No changes made. Review it in Task Scheduler before migrating.'
        return
    }
    $flag = 2 # TASK_CREATE, never overwrite a name collision.
    if ($ctx.Task) {
        if ($ctx.Task.Definition.Actions.Item(1).Path -ne $exe) {
            throw 'Another copy is already registered. Run Disable-AutoStart.ps1 before changing paths.'
        }
        $flag = 4 # TASK_UPDATE, only after checking ownership.
    }

    $def = $ctx.Service.NewTask(0)
    $def.RegistrationInfo.Source = $ctx.Marker
    $def.RegistrationInfo.Description = 'Show the Codex usage card when ChatGPT opens.'
    $def.Principal.UserId = $ctx.Sid
    $def.Principal.LogonType = 3 # TASK_LOGON_INTERACTIVE_TOKEN
    $def.Principal.RunLevel = 0 # TASK_RUNLEVEL_LUA
    $def.Settings.DisallowStartIfOnBatteries = $false
    $def.Settings.StopIfGoingOnBatteries = $false
    $def.Settings.ExecutionTimeLimit = 'PT0S'
    $def.Settings.MultipleInstances = 0 # Allow reactivation during a client update. The EXE deduplicates.
    $trigger = $def.Triggers.Create(0)
    $trigger.Subscription = $subscription
    $action = $def.Actions.Create(0)
    $action.Path = $exe
    $action.WorkingDirectory = [IO.Path]::GetDirectoryName($exe)
    $action.Arguments = '--follow'
    if ($CheckOnly) { Write-Host "Prerequisites found for $($ctx.Name). No task was written. Registration rights are untested."; return }
    if ($PSCmdlet.ShouldProcess($ctx.Name, 'Enable ChatGPT event-based startup for this user')) {
        $null = $ctx.Folder.RegisterTaskDefinition($ctx.Name,$def,$flag,$ctx.Sid,$null,3,$null)
        $saved = (Get-CardContext).Task
        if (!$saved.Enabled -or $saved.Definition.Actions.Item(1).Path -ne $exe) { throw 'Task validation failed.' }
        Write-Host "Enabled $($ctx.Name). It runs on the next matching launch. Double-click the EXE for an already open client."
    }
}
catch {
    Write-Warning 'Automatic startup could not be verified. Open ChatGPT and double-click CodexUsageCard.exe for manual use.'
    throw
}
