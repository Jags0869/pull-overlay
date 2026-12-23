# Maintainer only. Requires the existing Windows signing key.
$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'work\Pull.exe'
$version = ([version][Diagnostics.FileVersionInfo]::GetVersionInfo($exe).FileVersion).ToString(3)
$package = Join-Path $PSScriptRoot 'work\Pull.package'
Copy-Item (Join-Path $PSScriptRoot 'work\Payload.exe') $package -Force
$digest = (Get-FileHash $package -Algorithm SHA256).Hash
$cp = [Security.Cryptography.CspParameters]::new(24)
$cp.KeyContainerName = 'PullOverlay.ReleaseSigning.1'
$cp.Flags = [Security.Cryptography.CspProviderFlags]::UseExistingKey
$key = [Security.Cryptography.RSACryptoServiceProvider]::new($cp)
try {
    $public = (Get-Content (Join-Path $PSScriptRoot 'src\release-public.xml') -Raw).Trim()
    if ($key.ToXmlString($false) -cne $public) { throw 'Signing key mismatch' }
    $data = [Text.Encoding]::ASCII.GetBytes("PullOverlay/v1`n$version`n$digest")
    $sig = [Convert]::ToBase64String($key.SignData($data, 'SHA256'))
    [IO.File]::WriteAllText((Join-Path $PSScriptRoot 'work\Pull.update'), "$version`n$digest`n$sig`n", [Text.Encoding]::ASCII)
} finally { $key.Dispose() }
