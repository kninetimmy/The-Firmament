[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('\A[A-Za-z0-9][A-Za-z0-9-]{0,47}\z')]
    [string] $World,
    [ValidateRange(1, 65535)]
    [int] $Port = 5080
)

$ErrorActionPreference = 'Stop'
$taskName = 'The Firmament - Alder Vale'
$hostExe = Join-Path $PSScriptRoot 'Firmament.Host.exe'
$directory = [Environment]::GetFolderPath('LocalApplicationData')
$file = Join-Path $directory "The Firmament\Worlds\world-$($World.ToLowerInvariant()).sqlite3"
if (!(Test-Path -LiteralPath $hostExe -PathType Leaf)) {
    throw 'Use the copy of Enable-Boot.ps1 beside the published host.'
}
if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
    throw 'Create this world under the same Windows account before enabling boot.'
}

# S4U runs before sign-in under this user's limited token, without a stored password.
$user = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$principal = New-ScheduledTaskPrincipal -UserId $user -LogonType S4U -RunLevel Limited
$trigger = New-ScheduledTaskTrigger -AtStartup
$settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) `
    -MultipleInstances IgnoreNew -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$action = New-ScheduledTaskAction -Execute $hostExe -WorkingDirectory $PSScriptRoot `
    -Argument "--open $World --boot --port $Port"
$task = New-ScheduledTask -Action $action -Trigger $trigger -Settings $settings -Principal $principal
if ($PSCmdlet.ShouldProcess($taskName, "Register boot task for $World on port $Port")) {
    Register-ScheduledTask -TaskName $taskName -InputObject $task
}
