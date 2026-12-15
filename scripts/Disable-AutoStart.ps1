[CmdletBinding(SupportsShouldProcess)]
param([switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AutoStart.Common.ps1')

$ctx = Get-CardContext
if (!$ctx.Task) { Write-Host 'No managed startup task for this user. Nothing to do.'; return }
$target = $ctx.Task.Definition.Actions.Item(1).Path
Write-Host "Registered card: $target"
if ($CheckOnly) { Write-Host "Found $($ctx.Name). No changes made."; return }
if ($PSCmdlet.ShouldProcess($ctx.Name, "Remove this user's startup task for $target")) {
    $ctx.Folder.DeleteTask($ctx.Name,0)
    if (Get-CardTask $ctx.Folder $ctx.Name) { throw 'Task removal could not be verified.' }
    Write-Host 'Automatic startup disabled. The running card, its files and settings were left untouched.'
}
