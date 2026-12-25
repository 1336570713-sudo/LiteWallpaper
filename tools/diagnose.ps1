$ErrorActionPreference = 'SilentlyContinue'
$dir = (Get-Location).Path
$out = Join-Path $dir 'LiteWallpaper-diag.txt'
Remove-Item $out -Force -ErrorAction SilentlyContinue

function W([string]$s) { Add-Content -Path $out -Value $s -Encoding UTF8 }

W "=== LiteWallpaper Diagnostic ==="
W ("Time : " + (Get-Date -Format 'yyyy-MM-dd HH:mm:ss'))
W ("Dir  : " + $dir)
W ""

W "--- OS ---"
try {
    $os = Get-CimInstance Win32_OperatingSystem
    W ($os.Caption + " | Build " + $os.BuildNumber + " | " + $os.OSArchitecture)
    $cv = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    W ("DisplayVersion=" + $cv.DisplayVersion + " UBR=" + $cv.UBR)
} catch { W ("OS query failed: " + $_.Exception.Message) }
W ""

W "--- Display / DPI ---"
try {
    $wm = Get-ItemProperty 'HKCU:\Control Panel\Desktop\WindowMetrics'
    W ("AppliedDPI=" + $wm.AppliedDPI + "  (96=100%, 120=125%, 144=150%, 192=200%)")
    $dp = Get-ItemProperty 'HKCU:\Control Panel\Desktop'
    W ("LogPixels=" + $dp.LogPixels + " Win8DpiScaling=" + $dp.Win8DpiScaling)
    Get-CimInstance Win32_VideoController | ForEach-Object {
        W ("Video: " + $_.Name + " " + $_.CurrentHorizontalResolution + "x" + $_.CurrentVerticalResolution)
    }
    Add-Type -AssemblyName System.Windows.Forms
    [System.Windows.Forms.Screen]::AllScreens | ForEach-Object {
        W ("Screen: " + $_.DeviceName + " " + $_.Bounds.ToString() + " Primary=" + $_.Primary)
    }
} catch { W ("Display query failed: " + $_.Exception.Message) }
W ""

W "--- Files ---"
foreach ($n in @('LiteWallpaper.exe','LiteWallpaper.ini','LiteWallpaper-error.log','LAVFilters-0.83-Installer.exe')) {
    $p = Join-Path $dir $n
    if (Test-Path $p) {
        $f = Get-Item $p
        W ($n + " | " + $f.Length + " bytes | modified " + $f.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss'))
    } else { W ($n + " | NOT FOUND") }
}
W ""

W "--- LiteWallpaper.ini ---"
$ini = Join-Path $dir 'LiteWallpaper.ini'
if (Test-Path $ini) { Get-Content $ini -Encoding UTF8 | ForEach-Object { W $_ } } else { W "(no ini)" }
W ""

W "--- Wallpaper target ---"
$cfg = @{}
if (Test-Path $ini) {
    Get-Content $ini -Encoding UTF8 | ForEach-Object {
        $l = $_.Trim()
        if ($l -and -not $l.StartsWith('[') -and -not $l.StartsWith('#')) {
            $i = $l.IndexOf('=')
            if ($i -gt 0) { $cfg[$l.Substring(0, $i).Trim()] = $l.Substring($i + 1).Trim() }
        }
    }
}
$target = $cfg['Path']
if (-not $target) {
    W "Path=(empty - no wallpaper selected)"
} else {
    W ("Path=" + $target)
    W ("FolderMode=" + $cfg['FolderMode'])
    W ("Exists=" + (Test-Path -LiteralPath $target))
    if (Test-Path -LiteralPath $target -PathType Leaf) {
        $tf = Get-Item -LiteralPath $target
        W ("File size=" + $tf.Length + " bytes | ext=" + $tf.Extension)
    } elseif (Test-Path -LiteralPath $target -PathType Container) {
        W "Folder listing (first 30):"
        Get-ChildItem -LiteralPath $target -File -ErrorAction SilentlyContinue |
            Select-Object -First 30 |
            ForEach-Object { W ("  " + $_.Name + " | " + $_.Length + " bytes") }
        W ("Total files=" + (Get-ChildItem -LiteralPath $target -File -ErrorAction SilentlyContinue | Measure-Object).Count)
    }
}
W ""

W "--- Startup config ---"
W ("StartMinimizedToTray=" + $(if ($cfg['StartMinimizedToTray']) { $cfg['StartMinimizedToTray'] } else { 'True (default)' }))
W ("StartupRotate=" + $(if ($cfg['StartupRotate']) { $cfg['StartupRotate'] } else { 'True (default)' }))
$sp = $cfg['StartupPath']
if (-not $sp) {
    W "StartupPath=(empty - auto-start reuses the saved wallpaper)"
} else {
    W ("StartupPath=" + $sp)
    W ("StartupExists=" + (Test-Path -LiteralPath $sp))
}
$run = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue
if ($run) {
    $cmd = $run.LiteWallpaper
    W ("Run entry=" + $(if ($cmd) { $cmd } else { '(none)' }))
    if ($cmd -and $cmd -notmatch '/autostart') { W "NOTE: Run entry lacks /autostart - preferred startup video will NOT apply" }
}
W ("DesktopImageOnShowDesktop=" + $(if ($cfg['DesktopImageOnShowDesktop']) { $cfg['DesktopImageOnShowDesktop'] } else { 'False (default)' }))
W ("DesktopImageHotkey=" + $(if ($cfg['DesktopImageHotkey']) { $cfg['DesktopImageHotkey'] } else { 'Ctrl+Alt+D (default)' }))
$dp = $cfg['DesktopImagePath']
if (-not $dp) {
    W "DesktopImagePath=(empty - hotkey swap disabled)"
} else {
    W ("DesktopImagePath=" + $dp)
    W ("DesktopImageExists=" + (Test-Path -LiteralPath $dp))
}
W ""

W "--- LiteWallpaper-error.log ---"
$log = Join-Path $dir 'LiteWallpaper-error.log'
if (Test-Path $log) {
    Get-Content $log -Encoding UTF8 | ForEach-Object { W $_ }
} else {
    W "(no managed crash log - crash was probably unmanaged / native)"
}
W ""

W "--- LAV Filters ---"
foreach ($p in @('C:\Program Files\LAVFilters','C:\Program Files (x86)\LAVFilters')) {
    if (Test-Path $p) { W ("FOUND " + $p) }
}
$cat = 'Registry::HKEY_CLASSES_ROOT\CLSID\{083863F1-70DE-11d0-BD40-00A0C911CE86}\Instance'
if (Test-Path $cat) {
    Get-ChildItem $cat | ForEach-Object { (Get-ItemProperty $_.PSPath).'FriendlyName' } |
        Where-Object { $_ -match 'LAV' } | ForEach-Object { W ("Filter: " + $_) }
}
W ""

W "--- Services ---"
Get-Service TermService,WerSvc,EventLog | ForEach-Object {
    W ($_.Name + " | " + $_.Status + " | " + $_.StartType)
}
if ((Get-Service WerSvc).Status -ne 'Running') {
    W "NOTE: WerSvc is stopped. Windows will NOT record native crash events"
    W "      (Application Error / faulting module). Start it before reproducing the crash."
}
W ""

W "--- Application event log (last 7 days, errors) ---"
try {
    $since = (Get-Date).AddDays(-7)
    $evts = Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=$since; Level=@(1,2)} -ErrorAction SilentlyContinue
    $hits = $evts | Where-Object { $_.Message -match 'LiteWallpaper|Application Error|\.NET Runtime|quartz|LAV' } | Select-Object -First 20
    if ($hits) {
        foreach ($e in $hits) {
            W ($e.TimeCreated.ToString('yyyy-MM-dd HH:mm:ss') + " | Id=" + $e.Id + " | " + $e.ProviderName)
            W ($e.Message.Substring(0, [Math]::Min(700, $e.Message.Length)))
            W "---"
        }
    } else { W "(no matching error events)" }
} catch { W ("Event log query failed: " + $_.Exception.Message) }
W ""
W "=== END ==="

Write-Host "Done. Report: $out"
