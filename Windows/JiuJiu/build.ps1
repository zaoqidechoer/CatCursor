$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force ..\..\dist | Out-Null
if ($args -notcontains '-Quick' -or !(Test-Path ..\..\dist\jiujiu.bin)) {
    if (!(Test-Path ..\native\node_modules\@napi-rs\canvas)) {
        npm.cmd ci --prefix ..\native --ignore-scripts --no-fund --no-audit
        if ($LASTEXITCODE) { throw 'npm failed' }
    }
    node bake.cjs
    if ($LASTEXITCODE) { throw 'Baking failed' }
}
$refs = @("/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll","/r:System.Xaml.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll")
& "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /platform:x64 /win32icon:..\..\Assets\AppIcon.ico /resource:..\..\dist\jiujiu.bin,atlas @refs /target:winexe /out:..\..\dist\JiuJiu.exe /resource:Editor.xaml,editor *.cs
if ($LASTEXITCODE) {throw 'Compilation failed'}
} finally {
    Pop-Location
}