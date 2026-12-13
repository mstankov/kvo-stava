#requires -Version 7.0
param(
    [Parameter(Mandatory = $true)]
    [string] $Executable,
    [string] $OutputPath,
    [ValidateRange(9, 600)]
    [int] $Seconds = 20,
    [ValidateRange(1, 10)]
    [int] $Repeat = 1,
    # Optional decimal MB gate for a release run. Check the process lifetime, including startup.
    [ValidateRange(0, 100000)]
    [int] $MaxResidentMB = 0,
    [ValidateSet('hidden', 'dashboard', 'thin', 'compact', 'gaming', 'work', 'logging', 'navigation', 'combined')]
    [string[]] $Scenarios = @('hidden', 'dashboard', 'thin', 'compact', 'gaming', 'work', 'logging')
)

$ErrorActionPreference = 'Stop'
$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$results = [System.Collections.Generic.List[object]]::new()
$runFolder = Join-Path ([System.IO.Path]::GetTempPath()) ('KvoBench-' + [guid]::NewGuid().ToString('N'))
[void] [System.IO.Directory]::CreateDirectory($runFolder)

for ($run = 1; $run -le $Repeat; $run++) {
    foreach ($entry in $Scenarios) {
        $scenario = $entry.ToLowerInvariant()
        $resultPath = Join-Path $runFolder "$run-$scenario.json"
        $launch = [System.Diagnostics.ProcessStartInfo]::new($executablePath)
        $launch.UseShellExecute = $false
        $launch.CreateNoWindow = $true
        $launch.ArgumentList.Add('/test')
        $launch.ArgumentList.Add('/benchmark')
        $launch.Environment['KVO_BENCH_SCENARIO'] = $scenario
        $launch.Environment['KVO_BENCH_SECONDS'] = $Seconds.ToString([cultureinfo]::InvariantCulture)
        $launch.Environment['KVO_BENCH_RESULT'] = $resultPath
        $process = [System.Diagnostics.Process]::Start($launch)
        try {
            if (-not $process.WaitForExit(($Seconds + 40) * 1000)) {
                $process.Kill()
                throw "Benchmark timed out for $scenario."
            }
            if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $resultPath)) {
                throw "Benchmark failed for $scenario. Check Error.log next to the executable."
            }
            $sample = Get-Content -LiteralPath $resultPath -Raw | ConvertFrom-Json
            $sample | Add-Member -NotePropertyName Run -NotePropertyValue $run
            $results.Add($sample)
            Write-Host ('{0,-10} {1,6:N2}% CPU  {2,6:N1} MiB working  {3,6:N1} MiB private  {4,6:N1} ms update P95' -f
                $scenario, $sample.CpuPercent, $sample.EndWorkingMiB, $sample.EndPrivateMiB, $sample.UiUpdateP95Milliseconds)
        } finally {
            $process.Dispose()
        }
    }
}

$json = ConvertTo-Json -InputObject $results.ToArray() -Depth 4
if ($OutputPath) {
    Set-Content -LiteralPath $OutputPath -Value $json -Encoding utf8
}
Write-Output $json
if ($MaxResidentMB -gt 0) {
    $failures = $results | Where-Object { $_.LifetimePeakWorkingMiB * 1MB -ge $MaxResidentMB * 1000000.0 }
    if ($failures) { throw "Resident memory reached or exceeded $MaxResidentMB MB in $($failures.Scenario -join ', ')" }
}
