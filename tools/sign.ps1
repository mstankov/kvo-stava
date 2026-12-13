[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Executable,
    [Parameter(Mandatory)][string] $PfxBase64,
    [Parameter(Mandatory)][string] $PfxPassword,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{40}$')][string] $Thumbprint,
    [string] $TimestampUrl
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$Executable = (Resolve-Path -LiteralPath $Executable).Path
if ([IO.Path]::GetFileName($Executable) -ine 'KvoStava.exe') { throw 'Expected KvoStava.exe.' }
if (!$TimestampUrl) { $TimestampUrl = 'http://timestamp.digicert.com' }
$uri = [uri] $TimestampUrl
if (!$uri.IsAbsoluteUri -or $uri.Scheme -notin 'http', 'https') {
    throw 'Set an HTTP or HTTPS RFC 3161 timestamp service.'
}
$sdkBin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
$signTool = Get-ChildItem -LiteralPath $sdkBin -Directory |
    Where-Object Name -Match '^\d+\.\d+\.\d+\.\d+$' |
    Sort-Object { [version] $_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'x64/signtool.exe' } |
    Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
    Select-Object -First 1
if (!$signTool) { throw 'Install Windows SDK SignTool for an x64 build.' }

$store = 'Cert:\CurrentUser\My'
$known = @(Get-ChildItem -Path $store | Select-Object -ExpandProperty Thumbprint)
$temporary = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N') + '.pfx')
$imported = @()
try {
    [IO.File]::WriteAllBytes($temporary, [Convert]::FromBase64String($PfxBase64))
    $password = ConvertTo-SecureString $PfxPassword -AsPlainText -Force
    $imported = @(Import-PfxCertificate -FilePath $temporary -CertStoreLocation $store -Password $password)
    if (!($imported | Where-Object { $_.Thumbprint -ieq $Thumbprint -and $_.HasPrivateKey })) {
        throw 'The PFX does not contain the expected code-signing key.'
    }
    & $signTool sign /sha1 $Thumbprint /s My /fd SHA256 /tr $TimestampUrl /td SHA256 $Executable | Out-Host
    & $signTool verify /pa /all /tw $Executable | Out-Host
    $signature = Get-AuthenticodeSignature -FilePath $Executable
    if ($signature.Status -ne 'Valid' -or
        $signature.SignerCertificate.Thumbprint -ine $Thumbprint -or
        !$signature.TimeStamperCertificate) {
        throw 'The signed executable failed publisher or timestamp verification.'
    }
} finally {
    try {
        Remove-Item -LiteralPath $temporary -ErrorAction SilentlyContinue
    } finally {
        foreach ($cert in $imported | Where-Object Thumbprint -NotIn $known) {
            $path = Join-Path $store $cert.Thumbprint
            if (Test-Path -LiteralPath $path) {
                if ($cert.HasPrivateKey) { Remove-Item -LiteralPath $path -DeleteKey }
                else { Remove-Item -LiteralPath $path }
            }
        }
        if ($password) { $password.Dispose() }
    }
}
