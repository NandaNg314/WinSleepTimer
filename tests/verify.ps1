$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$ExePath = Join-Path $Root "SleepTimer.exe"
$DistDir = Join-Path $Root "dist"
$PortableZip = Get-ChildItem -Path $DistDir -Filter "SleepTimer-v*-Portable.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$SetupExe = Get-ChildItem -Path $DistDir -Filter "SleepTimer-v*-Setup.exe" | Sort-Object LastWriteTime -Descending | Select-Object -First 1

$StateDir = Join-Path $env:LOCALAPPDATA "SleepTimer"
$StateFile = Join-Path $StateDir "state.json"
$BackupFile = Join-Path $StateDir "state.json.verify_bak"

$RunKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$ApprovedKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"
$UninstallKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\SleepTimer"

if (-not (Test-Path $ExePath)) {
    throw "未找到待测程序: $ExePath，请先运行 build.ps1。"
}

# 备份现有用户状态与开机自启动项，确保测试零污染
Get-Process -Name "SleepTimer" -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 250

if (Test-Path $StateFile) { Copy-Item $StateFile $BackupFile -Force }
$origRunVal = (Get-ItemProperty -Path $RunKey -Name "SleepTimer" -ErrorAction SilentlyContinue).SleepTimer
$origApprovedVal = (Get-ItemProperty -Path $ApprovedKey -Name "SleepTimer" -ErrorAction SilentlyContinue).SleepTimer
$hadExistingInstall = Test-Path $UninstallKey

$asm = [System.Reflection.Assembly]::LoadFrom($ExePath)
$svcType = $asm.GetType("SleepTimer.ShutdownSyncService")
$startupType = $asm.GetType("SleepTimer.StartupManager")
$nonPublicCtor = $svcType.GetConstructor([System.Reflection.BindingFlags]::Instance -bor [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::NonPublic, $null, @(), $null)

function New-SyncService {
    return $nonPublicCtor.Invoke(@())
}

function Assert-True {
    param([bool]$Cond, [string]$Msg)
    if (-not $Cond) { throw "断言失败: $Msg" }
    Write-Host ("  [PASS] " + $Msg)
}

function Ensure-SystemIdle {
    $p = Start-Process -FilePath "$env:WINDIR\System32\shutdown.exe" -ArgumentList "/a" -NoNewWindow -PassThru -Wait
    return $p.ExitCode
}

$passed = 0
$sandbox1 = Join-Path $env:TEMP ("SleepTimer_Verify_Keep_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
$sandbox2 = Join-Path $env:TEMP ("SleepTimer_Verify_Clean_" + [Guid]::NewGuid().ToString("N").Substring(0, 8))

try {
    Ensure-SystemIdle | Out-Null
    Start-Sleep -Milliseconds 400
    if (Test-Path $StateFile) { Remove-Item $StateFile -Force }

    Write-Host "=== 1. 空闲基线同步测试 ==="
    $svc = New-SyncService
    $svc.Start()
    $cur = $svc.Current
    Assert-True ($cur.Kind.ToString() -eq "Idle") "启动初始状态为 Idle"
    Assert-True ($cur.EventLogAvailable -eq $true) "Windows 系统事件日志可读且已开启实时监听"

    Write-Host "=== 2. 连续 3 轮「设置 -> 取消」回归测试 ==="
    for ($round = 1; $round -le 3; $round++) {
        $target = [DateTime]::Now.AddMinutes(45 + $round)
        $sRes = $svc.Schedule($target, ($round -eq 2))
        Assert-True ($sRes.Success -and $sRes.ExitCode -eq 0) "第 $round 轮 Schedule 成功 (ExitCode=$($sRes.ExitCode))"
        Assert-True ($sRes.Snapshot.Kind.ToString() -eq "Scheduled") "第 $round 轮状态切换为 Scheduled"
        Assert-True ($sRes.Snapshot.ForceClose -eq ($round -eq 2)) "第 $round 轮 ForceClose 状态匹配"
        Start-Sleep -Milliseconds 350

        $cRes = $svc.Cancel()
        Assert-True ($cRes.Outcome.ToString() -eq "Cancelled" -and $cRes.ExitCode -eq 0) "第 $round 轮 Cancel 一次成功且返回 0"
        Assert-True ($cRes.Snapshot.Kind.ToString() -eq "Idle") "第 $round 轮取消后状态回落 Idle"
        Start-Sleep -Milliseconds 300
    }

    Write-Host "=== 3. 重复取消幂等同步测试 ==="
    $cIdle = $svc.Cancel()
    Assert-True ($cIdle.Outcome.ToString() -eq "AlreadyIdle" -and $cIdle.ExitCode -eq 1116) "空闲时再次 Cancel 返回 AlreadyIdle (1116)"

    Write-Host "=== 4. 重启后 state.json 持久化对账恢复测试 ==="
    $target4 = [DateTime]::Now.AddMinutes(90)
    $sRes4 = $svc.Schedule($target4, $true)
    Assert-True ($sRes4.Success) "设定 90 分钟强制关机计划成功"
    Start-Sleep -Milliseconds 400
    $svc.Dispose()

    $svcReborn = New-SyncService
    $svcReborn.Start()
    $snapReborn = $svcReborn.Current
    Assert-True ($snapReborn.Kind.ToString() -eq "Scheduled") "重启新实例自动恢复 Scheduled 状态"
    $deltaSec = [Math]::Abs(($snapReborn.TargetUtc.ToLocalTime() - $target4).TotalSeconds)
    Assert-True ($deltaSec -lt 3.0) ("重启恢复的目标时间精准一致 (误差 {0:N2}s)" -f $deltaSec)
    Assert-True ($snapReborn.ForceClose -eq $true) "重启恢复的 ForceClose=/f 标志一致"
    $svcReborn.Dispose()

    Write-Host "=== 5. state.json 丢失时从 EventLog 1074 备注灾备恢复测试 ==="
    Start-Sleep -Milliseconds 800
    if (Test-Path $StateFile) { Remove-Item $StateFile -Force }
    $svcDisaster = New-SyncService
    $svcDisaster.Start()
    $snapDisaster = $svcDisaster.Current
    Assert-True ($snapDisaster.Kind.ToString() -eq "Scheduled") "删除 state.json 后依然从系统事件 1074 Comment 恢复 Scheduled"
    $deltaSec2 = [Math]::Abs(($snapDisaster.TargetUtc.ToLocalTime() - $target4).TotalSeconds)
    Assert-True ($deltaSec2 -lt 3.0) ("Comment 恢复目标时间精准一致 (误差 {0:N2}s)" -f $deltaSec2)
    Assert-True ($snapDisaster.ForceClose -eq $true) "Comment 恢复 ForceClose=/f 标志一致"

    Write-Host "=== 6. 外部 shutdown /a 实时推送同步测试 ==="
    Start-Sleep -Milliseconds 1100
    $sw6 = [System.Diagnostics.Stopwatch]::StartNew()
    $extAbortCode = Ensure-SystemIdle
    Assert-True ($extAbortCode -eq 0) "外部独立执行 shutdown /a 成功中止 (ExitCode=$extAbortCode)"
    $gotCancel = $false
    while ($sw6.ElapsedMilliseconds -lt 5000) {
        if ($svcDisaster.Current.Kind.ToString() -eq "Idle") { $gotCancel = $true; break }
        Start-Sleep -Milliseconds 100
    }
    Assert-True ($gotCancel) ("EventLogWatcher 在 {0}ms 内自动捕获外部取消并同步为 Idle" -f $sw6.ElapsedMilliseconds)

    Write-Host "=== 7. 外部 shutdown /s 实时推送同步 + 一键取消测试 ==="
    $sw7 = [System.Diagnostics.Stopwatch]::StartNew()
    $pExt = Start-Process -FilePath "$env:WINDIR\System32\shutdown.exe" -ArgumentList "/s /t 3600" -NoNewWindow -PassThru -Wait
    Assert-True ($pExt.ExitCode -eq 0) "外部独立执行 shutdown /s /t 3600 成功"
    $gotExt = $false
    while ($sw7.ElapsedMilliseconds -lt 5000) {
        if ($svcDisaster.Current.Kind.ToString() -eq "ExternalScheduled") { $gotExt = $true; break }
        Start-Sleep -Milliseconds 100
    }
    $extSnap = $svcDisaster.Current
    Assert-True ($gotExt) ("EventLogWatcher 在 {0}ms 内自动捕获外部关机计划 (来源: $($extSnap.ExternalProcess))" -f $sw7.ElapsedMilliseconds)
    $cancelExtRes = $svcDisaster.Cancel()
    Assert-True ($cancelExtRes.Outcome.ToString() -eq "Cancelled" -and $cancelExtRes.ExitCode -eq 0) "SleepTimer 一键取消外部关机计划成功"
    Assert-True ($svcDisaster.Current.Kind.ToString() -eq "Idle") "取消外部计划后回到 Idle"
    $svcDisaster.Dispose()

    Write-Host "=== 8. 便携版 ZIP 完整性校验 ==="
    Assert-True ($null -ne $PortableZip) "已生成便携包 ZIP"
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipArc = [System.IO.Compression.ZipFile]::OpenRead($PortableZip.FullName)
    try {
        $entry = $zipArc.GetEntry("SleepTimer.exe")
        Assert-True ($null -ne $entry -and $entry.Length -eq (Get-Item $ExePath).Length) "ZIP 内包含完整 SleepTimer.exe 且字节长度一致"
    } finally {
        $zipArc.Dispose()
    }

    Write-Host "=== 9. 开机自启动管理器（Run + StartupApproved）实测 ==="
    $setEnabledMethod = $startupType.GetMethod("SetEnabled")
    $getStatusMethod = $startupType.GetMethod("GetStatus")
    $exePathStr = [string]$ExePath

    $callArgs = New-Object object[] 3
    $callArgs[0] = $exePathStr; $callArgs[1] = $true; $callArgs[2] = $null
    $okOn = $setEnabledMethod.Invoke($null, $callArgs)
    Assert-True ($okOn -eq $true) "StartupManager.SetEnabled(true) 成功"
    $regCmd = (Get-ItemProperty -Path $RunKey -Name "SleepTimer").SleepTimer
    Assert-True ($regCmd -eq ('"' + $exePathStr + '" --minimized')) "注册表 Run 键值精确为带引号的 --minimized 命令"
    $stOn = $getStatusMethod.Invoke($null, [object[]]@($exePathStr))
    Assert-True ($stOn.IsEnabled -eq $true) "GetStatus().IsEnabled 为 true"

    # 模拟 Windows 任务管理器禁用启动项（StartupApproved 首字节 0x03）
    if (-not (Test-Path $ApprovedKey)) { New-Item -Path $ApprovedKey -Force | Out-Null }
    $disabledBytes = [byte[]]@(0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)
    Set-ItemProperty -Path $ApprovedKey -Name "SleepTimer" -Value $disabledBytes -Type Binary
    $stDis = $getStatusMethod.Invoke($null, [object[]]@($exePathStr))
    Assert-True ($stDis.IsDisabledByTaskManager -eq $true -and $stDis.IsEnabled -eq $false) "准确探测到任务管理器禁用状态"

    # 重新开启应自动恢复 StartupApproved 启用状态
    $callArgs2 = New-Object object[] 3
    $callArgs2[0] = $exePathStr; $callArgs2[1] = $true; $callArgs2[2] = $null
    $okReOn = $setEnabledMethod.Invoke($null, $callArgs2)
    $stReOn = $getStatusMethod.Invoke($null, [object[]]@($exePathStr))
    Assert-True ($okReOn -eq $true -and $stReOn.IsEnabled -eq $true -and $stReOn.IsDisabledByTaskManager -eq $false) "重新开启自动恢复 StartupApproved 启用态"

    # 关闭并验证清理干净
    $callArgsOff = New-Object object[] 3
    $callArgsOff[0] = $exePathStr; $callArgsOff[1] = $false; $callArgsOff[2] = $null
    $okOff = $setEnabledMethod.Invoke($null, $callArgsOff)
    $runStill = Get-ItemProperty -Path $RunKey -Name "SleepTimer" -ErrorAction SilentlyContinue
    Assert-True ($okOff -eq $true -and $null -eq $runStill) "关闭开机自启动后注册表键已彻底清除"

    Write-Host "=== 10. 安装版 Setup.exe 静默安装 + 快捷方式 + 安全卸载全链路测试 ==="
    Assert-True ($null -ne $SetupExe) "已生成单文件安装程序 Setup.exe"
    if ($hadExistingInstall) {
        Write-Host "  [SKIP] 检测到系统已安装正式版 SleepTimer，跳过会改动现有安装项的沙盒安装测试"
    } else {
        $desktopLnk = Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "SleepTimer.lnk"
        $startMenuLnk = Join-Path ([Environment]::GetFolderPath("Programs")) "SleepTimer\SleepTimer.lnk"
        $origHash = (Get-FileHash -Path $ExePath -Algorithm SHA256).Hash

        # 10A. 静默安装到沙盒 1（带桌面/开始菜单快捷方式 + 开机自启动）
        $pInst = Start-Process -FilePath $SetupExe.FullName -ArgumentList ("--silent --dir=`"$sandbox1`" --autostart") -PassThru -Wait
        Assert-True ($pInst.ExitCode -eq 0) "Setup.exe 静默安装退出码 0"

        $instMainExe = Join-Path $sandbox1 "SleepTimer.exe"
        $instUninstExe = Join-Path $sandbox1 "Uninstall.exe"
        Assert-True ((Test-Path $instMainExe) -and (Get-FileHash $instMainExe -Algorithm SHA256).Hash -eq $origHash) "释放的主程序 SleepTimer.exe 哈希完全一致"
        Assert-True (Test-Path $instUninstExe) "已放置独立卸载器 Uninstall.exe"
        Assert-True ((Test-Path $desktopLnk) -and (Get-Item $desktopLnk).Length -gt 100) "桌面快捷方式 .lnk 已成功创建"
        Assert-True ((Test-Path $startMenuLnk) -and (Get-Item $startMenuLnk).Length -gt 100) "开始菜单快捷方式 .lnk 已成功创建"

        $unReg = Get-ItemProperty -Path $UninstallKey
        Assert-True ($unReg.DisplayName -eq "SleepTimer" -and $unReg.InstallLocation -eq $sandbox1) "Windows 应用卸载注册表项完整准确"
        $autoRun = (Get-ItemProperty -Path $RunKey -Name "SleepTimer").SleepTimer
        Assert-True ($autoRun -eq ('"' + $instMainExe + '" --minimized')) "安装勾选自启动后注册表指向新安装路径"

        # 放入一个非本程序文件，验证安全卸载绝不误删用户其他文件
        $keepFile = Join-Path $sandbox1 "keep_me.txt"
        "do not delete" | Set-Content -Path $keepFile -Encoding UTF8

        # 从安装目录直接运行 Uninstall.exe --uninstall --silent（测试延迟自删 + 安全保留非空目录）
        $pUn1 = Start-Process -FilePath $instUninstExe -ArgumentList "--uninstall --silent" -PassThru -Wait
        Assert-True ($pUn1.ExitCode -eq 0) "Uninstall.exe 静默卸载退出码 0"
        $deadline = [DateTime]::UtcNow.AddSeconds(5)
        while ((Test-Path $instUninstExe) -and [DateTime]::UtcNow -lt $deadline) { Start-Sleep -Milliseconds 150 }

        Assert-True (-not (Test-Path $instMainExe)) "卸载后 SleepTimer.exe 已删除"
        Assert-True (-not (Test-Path $instUninstExe)) "卸载后 Uninstall.exe 已完成自删"
        Assert-True (Test-Path $keepFile) "安全红线验证：自定义目录内的无关文件 keep_me.txt 完好无损"
        Assert-True (-not (Test-Path $desktopLnk)) "卸载后桌面快捷方式已删除"
        Assert-True (-not (Test-Path $startMenuLnk)) "卸载后开始菜单快捷方式已删除"
        Assert-True (-not (Test-Path $UninstallKey)) "卸载后 Windows 应用卸载注册表项已清除"
        Assert-True ($null -eq (Get-ItemProperty -Path $RunKey -Name "SleepTimer" -ErrorAction SilentlyContinue)) "卸载后开机自启动项已清除"

        # 10B. 干净空目录安装+卸载：验证空安装文件夹本身也会被彻底删净
        $pInst2 = Start-Process -FilePath $SetupExe.FullName -ArgumentList ("--silent --dir=`"$sandbox2`" --no-desktop --no-startmenu") -PassThru -Wait
        Assert-True ($pInst2.ExitCode -eq 0 -and (Test-Path (Join-Path $sandbox2 "SleepTimer.exe"))) "无快捷方式静默安装成功"
        $pUn2 = Start-Process -FilePath (Join-Path $sandbox2 "Uninstall.exe") -ArgumentList "--uninstall --silent" -PassThru -Wait
        Assert-True ($pUn2.ExitCode -eq 0) "空目录卸载退出码 0"
        $deadline2 = [DateTime]::UtcNow.AddSeconds(5)
        while ((Test-Path $sandbox2) -and [DateTime]::UtcNow -lt $deadline2) { Start-Sleep -Milliseconds 150 }
        Assert-True (-not (Test-Path $sandbox2)) "空安装目录卸载后连同文件夹彻底清理，零残留"
    }

    Write-Host "=== 11. 中英双语词典与跨语言 1074 备注灾备解析测试 ==="
    $stringsType = $asm.GetType("SleepTimer.Strings")
    $langPrefType = $asm.GetType("SleepTimer.LanguagePreference")
    $prefProp = $stringsType.GetProperty("CurrentPreference")
    $isZhProp = $stringsType.GetProperty("IsChinese")
    $btnStartProp = $stringsType.GetProperty("BtnStart")
    $parseMethod = $svcType.GetMethod("TryParseSleepTimerComment", ([System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Static))

    $prefProp.SetValue($null, [Enum]::Parse($langPrefType, "EnUs"), $null)
    Assert-True (($isZhProp.GetValue($null, $null) -eq $false) -and ($btnStartProp.GetValue($null, $null) -eq "Schedule Shutdown")) "切换为 EnUs 后 UI 词典正确返回英文文案"

    $prefProp.SetValue($null, [Enum]::Parse($langPrefType, "ZhCn"), $null)
    Assert-True (($isZhProp.GetValue($null, $null) -eq $true) -and ($btnStartProp.GetValue($null, $null) -eq "开始定时关机")) "切换为 ZhCn 后 UI 词典正确返回中文文案"

    # 验证中英文双格式 1074 备注都能跨语言无损解析
    $pZh = New-Object object[] 3; $pZh[0] = "SleepTimer 定时关机：预计于 2026-12-02 23:45:00 关机（强制）"
    $okZh = $parseMethod.Invoke($null, $pZh)
    Assert-True ($okZh -eq $true -and $pZh[2] -eq $true -and $pZh[1].ToString("HH:mm:ss") -eq "23:45:00") "兼容解析中文强制关机备注"

    $pEn = New-Object object[] 3; $pEn[0] = "SleepTimer: Scheduled shutdown at 2026-12-02 23:50:00 (Force)"
    $okEn = $parseMethod.Invoke($null, $pEn)
    Assert-True ($okEn -eq $true -and $pEn[2] -eq $true -and $pEn[1].ToString("HH:mm:ss") -eq "23:50:00") "兼容解析英文强制关机备注"

    $pEnStd = New-Object object[] 3; $pEnStd[0] = "SleepTimer: Scheduled shutdown at 2026-12-02 22:15:00"
    $okEnStd = $parseMethod.Invoke($null, $pEnStd)
    Assert-True ($okEnStd -eq $true -and $pEnStd[2] -eq $false -and $pEnStd[1].ToString("HH:mm:ss") -eq "22:15:00") "兼容解析英文标准关机备注"

    $prefProp.SetValue($null, [Enum]::Parse($langPrefType, "Auto"), $null)

    Write-Host "=== 12. 无窗口 CLI 接口与 --if-idle 保护 + 实时同步测试 ==="
    function Invoke-SleepCli([string[]]$cliArgs) {
        $psi = New-Object System.Diagnostics.ProcessStartInfo
        $psi.FileName = $ExePath
        $psi.Arguments = ($cliArgs -join " ")
        $psi.UseShellExecute = $false
        $psi.CreateNoWindow = $true
        $psi.RedirectStandardOutput = $true
        $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
        $p = [System.Diagnostics.Process]::Start($psi)
        $out = $p.StandardOutput.ReadToEnd().Trim()
        if (-not $p.WaitForExit(8000)) { $p.Kill(); throw "CLI 超时: $($psi.Arguments)" }
        return @{ Code = $p.ExitCode; Output = $out }
    }

    $rStatus0 = Invoke-SleepCli @("--status", "--json")
    $j0 = $rStatus0.Output | ConvertFrom-Json
    Assert-True ($rStatus0.Code -eq 0 -and $j0.ok -eq $true -and $j0.state -eq "Idle") "CLI --status --json 返回正确 Idle JSON"

    $rSched = Invoke-SleepCli @("--schedule", "120", "--if-idle", "--json")
    $jSched = $rSched.Output | ConvertFrom-Json
    Assert-True ($rSched.Code -eq 0 -and $jSched.ok -eq $true -and $jSched.state -eq "Scheduled" -and $jSched.remainingSeconds -ge 110) "CLI --schedule 120 --if-idle --json 成功设定定时关机"

    $rBusy = Invoke-SleepCli @("--schedule", "300", "--if-idle", "--json")
    $jBusy = $rBusy.Output | ConvertFrom-Json
    Assert-True ($rBusy.Code -eq 2 -and $jBusy.ok -eq $false -and $jBusy.outcome -eq "AlreadyScheduled") "CLI --if-idle 保护生效：已有计划时不覆盖且返回退出码 2"

    $rStatus1 = Invoke-SleepCli @("--status", "--json")
    $j1 = $rStatus1.Output | ConvertFrom-Json
    Assert-True ($rStatus1.Code -eq 0 -and $j1.state -eq "Scheduled" -and $j1.remainingSeconds -le 125) "CLI 查询到刚刚设定的精准倒计时（未被覆盖）"

    $rCancel = Invoke-SleepCli @("--cancel", "--json")
    $jCancel = $rCancel.Output | ConvertFrom-Json
    Assert-True ($rCancel.Code -eq 0 -and $jCancel.ok -eq $true -and $jCancel.state -eq "Idle" -and $jCancel.outcome -eq "Cancelled") "CLI --cancel --json 一次取消成功"

    $rCancel2 = Invoke-SleepCli @("--cancel", "--json")
    $jCancel2 = $rCancel2.Output | ConvertFrom-Json
    Assert-True ($rCancel2.Code -eq 0 -and $jCancel2.ok -eq $true -and $jCancel2.outcome -eq "AlreadyIdle") "CLI 重复 --cancel 幂等返回 AlreadyIdle"

    $passed = 1
    Write-Host ""
    Write-Host "ALL 12 VERIFICATION SUITES PASSED!" -ForegroundColor Green
}
finally {
    Ensure-SystemIdle | Out-Null
    if (Test-Path $sandbox1) { Remove-Item $sandbox1 -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path $sandbox2) { Remove-Item $sandbox2 -Recurse -Force -ErrorAction SilentlyContinue }

    if ($null -ne $origRunVal) {
        Set-ItemProperty -Path $RunKey -Name "SleepTimer" -Value $origRunVal
    } else {
        Remove-ItemProperty -Path $RunKey -Name "SleepTimer" -ErrorAction SilentlyContinue
    }

    if ($null -ne $origApprovedVal) {
        if (-not (Test-Path $ApprovedKey)) { New-Item -Path $ApprovedKey -Force | Out-Null }
        Set-ItemProperty -Path $ApprovedKey -Name "SleepTimer" -Value $origApprovedVal -Type Binary
    } else {
        Remove-ItemProperty -Path $ApprovedKey -Name "SleepTimer" -ErrorAction SilentlyContinue
    }

    if (Test-Path $BackupFile) {
        Move-Item $BackupFile $StateFile -Force
    } elseif (Test-Path $StateFile) {
        Remove-Item $StateFile -Force
    }
}

if ($passed -ne 1) { exit 1 }
