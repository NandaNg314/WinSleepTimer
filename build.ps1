param(
    [string]$Version = "2.2.0",
    [switch]$RebuildIcon,
    [switch]$PortableOnly,
    [switch]$Run
)

$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $Root "src"
$InstallerDir = Join-Path $Root "installer"
$ResDir = Join-Path $Root "resources"
$DistDir = Join-Path $Root "dist"
$IconPath = Join-Path $ResDir "SleepTimer.ico"
$ManifestPath = Join-Path $ResDir "app.manifest"
$OutExe = Join-Path $Root "SleepTimer.exe"
$PortableZip = Join-Path $DistDir ("SleepTimer-v{0}-Portable.zip" -f $Version)
$SetupExe = Join-Path $DistDir ("SleepTimer-v{0}-Setup.exe" -f $Version)
$ChecksumFile = Join-Path $DistDir "SHA256SUMS.txt"

# 使用 .NET Framework 4.x 自带 csc，无需 VS 或 dotnet SDK
$Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "未找到 C# 编译器: $Csc"
}

function New-SleepTimerIcon {
    param([string]$TargetPath)

    Add-Type -AssemblyName System.Drawing

    $sizes = @(16, 24, 32, 48, 64, 128, 256)
    $pngChunks = New-Object System.Collections.Generic.List[byte[]]

    foreach ($sz in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($sz, $sz, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.Clear([System.Drawing.Color]::Transparent)

        $pad = [float]($sz * 0.06)
        $rect = New-Object System.Drawing.RectangleF($pad, $pad, ($sz - $pad * 2), ($sz - $pad * 2))
        $radius = [float]($rect.Width * 0.24)
        $diam = $radius * 2.0

        $path = New-Object System.Drawing.Drawing2D.GraphicsPath
        $path.AddArc($rect.X, $rect.Y, $diam, $diam, 180, 90)
        $path.AddArc($rect.Right - $diam, $rect.Y, $diam, $diam, 270, 90)
        $path.AddArc($rect.Right - $diam, $rect.Bottom - $diam, $diam, $diam, 0, 90)
        $path.AddArc($rect.X, $rect.Bottom - $diam, $diam, $diam, 90, 90)
        $path.CloseFigure()

        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 18, 128, 255),
            [System.Drawing.Color]::FromArgb(255, 0, 88, 204),
            [System.Drawing.Drawing2D.LinearGradientMode]::Vertical
        )
        $g.FillPath($bgBrush, $path)

        $borderPen = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(72, 255, 255, 255), [Math]::Max(1.0, $sz / 48.0))
        $g.DrawPath($borderPen, $path)

        $cx = [float]($sz / 2.0)
        $cy = [float]($sz * 0.52)
        $r = [float]($sz * 0.245)
        $stroke = [float][Math]::Max(1.8, $sz * 0.088)

        $iconPen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $stroke)
        $iconPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $iconPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

        $arcRect = New-Object System.Drawing.RectangleF(($cx - $r), ($cy - $r), ($r * 2.0), ($r * 2.0))
        $g.DrawArc($iconPen, $arcRect, -52.0, 284.0)
        $g.DrawLine($iconPen, $cx, [float]($cy - $r * 1.18), $cx, [float]($cy - $r * 0.12))

        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngChunks.Add($ms.ToArray())

        $ms.Dispose()
        $iconPen.Dispose()
        $borderPen.Dispose()
        $bgBrush.Dispose()
        $path.Dispose()
        $g.Dispose()
        $bmp.Dispose()
    }

    $dir = Split-Path -Parent $TargetPath
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

    $fs = [System.IO.File]::Open($TargetPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $bw = New-Object System.IO.BinaryWriter($fs)
    try {
        $bw.Write([UInt16]0)
        $bw.Write([UInt16]1)
        $bw.Write([UInt16]$sizes.Count)

        $offset = 6 + (16 * $sizes.Count)
        for ($i = 0; $i -lt $sizes.Count; $i++) {
            $sz = $sizes[$i]
            $bytes = $pngChunks[$i]
            $dimByte = if ($sz -ge 256) { [byte]0 } else { [byte]$sz }
            $bw.Write($dimByte)
            $bw.Write($dimByte)
            $bw.Write([byte]0)
            $bw.Write([byte]0)
            $bw.Write([UInt16]1)
            $bw.Write([UInt16]32)
            $bw.Write([UInt32]$bytes.Length)
            $bw.Write([UInt32]$offset)
            $offset += $bytes.Length
        }

        for ($i = 0; $i -lt $pngChunks.Count; $i++) {
            $bw.Write($pngChunks[$i])
        }
    } finally {
        $bw.Dispose()
        $fs.Dispose()
    }
}

if ($RebuildIcon -or -not (Test-Path $IconPath)) {
    Write-Host "[1/4] 生成应用图标: resources\SleepTimer.ico"
    New-SleepTimerIcon -TargetPath $IconPath
}

# 关闭可能锁定目标文件的运行中实例
$running = Get-Process -Name "SleepTimer" -ErrorAction SilentlyContinue
if ($running) {
    Write-Host "检测到正在运行的 SleepTimer 进程，正在关闭以替换程序..."
    $running | Stop-Process -Force
    Start-Sleep -Milliseconds 300
}

$sources = Get-ChildItem -Path $SrcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
if (-not $sources -or $sources.Count -eq 0) {
    throw "未在 $SrcDir 中找到任何 .cs 源码文件。"
}

Write-Host "[2/4] 正在编译主程序 SleepTimer.exe..."
$cscArgs = @(
    "/nologo",
    "/optimize+",
    "/warn:4",
    "/codepage:65001",
    "/utf8output",
    "/target:winexe",
    "/out:$OutExe",
    "/win32icon:$IconPath",
    "/win32manifest:$ManifestPath",
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Drawing.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Runtime.Serialization.dll",
    "/r:System.Xml.dll"
) + $sources

$proc = Start-Process -FilePath $Csc -ArgumentList $cscArgs -NoNewWindow -PassThru -Wait
if ($proc.ExitCode -ne 0) {
    throw "主程序编译失败，退出码: $($proc.ExitCode)"
}

$mainInfo = Get-Item $OutExe
Write-Host ("  主程序完成: {0} ({1:N1} KB)" -f $mainInfo.FullName, ($mainInfo.Length / 1KB))

if (-not (Test-Path $DistDir)) {
    New-Item -ItemType Directory -Path $DistDir -Force | Out-Null
}

# 打包便携版 ZIP（使用 .NET ZipFile，保证标准兼容与无多余嵌套）
Write-Host "[3/4] 正在打包便携版 ZIP..."
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
if (Test-Path $PortableZip) { Remove-Item $PortableZip -Force }
$zip = [System.IO.Compression.ZipFile]::Open($PortableZip, [System.IO.Compression.ZipArchiveMode]::Create)
try {
    [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
        $zip,
        $OutExe,
        "SleepTimer.exe",
        [System.IO.Compression.CompressionLevel]::Optimal
    ) | Out-Null
} finally {
    $zip.Dispose()
}
$zipInfo = Get-Item $PortableZip
Write-Host ("  便携包完成: {0} ({1:N1} KB)" -f $zipInfo.FullName, ($zipInfo.Length / 1KB))

$artifacts = @($PortableZip)

if (-not $PortableOnly -and (Test-Path $InstallerDir)) {
    Write-Host "[4/4] 正在编译安装版 SleepTimer-Setup.exe..."
    $setupSources = @(
        (Join-Path $SrcDir "Strings.cs"),
        (Join-Path $SrcDir "Theme.cs"),
        (Join-Path $SrcDir "Controls.cs"),
        (Join-Path $SrcDir "StartupManager.cs")
    ) + (Get-ChildItem -Path $InstallerDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName })

    $setupArgs = @(
        "/nologo",
        "/optimize+",
        "/warn:4",
        "/codepage:65001",
        "/utf8output",
        "/target:winexe",
        "/out:$SetupExe",
        "/win32icon:$IconPath",
        "/win32manifest:$ManifestPath",
        "/resource:$OutExe,SleepTimer.Payload.exe",
        "/r:System.dll",
        "/r:System.Core.dll",
        "/r:System.Drawing.dll",
        "/r:System.Windows.Forms.dll"
    ) + $setupSources

    $setupProc = Start-Process -FilePath $Csc -ArgumentList $setupArgs -NoNewWindow -PassThru -Wait
    if ($setupProc.ExitCode -ne 0) {
        throw "安装程序编译失败，退出码: $($setupProc.ExitCode)"
    }

    $setupInfo = Get-Item $SetupExe
    Write-Host ("  安装版完成: {0} ({1:N1} KB)" -f $setupInfo.FullName, ($setupInfo.Length / 1KB))
    $artifacts += $SetupExe
}

# 生成 SHA256 校验清单（UTF-8 无 BOM）
$sumLines = New-Object System.Collections.Generic.List[string]
foreach ($art in $artifacts) {
    $hash = (Get-FileHash -Path $art -Algorithm SHA256).Hash.ToLowerInvariant()
    $sumLines.Add("$hash  $(Split-Path -Leaf $art)")
}
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($ChecksumFile, $sumLines.ToArray(), $utf8NoBom)
Write-Host ("  校验清单: {0}" -f $ChecksumFile)

if ($Run) {
    Start-Process -FilePath $OutExe
}
