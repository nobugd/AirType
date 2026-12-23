#requires -version 5.1
<#
轻打（PhoneInput）构建脚本

环境要求：
  - Windows（x64）
  - .NET Framework 4.8（使用系统自带 csc.exe 编译，无需 dotnet SDK / MSVC）
  - 运行需已安装 Microsoft Edge WebView2 Runtime（Windows 11 通常自带）

输入：
  - src\PhoneInput\*.cs                C# 源码（含桌面 WebView2 界面与手机页面的内嵌资源）
  - src\PhoneInput\web\*               桌面端 WebView2 界面（index.html / app.css / app.js）
  - src\PhoneInput\mobile\*            手机端输入页面（index.html / app.css / app.js）
  - src\PhoneInput\app.manifest        应用清单（DPI 感知等）
  - assets\app.ico                     程序与托盘图标
  - QRCoder.dll / QRCoder.LICENSE.txt  二维码生成库及许可
  - lib\WebView2\*                     手动引入的 WebView2 托管程序集、x64 Loader 与许可

输出：
  - dist\PhoneInput.exe                应用主程序
  - dist\*.dll                         运行所需依赖（QRCoder、WebView2）
  - dist\*.txt                         第三方许可文件

用法（在项目根目录执行）：
  powershell -ExecutionPolicy Bypass -File .\build.ps1

注意：构建前请先退出正在运行的轻打（托盘 / 悬浮球右键“退出轻打”），
      否则 dist 下的文件被占用会导致复制或覆盖失败。
#>
[CmdletBinding()]
param()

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

    $out = Join-Path $dist 'PhoneInput.exe'
    if (Test-Path -LiteralPath $out) {
        Remove-Item -LiteralPath $out -Force
    }

    $icon = Join-Path $root 'assets\app.ico'
    $manifest = Join-Path $sourceDir 'app.manifest'
    $sources = Get-ChildItem -LiteralPath $sourceDir -Recurse -Filter '*.cs' |
        Sort-Object FullName |
        ForEach-Object { $_.FullName }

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
    if (Test-Path -LiteralPath $icon) {
        $cscArgs += "/win32icon:$icon"
    }

    $cscArgs += @(
        '/r:System.dll',
        '/r:System.Core.dll',
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        "/r:$(Join-Path $root 'QRCoder.dll')",
        "/r:$(Join-Path $webViewDir 'Microsoft.Web.WebView2.Core.dll')",
        "/r:$(Join-Path $webViewDir 'Microsoft.Web.WebView2.WinForms.dll')",
        "/resource:$(Join-Path $sourceDir 'corners.js'),PhoneInput.corners.js",
        "/resource:$(Join-Path $mobileDir 'index.html'),PhoneInput.mobile.index.html",
        "/resource:$(Join-Path $mobileDir 'app.css'),PhoneInput.mobile.app.css",
        "/resource:$(Join-Path $mobileDir 'app.js'),PhoneInput.mobile.app.js",
        "/resource:$(Join-Path $sourceDir 'web\index.html'),PhoneInput.web.index.html",
        "/resource:$(Join-Path $sourceDir 'web\app.css'),PhoneInput.web.app.css",
        "/resource:$(Join-Path $sourceDir 'web\app.js'),PhoneInput.web.app.js"
    )
    $cscArgs += $sources

    & $csc @cscArgs
    if ($LASTEXITCODE -ne 0) {
        throw "编译失败（csc 退出码 $LASTEXITCODE）。"
    }

    $exe = Get-Item -LiteralPath $out
    Write-Host ("构建成功：{0} ({1:N0} 字节)" -f $exe.FullName, $exe.Length)
    Write-Host ("输出目录：{0}" -f $dist)
}
finally {
    Pop-Location
}
