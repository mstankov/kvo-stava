[CmdletBinding()]
param([Parameter(DontShow)][string] $FixtureRoot)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'InstallSupport.ps1')
$paths = Get-KvoInstallPaths $FixtureRoot
$tag = '.KvoStava-' + [guid]::NewGuid().ToString('N')
$stage = Join-Path $paths.Programs "$tag-stage"
$backup = Join-Path $paths.Programs "$tag-backup"
$newLink = Join-Path $paths.Menu "$tag-new.lnk"
$oldLink = Join-Path $paths.Menu "$tag-old.lnk"
$sourceExe = Join-Path $PSScriptRoot 'KvoStava.exe'
$hadInstall = $false
$hadLink = $false
$changedInstall = $false
$changedLink = $false
$committed = $false
$mutex = Enter-KvoInstall $paths
try {
    Assert-KvoOwnedInstall $paths
    if ([IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\', '/') -ieq $paths.Install) {
        throw 'Run Install.ps1 from a separately extracted release package.'
    }
    if (!(Test-Path -LiteralPath $sourceExe -PathType Leaf)) {
        throw 'Extract the full offline package first. Missing KvoStava.exe.'
    }
    Assert-KvoCanChange $sourceExe $paths
    $shell = New-Object -ComObject WScript.Shell
    Assert-KvoOwnedLink $paths $shell
    Copy-KvoPayload $PSScriptRoot $stage
    [void][IO.Directory]::CreateDirectory($paths.Menu)
    $shortcut = $shell.CreateShortcut($newLink)
    $shortcut.TargetPath = $paths.Exe
    $shortcut.WorkingDirectory = $paths.Install
    $shortcut.IconLocation = "$($paths.Exe),0"
    $shortcut.Description = 'KVO STAVA'
    $shortcut.Save()
    Assert-KvoCanChange (Join-Path $stage 'KvoStava.exe') $paths

    if (Test-Path -LiteralPath $paths.Install) {
        [IO.Directory]::Move($paths.Install, $backup)
        $hadInstall = $true
    }
    [IO.Directory]::Move($stage, $paths.Install)
    $changedInstall = $true
    if (Test-Path -LiteralPath $paths.Link) {
        [IO.File]::Move($paths.Link, $oldLink)
        $hadLink = $true
    }
    [IO.File]::Move($newLink, $paths.Link)
    $changedLink = $true
    $committed = $true
    Write-Output "Installed KVO STAVA at $($paths.Install). Open it from the Start menu."
} catch {
    $failure = $_
    try {
        if ($changedLink) { [IO.File]::Move($paths.Link, $newLink) }
        if ($hadLink) { [IO.File]::Move($oldLink, $paths.Link) }
        if ($changedInstall) { [IO.Directory]::Move($paths.Install, $stage) }
        if ($hadInstall) { [IO.Directory]::Move($backup, $paths.Install) }
    } catch {
        throw "Installation failed and rollback could not finish. Previous files may remain at $backup or $oldLink. $($failure.Exception.Message) $($_.Exception.Message)"
    }
    throw $failure
} finally {
    try {
        Remove-KvoTemporary $stage $paths.Programs
        Remove-KvoTemporary $newLink $paths.Menu
        if ($committed) {
            Remove-KvoTemporary $backup $paths.Programs
            Remove-KvoTemporary $oldLink $paths.Menu
        }
    } finally {
        $mutex.ReleaseMutex()
        $mutex.Dispose()
    }
}
