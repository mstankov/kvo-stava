# Build into a fresh directory so an old publish cannot add files to the archive.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Join-Path $PSScriptRoot '..')
$destination = Join-Path $PWD ('artifacts/' + [guid]::NewGuid().ToString('N'))
$publish = Join-Path $destination 'KvoStava'
dotnet publish src -c Release -r win-x64 --self-contained true -o $publish -p:DebugType=None -p:DebugSymbols=false
$assets = Get-Content 'src/obj/project.assets.json' -Raw | ConvertFrom-Json -AsHashtable
foreach ($component in 'Microsoft.NETCore.App.Runtime.win-x64','Microsoft.WindowsDesktop.App.Runtime.win-x64') {
    $package = $assets.project.frameworks.Values.downloadDependencies | Where-Object name -eq $component | Select-Object -First 1
    $version = $package.version.Trim('[]').Split(',')[0]
    $directory = $assets.packageFolders.Keys | ForEach-Object {Join-Path $_ "$component/$version"} | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (!$directory) { throw "Missing $component license" }
    $licenses = Get-ChildItem -LiteralPath $directory -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)'
    if (!$licenses) { throw "Missing notices for $component" }
    foreach ($license in $licenses) {
        Copy-Item $license.FullName (Join-Path $publish "$component-$($license.Name)")
    }
}
foreach ($item in Get-ChildItem $publish -File -Recurse) {
    if ($item.Name -notmatch '(\.dll$|^createdump\.exe$|^KvoStava\.(deps\.json|runtimeconfig\.json|exe)$|^LICENSE$|^(NOTICE|README)\.md$|^Microsoft\..*-(LICENSE|THIRD-PARTY-NOTICES))') {
        throw "Review unexpected package file $($item.Name)"
    }
}
$archive = Join-Path $destination 'KvoStava-win-x64.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($publish, $archive, [IO.Compression.CompressionLevel]::Optimal, $true)
$hash = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  KvoStava-win-x64.zip" | Set-Content "$archive.sha256" -Encoding ascii
Write-Output $archive
