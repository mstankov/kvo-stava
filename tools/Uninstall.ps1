[CmdletBinding()]
param([Parameter(DontShow)][string] $FixtureRoot)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'InstallSupport.ps1')
$paths = Get-KvoInstallPaths $FixtureRoot
$tag = '.KvoStava-' + [guid]::NewGuid().ToString('N')
$backup = Join-Path $paths.Programs "$tag-backup"
$oldLink = Join-Path $paths.Menu "$tag-old.lnk"
$movedInstall = $false
$movedLink = $false
$removedStartup = $false
$committed = $false
$registry = $null
$originalDirectory = [IO.Directory]::GetCurrentDirectory()
$mutex = Enter-KvoInstall $paths
try {
    if (!(Test-Path -LiteralPath $paths.Install)) {
        Write-Output 'There is no managed KVO STAVA installation in this profile.'
        return
    }
    Assert-KvoOwnedInstall $paths
    $shell = New-Object -ComObject WScript.Shell
    Assert-KvoOwnedLink $paths $shell
    Assert-KvoCanChange $paths.Exe $paths
    if (!$paths.Fixture) {
        $registry = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($KvoRunKey, $true)
        if ($registry) {
            $startup = $registry.GetValue('KvoStava', $null, 'DoNotExpandEnvironmentNames')
        }
    }

    [IO.Directory]::SetCurrentDirectory($paths.Programs)
    [IO.Directory]::Move($paths.Install, $backup)
    $movedInstall = $true
    if (Test-Path -LiteralPath $paths.Link) {
        [IO.File]::Move($paths.Link, $oldLink)
        $movedLink = $true
    }
    if ($registry -and $startup -ieq ('"' + $paths.Exe + '" /startup')) {
        $kind = $registry.GetValueKind('KvoStava')
        $registry.DeleteValue('KvoStava')
        $removedStartup = $true
    }
    $committed = $true
    Write-Output "Removed KVO STAVA. Local settings and recovery data remain at $($paths.Data)."
} catch {
    $failure = $_
    try {
        if ($movedInstall) { [IO.Directory]::Move($backup, $paths.Install) }
        if ($movedLink) { [IO.File]::Move($oldLink, $paths.Link) }
        if ($removedStartup) { $registry.SetValue('KvoStava', $startup, $kind) }
    } catch {
        throw "Removal failed and rollback could not finish. Previous files may remain at $backup or $oldLink. $($failure.Exception.Message) $($_.Exception.Message)"
    }
    throw $failure
} finally {
    try {
        if ($committed) {
            Remove-KvoTemporary $backup $paths.Programs
            Remove-KvoTemporary $oldLink $paths.Menu
        }
    } finally {
        if ([IO.Directory]::Exists($originalDirectory)) {
            [IO.Directory]::SetCurrentDirectory($originalDirectory)
        }
        if ($registry) { $registry.Dispose() }
        $mutex.ReleaseMutex()
        $mutex.Dispose()
    }
}
