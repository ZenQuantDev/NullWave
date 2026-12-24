# Windows Sandbox as a clean test PC and as the second device for pairing. Everything in it is gone when it closes.
#   pwsh tools/sandbox/Test-Sandbox.ps1 -Share <folder>               start; <folder> is C:\share inside (writable)
#   pwsh tools/sandbox/Test-Sandbox.ps1 -Share <folder> -Run test.ps1  run <folder>\test.ps1 inside and print its output
#   pwsh tools/sandbox/Test-Sandbox.ps1 -Share <folder> -Offline      start without any network
#   pwsh tools/sandbox/Test-Sandbox.ps1 -Stop                         close it
# Give it a folder made for the test, never the repository or real data: programs inside can write to it.
param([string]$Share, [string]$Run, [switch]$Stop, [switch]$Offline, [int]$MemoryMB = 16384)
$ErrorActionPreference = 'Stop'

function Get-SandboxId { (wsb list --raw | ConvertFrom-Json).WindowsSandboxEnvironments.Id | Select-Object -First 1 }
function Invoke-Sandbox([string]$As, [string]$Command) {
    wsb exec --id $id -r $As -c $Command | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Sandbox command failed ($LASTEXITCODE): $Command" }
}

$id = Get-SandboxId
if ($Stop) { if ($id) { wsb stop --id $id | Out-Null }; return }
if (-not $Share) { throw 'Give -Share <folder> or -Stop' }
$Share = (Resolve-Path $Share).Path

if (-not $id) {
    # Clipboard off: a test must not replace what is on this PC's clipboard.
    $config = "<Configuration><MemoryInMB>$MemoryMB</MemoryInMB><VGpu>Enable</VGpu><Networking>$($Offline ? 'Disable' : 'Default')</Networking>" +
        '<ClipboardRedirection>Disable</ClipboardRedirection><PrinterRedirection>Disable</PrinterRedirection>' +
        '<AudioInput>Disable</AudioInput><VideoInput>Disable</VideoInput></Configuration>'
    wsb start --config $config | Out-Null
    $id = Get-SandboxId
    if (-not $id) { throw 'Windows Sandbox did not start' }
    wsb share --id $id -f $Share -s 'C:\share' --allow-write | Out-Null
    Start-Process wsb -ArgumentList 'connect', '--id', $id -WindowStyle Hidden # programs with a window need a signed-in user

    # Smart App Control makes .msi installers take minutes in the Sandbox; off only in there.
    Invoke-Sandbox System 'reg add HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy /v VerifiedAndReputablePolicyState /t REG_DWORD /d 0 /f'
    Invoke-Sandbox System 'cmd.exe /c echo.| CiTool.exe -r'
    Invoke-Sandbox System 'netsh advfirewall firewall add rule name=NullWave-pairing dir=in action=allow protocol=TCP localport=53318'

    foreach ($try in 1..30) {
        wsb exec --id $id -r ExistingLogin -c 'cmd.exe /c exit 0' 2>&1 | Out-Null
        if ($LASTEXITCODE -eq 0) { break }
        Start-Sleep 2
    }
    if ($LASTEXITCODE -ne 0) { throw 'Nobody is signed in to the Sandbox' }
    "Sandbox $id is ready, $($Offline ? 'no network' : "address $(wsb ip --id $id)")"
}

if ($Run) {
    $log = Join-Path $Share "$Run.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    wsb exec --id $id -r ExistingLogin -c "cmd.exe /c powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\share\$Run > C:\share\$Run.log 2>&1" | Out-Null
    Get-Content $log
}
