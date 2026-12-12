# Run in PowerShell 7 on a Windows desktop.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Join-Path $PSScriptRoot '..')
dotnet tool restore
dotnet restore src
dotnet csharpier check src
dotnet format style src --no-restore --verify-no-changes --diagnostics IDE0005 --severity info
dotnet format analyzers src --no-restore --verify-no-changes --severity warn
dotnet build src --configuration Release --no-restore -warnaserror
$folder = (Resolve-Path 'src/bin/Release/net10.0-windows/win-x64').Path
$report = Join-Path $folder 'test-result.log'
if (Test-Path $report) { Remove-Item -LiteralPath $report }
$process = Start-Process (Join-Path $folder 'KvoStava.exe') -ArgumentList /test -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(90000)) { throw 'UI checks timed out' }
if ($process.ExitCode -ne 0) {
    Get-Content (Join-Path $folder 'Error.log') -ErrorAction SilentlyContinue
    throw 'Application checks failed'
}
$checks = Get-Content (Join-Path (Get-Content $report) 'Test-result.txt')
if ($checks -notmatch '^\d+ checks passed$') { throw 'Missing test results' }
Write-Output $checks

# Reject accidentally committed machine data, binary build products and credentials.
$tracked = git ls-files
foreach ($file in $tracked) {
    if ($file -match '(^|/)(bin|obj|artifacts)/|\.(exe|pdb|dll|log|zip|csv|txt|pfx|pem|key)$') {
        throw "Unexpected release or data file in source tree $file"
    }
    if ($file -match '\.(ico|png)$') { continue }
    if (Select-String -LiteralPath $file -Pattern '[a-z]:[\\/]Users[\\/]|gh[pousr]_[a-z0-9]{30,}|github_pat_[a-z0-9_]{40,}|BEGIN [A-Z ]*PRIVATE KEY-----' -Quiet) {
        throw "Review local data in $file"
    }
}
