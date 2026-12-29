$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $mode = 'full'
    if ($args -contains '-Quick' -and (Test-Path ..\..\dist\native\jiujiu.bin)) {
        $bin = [IO.BinaryReader]::new([IO.File]::OpenRead((Resolve-Path ..\..\dist\native\jiujiu.bin)))
        try {
            if ($bin.BaseStream.Length -gt 68) {
                $bin.BaseStream.Position = 64
                if ($bin.ReadInt32() -eq 3) { $mode = 'quick' }
            }
        } finally { $bin.Dispose() }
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