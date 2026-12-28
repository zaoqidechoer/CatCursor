$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..\..\dist')
try {
    & .\JiuJiu.exe --test @args | Out-Host
    Get-Content -Encoding UTF8 tests.txt
    if ($LASTEXITCODE -ne 0 -or (Get-Content tests.txt -Tail 1) -ne 'OK') {
        throw 'JiuJiu tests failed'
    }
} finally {
    Pop-Location
}