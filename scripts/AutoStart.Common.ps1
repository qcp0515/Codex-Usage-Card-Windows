# Shared by Enable-AutoStart.ps1 and Disable-AutoStart.ps1. Windows PowerShell 5.1.
function Get-CardTask {
    param($Folder, [string]$Name)
    try { return $Folder.GetTask($Name) }
    catch {
        if ($_.Exception.GetBaseException().HResult -eq -2147024894) { return $null }
        throw
    }
}

function Get-CardOwnerSid {
    param($RegisteredTask)
    $xml = [xml]$RegisteredTask.Xml
    $owner = [string]$xml.Task.Principals.Principal.UserId
    if ($owner -match '^S-1-') { return $owner }
    return [Security.Principal.NTAccount]::new($owner).Translate([Security.Principal.SecurityIdentifier]).Value
}

function Get-CardContext {
    $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $name = "CodexUsageCard-Windows-$sid"
    $service = New-Object -ComObject Schedule.Service
    $service.Connect()
    $folder = $service.GetFolder('\')
    $marker = "CodexUsageCard.Windows.Event201.v1/$sid"
    $task = Get-CardTask $folder $name
    if ($null -ne $task) {
        $def = $task.Definition
        if ((Get-CardOwnerSid $task) -ne $sid -or $def.RegistrationInfo.Source -ne $marker -or
            $def.Principal.LogonType -ne 3 -or $def.Principal.RunLevel -ne 0 -or
            $def.Actions.Count -ne 1 -or $def.Actions.Item(1).Type -ne 0 -or
            [IO.Path]::GetFileName($def.Actions.Item(1).Path) -ne 'CodexUsageCard.exe' -or
            $def.Actions.Item(1).Arguments -ne '--follow' -or
            $def.Triggers.Count -ne 1 -or $def.Triggers.Item(1).Type -ne 0) {
            throw 'An unrelated or modified task uses this name. No changes made.'
        }
    }
    return [pscustomobject]@{
        Service=$service; Folder=$folder; Name=$name; Sid=$sid; Marker=$marker; Task=$task
    }
}

function Resolve-CardExecutable {
    param([string]$Directory)
    foreach ($relative in 'CodexUsageCard.exe','outputs\CodexUsageCard.exe') {
        $file = Join-Path $Directory $relative
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            $full = (Get-Item -LiteralPath $file).FullName
            if ($full -match '%[^%]+%') { throw 'Move the app to a path without environment variable references.' }
            return $full
        }
    }
    throw 'CodexUsageCard.exe missing. Extract the full release or run build.ps1 first.'
}

function Get-CardSubscription {
    $log = 'Microsoft-Windows-AppModel-Runtime/Admin'
    $packages = @(Get-AppxPackage -Name OpenAI.Codex)
    if (!$packages.Count) { throw 'OpenAI.Codex is not installed for this user.' }
    $history = $false
    foreach ($package in $packages) {
        $manifest = Get-AppxPackageManifest -Package $package.PackageFullName
        foreach ($app in $manifest.Package.Applications.Application) {
            $image = [string]$app.Executable
            if ([IO.Path]::GetFileName($image) -ine 'ChatGPT.exe') { continue }
            $exe = Join-Path $package.InstallLocation $image
            $cli = Join-Path ([IO.Path]::GetDirectoryName($exe)) 'resources\codex.exe'
            if (!(Test-Path -LiteralPath $exe -PathType Leaf) -or !(Test-Path -LiteralPath $cli -PathType Leaf)) { continue }
            $history = $true
            $id = $package.PackageFamilyName + '!' + $app.Id
            if ($id -notmatch '^OpenAI\.Codex_[a-z0-9]+![a-z0-9.-]+$') { throw 'Unexpected app ID format.' }
            $query = "*[System[EventID=201] and EventData[Data[@Name='ImageName']='ChatGPT.exe' and Data[@Name='ApplicationName']='$id']]"
            try { $event = Get-WinEvent -LogName $log -FilterXPath $query -MaxEvents 1 -ErrorAction Stop }
            catch {
                if ($_.FullyQualifiedErrorId -like 'NoMatchingEventsFound*') { continue }
                throw
            }
            if ($event) {
                Write-Host "Found $id and event 201 at $($event.TimeCreated)."
                return "<QueryList><Query Id='0' Path='$log'><Select Path='$log'>$query</Select></Query></QueryList>"
            }
        }
    }
    if ($history) { throw 'No matching event 201. Open the desktop app from Start, then try again.' }
    throw 'No supported ChatGPT.exe with a bundled resources\codex.exe was found.'
}
