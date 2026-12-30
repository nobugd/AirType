param([switch]$Serve)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src/PhoneInput'
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$exe = Join-Path ([IO.Path]::GetTempPath()) ('AirTypeTest-' + [guid]::NewGuid() + '.exe')
try {
    $files = @('TextInjector.cs','NativeEdit.cs','LiveSyncSession.cs','LocalHttpServer.cs','MobileAssets.cs','RemoteInput.cs','RemoteClipboard.cs') | ForEach-Object { Join-Path $src $_ }
    $resources = @('index.html','app.js','app.css') | ForEach-Object { "/resource:$src\mobile\$_,PhoneInput.mobile.$_" }
    & $csc /nologo /optimize+ /codepage:65001 /warnaserror+ /r:System.Windows.Forms.dll "/out:$exe" @files @resources "/resource:$src\corners.js,PhoneInput.corners.js" "$PSScriptRoot\InputTests.cs"
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    if ($Serve) { & $exe serve } else { & $exe }
    if ($LASTEXITCODE -ne 0) { throw 'Input tests failed' }
    if (-not $Serve) {
        $wpf = Join-Path (Split-Path -Parent $csc) 'WPF'
        & $csc /nologo /optimize+ /codepage:65001 /warnaserror+ /r:System.Windows.Forms.dll /r:System.Drawing.dll `
            "/r:$wpf\UIAutomationClient.dll" "/r:$wpf\UIAutomationTypes.dll" "/out:$exe" `
            "$src\InputFocusProbe.cs" "$src\NativeMethods.cs" "$src\RemoteInput.cs" "$PSScriptRoot\FocusTests.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Focus test compilation failed' }
        & $exe
        if ($LASTEXITCODE -ne 0) { throw 'Focus tests failed' }
        & $csc /nologo /optimize+ /codepage:65001 /warnaserror+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" "$src\Theme.cs" "$src\PairingPreview.cs" "$PSScriptRoot\PreviewTests.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Preview test compilation failed' }
        & $exe
        if ($LASTEXITCODE -ne 0) { throw 'Preview tests failed' }
        & $csc /nologo /optimize+ /codepage:65001 /warnaserror+ /r:System.Windows.Forms.dll /r:System.Drawing.dll "/out:$exe" "$src\EdgeReach.cs" "$PSScriptRoot\EdgeReachTests.cs"
        if ($LASTEXITCODE -ne 0) { throw 'Edge animation test compilation failed' }
        & $exe
        if ($LASTEXITCODE -ne 0) { throw 'Edge animation tests failed' }
    }
} finally {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
}
