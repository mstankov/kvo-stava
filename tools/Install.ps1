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
$sourceExe = Join-Path $PSScriptRoot 'WhatNow.exe'
$hadInstall = $false
$hadLink = $false
$changedInstall = $false
$changedLink = $false
$committed = $false
# Leave profile data and the shared instance mutex in place across the rebrand.
$previous = $paths
$migrating = $false
$registry = $null
$mutex = Enter-KvoInstall $paths
try {
    Assert-KvoOwnedInstall $paths
    $legacy = Join-Path $paths.Programs 'KvoStava'
    if (Test-Path -LiteralPath (Join-Path $legacy '.kvo-install')) {
        if (Test-Path -LiteralPath $paths.Install) { throw 'Both installation folders exist. Check the two installations before continuing.' }
        $previous = $paths.Clone()
        $previous.Install = $legacy
        $previous.Exe = Join-Path $legacy 'KvoStava.exe'
        $previous.Link = Join-Path $paths.Menu 'KVO STAVA.lnk'
        Assert-KvoOwnedInstall $previous 'KVO STAVA per-user installation'
        $migrating = $true
    }
    if ([IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\', '/') -iin @($paths.Install, $previous.Install)) {
        throw 'Run Install.ps1 from a separately extracted release package.'
    }
    if (!(Test-Path -LiteralPath $sourceExe -PathType Leaf)) {
        throw 'Extract the full offline package first. Missing WhatNow.exe.'
    }
    Assert-KvoCanChange $sourceExe $paths
    $shell = New-Object -ComObject WScript.Shell
    Assert-KvoOwnedLink $paths $shell
    if ($migrating) {
        Assert-KvoOwnedLink $previous $shell
        if (Test-Path -LiteralPath $paths.Link) { throw 'A WHAT NOW shortcut already exists. Move it before upgrading.' }
        if (!$paths.Fixture) {
            $registry = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey($KvoRunKey, $true)
        }
    }
    Copy-KvoPayload $PSScriptRoot $stage
    [void][IO.Directory]::CreateDirectory($paths.Menu)
    $shortcut = $shell.CreateShortcut($newLink)
    $shortcut.TargetPath = $paths.Exe
    $shortcut.WorkingDirectory = $paths.Install
    $shortcut.IconLocation = "$($paths.Exe),0"
    $shortcut.Description = 'WHAT NOW'
    $shortcut.Save()
    Assert-KvoCanChange (Join-Path $stage 'WhatNow.exe') $paths

    if (Test-Path -LiteralPath $previous.Install) {
        [IO.Directory]::Move($previous.Install, $backup)
        $hadInstall = $true
    }
    [IO.Directory]::Move($stage, $paths.Install)
    $changedInstall = $true
    if (Test-Path -LiteralPath $previous.Link) {
        [IO.File]::Move($previous.Link, $oldLink)
        $hadLink = $true
    }
    [IO.File]::Move($newLink, $paths.Link)
    $changedLink = $true
    if ($registry -and $registry.GetValue('KvoStava') -ieq ('"' + $previous.Exe + '" /startup')) {
        $registry.SetValue('KvoStava', '"' + $paths.Exe + '" /startup')
    }
    $committed = $true
    Write-Output "Installed WHAT NOW at $($paths.Install). Open it from the Start menu."
} catch {
    $failure = $_
    try {
        if ($changedLink) { [IO.File]::Move($paths.Link, $newLink) }
        if ($hadLink) { [IO.File]::Move($oldLink, $previous.Link) }
        if ($changedInstall) { [IO.Directory]::Move($paths.Install, $stage) }
        if ($hadInstall) { [IO.Directory]::Move($backup, $previous.Install) }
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
        if ($registry) { $registry.Dispose() }
        $mutex.ReleaseMutex()
        $mutex.Dispose()
    }
}
