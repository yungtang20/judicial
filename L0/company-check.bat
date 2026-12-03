@echo off
setlocal ENABLEEXTENSIONS
chcp 65001 >nul

set "OUT=%USERPROFILE%\Desktop\judicial3-company-check.txt"
if exist "%OUT%" goto already

echo ============================================================ > "%OUT%"
echo Judicial3 company-side feasibility check (v2, one-shot) >> "%OUT%"
echo Time %DATE% %TIME% >> "%OUT%"
echo Machine %COMPUTERNAME% >> "%OUT%"
echo User %USERNAME% >> "%OUT%"
echo This report contains environment info only. No case data. >> "%OUT%"
echo ============================================================ >> "%OUT%"

echo [T1] .NET availability (self-contained exe does not require it) >> "%OUT%"
if exist "C:\Program Files\dotnet\dotnet.exe" (echo   dotnet.exe present >> "%OUT%") else (echo   dotnet.exe NOT present >> "%OUT%")
for /f "tokens=*" %%a in ('dotnet --version 2^>nul') do echo   dotnet version %%a >> "%OUT%"

echo [T2] Hardware (RAM / CPU / disk free) >> "%OUT%"
powershell -NoProfile -Command "$cs = Get-CimInstance Win32_ComputerSystem; $cpu = Get-CimInstance Win32_OperatingSystem; '  RAM total GB: ' + [math]::Round($cs.TotalPhysicalMemory / 1GB, 1); '  RAM free GB: ' + [math]::Round($cpu.FreePhysicalMemory * 1KB / 1GB, 1); '  CPU: ' + $cpu.Caption" >> "%OUT%" 2>&1
powershell -NoProfile -Command "Get-PSDrive -PSProvider FileSystem | ForEach-Object { '  Drive ' + $_.Name + ': free ' + [math]::Round($_.Free / 1GB, 1) + ' GB / used ' + [math]::Round($_.Used / 1GB, 1) + ' GB' }" >> "%OUT%" 2>&1

echo [T3] Screen resolution and DPI >> "%OUT%"
powershell -NoProfile -Command "Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.Screen]::AllScreens | ForEach-Object { '  ' + $_.DeviceName + ' ' + $_.Bounds.Width + 'x' + $_.Bounds.Height + ($_.Primary ? ' (primary)' : '') }; '  DPI: ' + [System.Drawing.Graphics]::FromHwnd([System.IntPtr]::Zero).DpiX" >> "%OUT%" 2>&1

echo [T4] WebView2 Runtime (required) >> "%OUT%"
if exist "C:\Program Files (x86)\Microsoft\EdgeWebView\Application" (echo   EdgeWebView directory present (machine) >> "%OUT%") else (echo   EdgeWebView directory NOT found (machine) >> "%OUT%")
if exist "%LOCALAPPDATA%\Microsoft\EdgeWebView\Application" (echo   EdgeWebView directory present (per-user) >> "%OUT%") else (echo   EdgeWebView directory NOT found (per-user) >> "%OUT%")
powershell -NoProfile -Command "$roots = @('C:\Program Files (x86)\Microsoft\EdgeWebView\Application', \"$env:LOCALAPPDATA\Microsoft\EdgeWebView\Application\"); foreach ($r in $roots) { if (Test-Path $r) { Get-ChildItem $r -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^\d+\.' } | ForEach-Object { '  WebView2 folder version: ' + $_.Name } } }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "foreach ($hive in 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients', 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients', 'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients') { if (Test-Path $hive) { Get-ChildItem $hive -ErrorAction SilentlyContinue | ForEach-Object { $pv = (Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).pv; if ($pv) { '  WebView2 registry ' + $hive.Split('\')[0] + ' pv=' + $pv } } } }" >> "%OUT%" 2>&1

echo [T5] Writable paths and file creation >> "%OUT%"
set "L=NO"
echo test > "%LOCALAPPDATA%\j3w.tmp" 2>nul
if exist "%LOCALAPPDATA%\j3w.tmp" (set "L=YES" & del "%LOCALAPPDATA%\j3w.tmp" >nul 2>&1)
echo   LocalAppData writable: %L% >> "%OUT%"
set "D=NO"
echo test > "%USERPROFILE%\Desktop\j3w.tmp" 2>nul
if exist "%USERPROFILE%\Desktop\j3w.tmp" (set "D=YES" & del "%USERPROFILE%\Desktop\j3w.tmp" >nul 2>&1)
echo   Desktop writable: %D% >> "%OUT%"
powershell -NoProfile -Command "foreach ($p in 'C:\Users\Public', \"$env:ProgramData\", \"$env:TEMP\") { $f = Join-Path $p 'j3w.tmp'; try { Set-Content -Path $f -Value 'test' -ErrorAction Stop; Remove-Item $f -Force -ErrorAction SilentlyContinue; '  ' + $p + ' writable: YES' } catch { '  ' + $p + ' writable: NO' } }" >> "%OUT%" 2>&1
echo   (this .bat location is usually the USB/intended program folder) >> "%OUT%"
powershell -NoProfile -Command "$f = Join-Path (Split-Path -Parent $MyInvocation.MyCommand.Path) 'j3w-bat-dir.tmp'; try { Set-Content -Path $f -Value 'test' -ErrorAction Stop; Remove-Item $f -Force -ErrorAction SilentlyContinue; '  bat folder writable: YES' } catch { '  bat folder writable: NO' }" >> "%OUT%" 2>&1

echo [T6] Drives and network shares (for Manual D reference) >> "%OUT%"
powershell -NoProfile -Command "Get-CimInstance Win32_LogicalDisk | ForEach-Object { '  ' + $_.DeviceID + ' type=' + $_.DriveType + ' label=' + $_.VolumeName + ' freeGB=' + [math]::Round($_.FreeSpace / 1GB, 1) }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "net use 2>&1 | Select-Object -First 8" >> "%OUT%" 2>&1

echo [T7] AI endpoints reachability (reachability only, no data sent) >> "%OUT%"
powershell -NoProfile -Command "foreach ($u in 'https://generativelanguage.googleapis.com/', 'https://integrate.api.nvidia.com/v1/models') { try { $r = Invoke-WebRequest -Uri $u -UseBasicParsing -TimeoutSec 10; '  ' + $u + ' -> HTTP ' + $r.StatusCode + ' reachable' } catch { $code = ''; try { $code = 'HTTP ' + [int]$_.Exception.Response.StatusCode } catch {}; $verdict = if ($code -ne '') { 'TLS+HTTP OK (endpoint returned ' + $code + ', network path open)' } else { 'CONNECTION FAILED' }; '  ' + $u + ' -> ' + $verdict + ' ' + $_.Exception.Message } }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "$proxy = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings' -ErrorAction SilentlyContinue); '  ProxyEnable: ' + $proxy.ProxyEnable; '  ProxyServer: ' + $proxy.ProxyServer; '  AutoConfigURL: ' + $proxy.AutoConfigURL" >> "%OUT%" 2>&1

echo [T8] DPAPI CurrentUser round-trip >> "%OUT%"
powershell -NoProfile -Command "try { Add-Type -AssemblyName System.Security -ErrorAction Stop } catch { '  WARN: System.Security assembly not loadable: ' + $_.Exception.Message }; try { $b = [Text.Encoding]::UTF8.GetBytes('roundtrip'); $e = [Security.Cryptography.ProtectedData]::Protect($b, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser); $d = [Security.Cryptography.ProtectedData]::Unprotect($e, $null, [Security.Cryptography.DataProtectionScope]::CurrentUser); if ([Text.Encoding]::UTF8.GetString($d) -eq 'roundtrip') { '  DPAPI round-trip OK' } else { '  DPAPI mismatch' } } catch { '  DPAPI FAILED: ' + $_.Exception.Message }" >> "%OUT%" 2>&1

echo [T9] Listening TCP ports (product must have no inbound listener) >> "%OUT%"
powershell -NoProfile -Command "Get-NetTCPConnection -State Listen -ErrorAction SilentlyContinue | ForEach-Object { $n = (Get-Process -Id $_.OwningProcess -ErrorAction SilentlyContinue).ProcessName; '  ' + $_.LocalAddress + ':' + $_.LocalPort + ' pid=' + $_.OwningProcess + ' name=' + $n }" >> "%OUT%" 2>&1

echo [T10] Application control (AppLocker / SmartScreen / AV) >> "%OUT%"
powershell -NoProfile -Command "$svc = Get-Service AppLocker -ErrorAction SilentlyContinue; if ($svc) { '  AppLocker service: ' + $svc.Status } else { '  AppLocker service: not present' }; try { $pol = Get-AppLockerPolicy -Effective -ErrorAction Stop; $xml = $pol.ToXml(); if ($xml -match '<RuleCollection') { '  AppLocker effective policy: PRESENT (length ' + $xml.Length + ')' } else { '  AppLocker effective policy: empty' } } catch { '  AppLocker policy: not readable (' + $_.Exception.Message + ')' }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "'  SmartScreen EnableSmartScreen: ' + (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer' -ErrorAction SilentlyContinue).SmartScreenEnable" >> "%OUT%" 2>&1
powershell -NoProfile -Command "Get-CimInstance -Namespace root/SecurityCenter2 -ClassName AntiVirusProduct -ErrorAction SilentlyContinue | ForEach-Object { '  AV: ' + $_.displayName }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "Get-CimInstance -Namespace root/SecurityCenter2 -ClassName FirewallProduct -ErrorAction SilentlyContinue | ForEach-Object { '  Firewall: ' + $_.displayName }" >> "%OUT%" 2>&1

echo [T11] Word installation (for Manual B) >> "%OUT%"
powershell -NoProfile -Command "try { $word = New-Object -ComObject Word.Application -ErrorAction Stop; '  Word COM: available, version ' + $word.Version; $word.Quit(); [System.Runtime.InteropServices.Marshal]::ReleaseComObject($word) | Out-Null } catch { '  Word COM: not available (' + $_.Exception.Message + ')' }" >> "%OUT%" 2>&1
powershell -NoProfile -Command "Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -match 'Office|Microsoft 365|Word' } | Select-Object -First 5 | ForEach-Object { '  Installed: ' + $_.DisplayName + ' ' + $_.DisplayVersion }" >> "%OUT%" 2>&1

echo [T12] MOTW note for files copied from USB >> "%OUT%"
echo   If the product EXE is blocked after copying from USB, right-click the EXE ^> Properties ^> check "Unblock" ^> OK, then run again. >> "%OUT%"

echo [System] Windows version and privileges >> "%OUT%"
ver >> "%OUT%"
net session >nul 2>&1
if %errorlevel%==0 (echo   running as administrator >> "%OUT%") else (echo   not administrator ^(normal office account^) >> "%OUT%")

echo [Generated] A test .docx was placed on the Desktop for Manual B >> "%OUT%"
powershell -NoProfile -Command "try { Add-Type -AssemblyName DocumentFormat.OpenXml -ErrorAction Stop; '  (skip: OpenXml already loaded)' } catch { }; $desktop = [Environment]::GetFolderPath('Desktop'); $testDoc = Join-Path $desktop 'j3-word-test.docx'; try { $ps = New-Object -ComObject Word.Application -ErrorAction Stop; $doc = $ps.Documents.Add(); $doc.Content.Text = 'judicial3 Word test - this file can be deleted.'; $doc.SaveAs([ref]$testDoc); $doc.Close(); $ps.Quit(); '  Test docx created: ' + $testDoc } catch { '  Test docx not created via Word COM; please test Word manually.' }" >> "%OUT%" 2>&1

echo [Manual] cannot be verified by script, please report: >> "%OUT%"
echo   A. Are unsigned EXE allowed (check T10; also report whether the product EXE launched) >> "%OUT%"
echo   B. Word: double-click the j3-word-test.docx on the Desktop; does it open normally? >> "%OUT%"
echo   C. Intended program folder writable: put the desktop-preview folder somewhere and try running the EXE >> "%OUT%"
echo   D. USB or internal share folder for the program (see T6 drive list) >> "%OUT%"
echo   E. Product EXE result: did Judicial3.Desktop.exe open? Any error popup? (screenshot if possible) >> "%OUT%"
echo. >> "%OUT%"
echo Send this file back to the developer: >> "%OUT%"
echo %OUT% >> "%OUT%"

echo.
echo Done. Report saved to:
echo %OUT%
pause
goto end

:already
echo Report already exists:
echo %OUT%
echo Delete it and run again if you want a fresh one.
pause

:end
endlocal
