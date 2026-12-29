$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..\..\dist\native')
try {
    # Keep the portable pair below a tenth of the former 515,118,080 bytes.
    $bytes = (Get-Item .\JiuJiu.exe, .\JiuJiu.Settings.exe | Measure-Object Length -Sum).Sum
    if ($bytes -gt 51511808) { throw "Portable app too large ($bytes bytes)" }
    Write-Output "PASS portable size ($bytes bytes)"
    & .\JiuJiu.Settings.exe --test @args | Out-Host
    Get-Content -Encoding UTF8 tests.txt
    if ($LASTEXITCODE -ne 0 -or (Get-Content tests.txt -Tail 1) -ne 'OK') {
        throw 'Photo editor tests failed'
    }
    & .\JiuJiu.exe --self-test | Out-Host
    Get-Content -Encoding UTF8 native-tests.txt
    if ($LASTEXITCODE -ne 0 -or (Get-Content native-tests.txt -Tail 1) -ne 'OK') {
        throw 'Native action tests failed'
    }
    Get-Content benchmark.txt
} finally {
    Pop-Location
}
