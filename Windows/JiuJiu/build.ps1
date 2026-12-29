$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $mode = 'full'
    if ($args -contains '-Quick' -and (Test-Path ..\..\dist\native\motion.bin) -and
        (Test-Path ..\..\dist\native\yarn.bin) -and (Test-Path ..\..\dist\native\clips.h)) {
        $mode = 'quick'
    }
    & ..\native\build.cmd $mode photo
    if ($LASTEXITCODE) { throw 'CatCursor native build failed' }
    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $refs = @("/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll","/r:System.Xaml.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll")
    & "$fx\csc.exe" /nologo /optimize+ /codepage:65001 /platform:x64 /win32icon:..\..\Assets\AppIcon.ico @refs /target:winexe /out:..\..\dist\native\JiuJiu.Settings.exe /resource:Editor.xaml,editor Coat.cs CatBook.cs Options.cs Studio.cs Checks.cs
    if ($LASTEXITCODE) {throw 'Compilation failed'}
} finally {
    Pop-Location
}
