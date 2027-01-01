$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Write-Host 'HorseTiming | Heltec WiFi LoRa 32 V3 only' -ForegroundColor Cyan
Write-Host 'Attach the correct antenna. Close HorseTiming and any serial monitors.'
[System.IO.Ports.SerialPort]::GetPortNames()
$port = (Read-Host 'Board port e.g. COM5').Trim().ToUpperInvariant()
if ($port -notmatch '^COM[0-9]+$') { throw 'Invalid port' }
$role = Read-Host 'Enter gate or receiver'
if ($role -notin @('gate','receiver')) { throw 'Unknown role' }
if ((Read-Host "Flash $role firmware to $port and overwrite existing board software/settings? Type FLASH") -ceq 'FLASH') {
    if (!(Test-Path ".\$role.bin")) { throw "Use the release ZIP containing $role.bin" }
    $tool = Join-Path $env:LOCALAPPDATA 'HorseTimingFlash\Scripts\python.exe'
    if (!(Test-Path $tool)) {
        py -3 -m venv (Join-Path $env:LOCALAPPDATA 'HorseTimingFlash')
        if ($LASTEXITCODE) { throw 'Install Python 3 with the py launcher first.' }
    }
    & $tool -m pip install 'esptool==4.8.1'
    if ($LASTEXITCODE) { throw 'esptool installation failed' }
    & $tool -m esptool --chip esp32s3 --port $port --baud 460800 write_flash 0x0 ".\$role.bin"
    if ($LASTEXITCODE) { throw 'Flash failed. Check the cable, port and boot mode.' }
}
Write-Host 'Only configure an authorized channel, power and compatible antenna for this radio.'
$khz = Read-Host 'Channel in kHz (blank to leave configuration unchanged)'
if (!$khz) { return }
$id = Read-Host 'Same numeric group on both boards (1 to 999999999)'
$power = Read-Host 'Permitted TX power in dBm (1 to 14)'
if ($khz -notmatch '^\d{6}$' -or [int]$khz -lt 863000 -or [int]$khz -gt 928000 -or
    $id -notmatch '^[1-9]\d{0,8}$' -or $power -notmatch '^([1-9]|1[0-4])$') { throw 'Check radio settings' }
$serial = [System.IO.Ports.SerialPort]::new($port,115200)
try {
    $serial.Open()
    Start-Sleep -Seconds 3
    $serial.DiscardInBuffer()
    $serial.WriteLine("CONFIG $khz $id $power")
    Start-Sleep -Seconds 3
    $reply = $serial.ReadExisting()
    Write-Host $reply
    if ($reply -notmatch 'SAVED' -or $reply -match 'ERROR') { throw 'No successful confirmation. Check board and port.' }
} finally { $serial.Dispose() }
