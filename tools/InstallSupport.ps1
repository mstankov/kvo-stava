# Shared by the offline installer, uninstaller and package builder.
$KvoPayloadPattern = '^(?:[^\\/]+\.dll|createdump\.exe|WhatNow\.(?:deps\.json|runtimeconfig\.json|exe)|LICENSE|(?:NOTICE|README)\.md|Microsoft\..*-(?:LICENSE|THIRD-PARTY-NOTICES)(?:\.txt)?|(?:Install|Uninstall|InstallSupport)\.ps1)$'
$KvoMarker = 'WHAT NOW per-user installation'
$KvoRunKey = 'Software\Microsoft\Windows\CurrentVersion\Run'

function Get-KvoInstallPaths([string] $FixtureRoot) {
    if ($FixtureRoot) {
        $profile = [IO.Path]::GetFullPath($FixtureRoot)
        $menu = Join-Path $profile 'StartMenu'
        $mutexName = 'Local\KvoStavaInstallFixture'
    } else {
        $profile = [Environment]::GetFolderPath('LocalApplicationData')
        $menu = [Environment]::GetFolderPath('Programs')
        $mutexName = 'Local\KvoStavaDisplay1'
    }
    if (!$profile -or !$menu) { throw 'Windows did not provide the per-user folders.' }
    $programs = Join-Path $profile 'Programs'
    $install = Join-Path $programs 'WhatNow'
    return @{
        Programs = $programs
        Install = $install
        Exe = Join-Path $install 'WhatNow.exe'
        Data = Join-Path $profile 'KvoStava'
        Menu = $menu
        Link = Join-Path $menu 'WHAT NOW.lnk'
        MutexName = $mutexName
        Fixture = [bool]$FixtureRoot
    }
}

function Enter-KvoInstall([hashtable] $Paths) {
    $created = $false
    $mutex = [Threading.Mutex]::new($true, $Paths.MutexName, [ref]$created)
    if (!$created) {
        $mutex.Dispose()
        throw 'Close WHAT NOW in the notification area and wait for any active session to finish.'
    }
    return $mutex
}

function Assert-KvoCanChange([string] $Executable, [hashtable] $Paths) {
    if (!$Paths.Fixture) {
        $session = [Diagnostics.Process]::GetCurrentProcess()
        try {
            if (Get-Process -Name KvoStava,WhatNow -ErrorAction SilentlyContinue |
                    Where-Object SessionId -eq $session.SessionId) {
                throw 'Close WHAT NOW in the notification area first.'
            }
        } finally {
            $session.Dispose()
        }
    }
    if (Test-Path -LiteralPath (Join-Path $Paths.Data 'Pending.txt')) {
        throw 'Finish the pending game session in WHAT NOW before changing the installation.'
    }
    $quotedRoot = '"' + $Paths.Data + '"'
    $guard = Start-Process -FilePath $Executable -ArgumentList '/check-install', $quotedRoot -WindowStyle Hidden -PassThru
    try {
        if (!$guard.WaitForExit(20000)) { throw 'The check for running games timed out.' }
        switch ($guard.ExitCode) {
            0 { return }
            2 { throw 'A game in the library is running. Close it before changing the installation.' }
            3 { throw 'Finish the pending game session in WHAT NOW before changing the installation.' }
            default { throw 'Could not verify that WHAT NOW and its games are ready for installation changes.' }
        }
    } finally {
        $guard.Dispose()
    }
}

function Assert-KvoOwnedInstall([hashtable] $Paths, [string] $ExpectedMarker = $KvoMarker) {
    $directory = Get-Item -LiteralPath $Paths.Install -ErrorAction SilentlyContinue
    if (!$directory) { return }
    $marker = Join-Path $Paths.Install '.kvo-install'
    if (!$directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        !(Test-Path -LiteralPath $marker -PathType Leaf) -or
        [IO.File]::ReadAllText($marker) -cne $ExpectedMarker) {
        throw "The folder is outside this installer's management. Move it before continuing. $($Paths.Install)"
    }
}

function Assert-KvoOwnedLink([hashtable] $Paths, $Shell) {
    $link = Get-Item -LiteralPath $Paths.Link -ErrorAction SilentlyContinue
    if (!$link) { return }
    if ($link.PSIsContainer -or ($link.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $Shell.CreateShortcut($Paths.Link).TargetPath -ine $Paths.Exe) {
        throw "An existing Start menu item uses this name. Move it before continuing. $($Paths.Link)"
    }
}

function Copy-KvoPayload([string] $Source, [string] $Destination) {
    foreach ($required in 'WhatNow.exe', 'WhatNow.deps.json', 'WhatNow.runtimeconfig.json',
            'coreclr.dll', 'hostfxr.dll', 'LICENSE', 'Install.ps1', 'Uninstall.ps1', 'InstallSupport.ps1') {
        if (!(Test-Path -LiteralPath (Join-Path $Source $required) -PathType Leaf)) {
            throw "Extract the full offline package first. Missing $required."
        }
    }
    $prefix = [IO.Path]::GetFullPath($Source).TrimEnd('\', '/') + '\'
    [void][IO.Directory]::CreateDirectory($Destination)
    foreach ($item in Get-ChildItem -LiteralPath $Source -Recurse -File) {
        if ($item.Name -notmatch $KvoPayloadPattern) { continue }
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "The package contains a linked file. Extract a fresh copy. $($item.Name)"
        }
        $relative = $item.FullName.Substring($prefix.Length)
        $target = Join-Path $Destination $relative
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($item.FullName, $target)
    }
    [IO.File]::WriteAllText((Join-Path $Destination '.kvo-install'), $KvoMarker)
}

function Remove-KvoTemporary([string] $Path, [string] $Parent) {
    if (!(Test-Path -LiteralPath $Path)) { return }
    # Temporary paths are generated by the installer and must stay direct children of their intended parent.
    $full = [IO.Path]::GetFullPath($Path)
    if ([IO.Path]::GetDirectoryName($full) -ine [IO.Path]::GetFullPath($Parent).TrimEnd('\', '/') -or
        [IO.Path]::GetFileName($full) -notmatch '^\.KvoStava-[0-9a-f]{32}-(?:stage|backup|old|new)(?:\.lnk)?$') {
        throw "Unexpected temporary installation path. $full"
    }
    try {
        Remove-Item -LiteralPath $full -Recurse -Force -ErrorAction Stop
    } catch {
        Write-Warning "Could not remove temporary installation files at $full. $($_.Exception.Message)"
    }
}
