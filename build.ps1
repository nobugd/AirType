#requires -version 5.1
<#
轻语 AirType 构建脚本

环境要求：
  - Windows（x64）
  - .NET Framework 4.8（使用系统自带 csc.exe 编译，无需 dotnet SDK / MSVC）
  - 运行需已安装 Microsoft Edge WebView2 Runtime（Windows 11 通常自带）

版本：
  - 完整版 dist\AirType.exe         全部 5 种悬浮外观（含金渐层与 Lucky 图集）
  - 精简版 dist\AirType-Lite.exe    仅保留白色趴趴猫（不含其他外观与图集资源）

输入：
  - src\PhoneInput\*.cs                C# 源码（含桌面 WebView2 界面与手机页面的内嵌资源）
  - src\PhoneInput\web\*               桌面端 WebView2 界面（index.html / app.css / app.js）
  - src\PhoneInput\mobile\*            手机端输入页面（index.html / app.css / app.js）
  - src\PhoneInput\sprites\*           白色小猫与完整版宠物图集
  - src\PhoneInput\app.manifest        应用清单（DPI 感知等）
  - assets\app.ico                     程序与托盘图标
  - QRCoder.dll / QRCoder.LICENSE.txt  二维码生成库及许可
  - lib\WebView2\*                     手动引入的 WebView2 托管程序集、x64 Loader 与许可

输出：
  - dist\AirType.exe                   完整版主程序
  - dist\AirType-Lite.exe              精简版主程序
  - dist\*.dll                         运行所需依赖（QRCoder、WebView2）
  - dist\*.txt                         第三方许可文件

用法（在项目根目录执行）：
  powershell -ExecutionPolicy Bypass -File .\build.ps1                 # 同时构建完整版和精简版
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # 只构建完整版
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # 只构建精简版
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -SingleFile     # 额外构建单文件版（dist-single\*.exe，仅需发送一个文件）

注意：构建前请先退出正在运行的轻语（托盘 / 悬浮球右键“退出轻语”），
      否则 dist 下的文件被占用会导致复制或覆盖失败。
#>
[CmdletBinding()]
param(
    [ValidateSet('All', 'Full', 'Lite')]
    [string]$Edition = 'All',
    [switch]$SingleFile
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Push-Location $root

try {
    $candidates = @(
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
        (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
    )
    $csc = $candidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if (-not $csc) {
        throw '未找到 .NET Framework 4.x 的 csc.exe，请先安装 .NET Framework 4.8。'
    }

    $sourceDir = Join-Path $root 'src\PhoneInput'
    $mobileDir = Join-Path $sourceDir 'mobile'
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null

    Copy-Item -LiteralPath (Join-Path $root 'QRCoder.dll') -Destination $dist -Force
    Copy-Item -LiteralPath (Join-Path $root 'QRCoder.LICENSE.txt') -Destination $dist -Force

    $webViewDir = Join-Path $root 'lib\WebView2'
    Copy-Item -LiteralPath (Join-Path $webViewDir 'Microsoft.Web.WebView2.Core.dll') -Destination $dist -Force
    Copy-Item -LiteralPath (Join-Path $webViewDir 'Microsoft.Web.WebView2.WinForms.dll') -Destination $dist -Force
    Copy-Item -LiteralPath (Join-Path $webViewDir 'WebView2Loader.dll') -Destination $dist -Force
    Copy-Item -LiteralPath (Join-Path $webViewDir 'LICENSE.txt') -Destination (Join-Path $dist 'WebView2.LICENSE.txt') -Force

    $legacy = Join-Path $dist 'PhoneInput.exe'
    if (Test-Path -LiteralPath $legacy) {
        Remove-Item -LiteralPath $legacy -Force
    }

    $icon = Join-Path $root 'assets\app.ico'
    $manifest = Join-Path $sourceDir 'app.manifest'
    $sources = Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter '*.cs' |
        Sort-Object FullName |
        ForEach-Object { $_.FullName }

    $baseResources = @(
        "/resource:$(Join-Path $sourceDir 'corners.js'),PhoneInput.corners.js",
        "/resource:$(Join-Path $mobileDir 'index.html'),PhoneInput.mobile.index.html",
        "/resource:$(Join-Path $mobileDir 'app.css'),PhoneInput.mobile.app.css",
        "/resource:$(Join-Path $mobileDir 'app.js'),PhoneInput.mobile.app.js",
        "/resource:$(Join-Path $sourceDir 'web\index.html'),PhoneInput.web.index.html",
        "/resource:$(Join-Path $sourceDir 'web\app.css'),PhoneInput.web.app.css",
        "/resource:$(Join-Path $sourceDir 'web\shadows.js'),PhoneInput.web.shadows.js",
        "/resource:$(Join-Path $sourceDir 'web\app.js'),PhoneInput.web.app.js",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-reach.png'),PhoneInput.sprites.cat-reach.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-idle.png'),PhoneInput.sprites.cat-idle.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-play-blink.png'),PhoneInput.sprites.cat-play-blink.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-play-look.png'),PhoneInput.sprites.cat-play-look.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-play-paw.png'),PhoneInput.sprites.cat-play-paw.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-yawn-1.png'),PhoneInput.sprites.cat-yawn-1.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-yawn-2.png'),PhoneInput.sprites.cat-yawn-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-sleep-down.png'),PhoneInput.sprites.cat-sleep-down.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-sleep-1.png'),PhoneInput.sprites.cat-sleep-1.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-sleep-2.png'),PhoneInput.sprites.cat-sleep-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-wake.png'),PhoneInput.sprites.cat-wake.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-grab.png'),PhoneInput.sprites.cat-grab.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-grab-2.png'),PhoneInput.sprites.cat-grab-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-grab-3.png'),PhoneInput.sprites.cat-grab-3.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-peek.png'),PhoneInput.sprites.cat-peek.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-peek-perk.png'),PhoneInput.sprites.cat-peek-perk.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-peek-bottom-perk.png'),PhoneInput.sprites.cat-peek-bottom-perk.png",
        "/resource:$(Join-Path $sourceDir 'sprites\cat-peek-bottom.png'),PhoneInput.sprites.cat-peek-bottom.png"
    )

    $fullOnlyResources = @(
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-reach.png'),PhoneInput.sprites.goldcat-reach.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-idle.png'),PhoneInput.sprites.goldcat-idle.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-play-blink.png'),PhoneInput.sprites.goldcat-play-blink.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-play-look.png'),PhoneInput.sprites.goldcat-play-look.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-play-paw.png'),PhoneInput.sprites.goldcat-play-paw.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-yawn-1.png'),PhoneInput.sprites.goldcat-yawn-1.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-yawn-2.png'),PhoneInput.sprites.goldcat-yawn-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-sleep-down.png'),PhoneInput.sprites.goldcat-sleep-down.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-sleep-1.png'),PhoneInput.sprites.goldcat-sleep-1.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-sleep-2.png'),PhoneInput.sprites.goldcat-sleep-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-wake.png'),PhoneInput.sprites.goldcat-wake.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-grab.png'),PhoneInput.sprites.goldcat-grab.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-grab-2.png'),PhoneInput.sprites.goldcat-grab-2.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-grab-3.png'),PhoneInput.sprites.goldcat-grab-3.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-peek.png'),PhoneInput.sprites.goldcat-peek.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-peek-perk.png'),PhoneInput.sprites.goldcat-peek-perk.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-peek-bottom-perk.png'),PhoneInput.sprites.goldcat-peek-bottom-perk.png",
        "/resource:$(Join-Path $sourceDir 'sprites\goldcat-peek-bottom.png'),PhoneInput.sprites.goldcat-peek-bottom.png",
        "/resource:$(Join-Path $sourceDir 'sprites\lucky-reach.png'),PhoneInput.sprites.lucky-reach.png",
        "/resource:$(Join-Path $sourceDir 'sprites\lucky-atlas.png'),PhoneInput.sprites.lucky-atlas.png"
    )

    function Build-Edition {
        param(
            [string]$Label,
            [string]$OutputName,
            [bool]$IsLite
        )

        $out = Join-Path $dist $OutputName
        if (Test-Path -LiteralPath $out) {
            Remove-Item -LiteralPath $out -Force
        }

        $cscArgs = @(
            '/nologo',
            '/target:winexe',
            '/platform:anycpu',
            '/optimize+',
            '/debug-',
            '/codepage:65001',
            '/warn:4',
            "/out:$out",
            "/win32manifest:$manifest"
        )
        if ($IsLite) {
            $cscArgs += '/define:LITE'
        }
        if (Test-Path -LiteralPath $icon) {
            $cscArgs += "/win32icon:$icon"
        }

        $cscArgs += @(
            '/r:System.dll',
            '/r:System.Core.dll',
            '/r:System.Drawing.dll',
            '/r:System.Windows.Forms.dll',
            "/r:$(Join-Path (Split-Path -Parent $csc) 'WPF\UIAutomationClient.dll')",
            "/r:$(Join-Path (Split-Path -Parent $csc) 'WPF\UIAutomationTypes.dll')",
            "/r:$(Join-Path $root 'QRCoder.dll')",
            "/r:$(Join-Path $webViewDir 'Microsoft.Web.WebView2.Core.dll')",
            "/r:$(Join-Path $webViewDir 'Microsoft.Web.WebView2.WinForms.dll')"
        )
        $cscArgs += $baseResources
        if (-not $IsLite) {
            $cscArgs += $fullOnlyResources
        }
        $cscArgs += $sources

        & $csc @cscArgs
        if ($LASTEXITCODE -ne 0) {
            throw "编译失败：$Label（csc 退出码 $LASTEXITCODE）。"
        }

        $exe = Get-Item -LiteralPath $out
        Write-Host ("构建成功：{0} - {1} ({2:N0} 字节)" -f $Label, $exe.FullName, $exe.Length)
    }

    if ($Edition -eq 'Full' -or $Edition -eq 'All') {
        Build-Edition -Label '完整版' -OutputName 'AirType.exe' -IsLite $false
    }
    if ($Edition -eq 'Lite' -or $Edition -eq 'All') {
        Build-Edition -Label '精简版' -OutputName 'AirType-Lite.exe' -IsLite $true
    }

    if ($SingleFile) {
        $versionMatch = [regex]::Match((Get-Content -LiteralPath (Join-Path $sourceDir 'AssemblyInfo.cs') -Raw), 'AssemblyInformationalVersion\("([^"]+)"\)')
        $version = if ($versionMatch.Success) { $versionMatch.Groups[1].Value } else { 'dev' }
        $distSingle = Join-Path $root 'dist-single'
        New-Item -ItemType Directory -Force -Path $distSingle | Out-Null
        $launcher = Join-Path $root 'tools\SingleFileLauncher.cs'

        function Build-SingleFileEdition {
            param(
                [string]$Label,
                [string]$ExeName,
                [string]$OutName
            )

            $stage = Join-Path $distSingle ('.stage-' + $OutName)
            $zip = Join-Path $distSingle ('.payload-' + $OutName + '.zip')
            if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
            New-Item -ItemType Directory -Force -Path $stage | Out-Null
            $files = @(
                $ExeName,
                'Microsoft.Web.WebView2.Core.dll',
                'Microsoft.Web.WebView2.WinForms.dll',
                'QRCoder.dll',
                'WebView2Loader.dll',
                'QRCoder.LICENSE.txt',
                'WebView2.LICENSE.txt'
            )
            foreach ($file in $files) {
                Copy-Item -LiteralPath (Join-Path $dist $file) -Destination $stage -Force
            }
            if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
            Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force

            $out = Join-Path $distSingle $OutName
            if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Force }
            $singleArgs = @(
                '/nologo',
                '/target:winexe',
                '/platform:anycpu',
                '/optimize+',
                '/debug-',
                '/codepage:65001',
                "/out:$out"
            )
            if (Test-Path -LiteralPath $icon) { $singleArgs += "/win32icon:$icon" }
            $singleArgs += @(
                '/r:System.dll',
                '/r:System.Core.dll',
                '/r:System.Windows.Forms.dll',
                '/r:System.IO.Compression.dll',
                '/r:System.IO.Compression.FileSystem.dll',
                "/resource:$zip,PhoneInput.Payload.zip",
                $launcher
            )
            & $csc @singleArgs
            if ($LASTEXITCODE -ne 0) {
                throw "编译失败：$Label 单文件版（csc 退出码 $LASTEXITCODE）。"
            }
            Remove-Item -LiteralPath $stage -Recurse -Force
            Remove-Item -LiteralPath $zip -Force
            $exe = Get-Item -LiteralPath $out
            Write-Host ("构建成功：{0}单文件版 - {1} ({2:N0} 字节)" -f $Label, $exe.FullName, $exe.Length)
        }

        if ($Edition -eq 'Full' -or $Edition -eq 'All') {
            Build-SingleFileEdition -Label '完整版' -ExeName 'AirType.exe' -OutName ("AirType-v$version-Single.exe")
        }
        if ($Edition -eq 'Lite' -or $Edition -eq 'All') {
            Build-SingleFileEdition -Label '精简版' -ExeName 'AirType-Lite.exe' -OutName ("AirType-Lite-v$version-Single.exe")
        }
    }

    Write-Host ("输出目录：{0}" -f $dist)
}
finally {
    Pop-Location
}
