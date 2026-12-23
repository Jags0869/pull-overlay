param([switch]$Live)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /r:System.Net.Http.dll /resource:src\release-public.xml,release-public.xml /out:work\Check.exe src\Check.cs src\Updates.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    if ($Live) { & .\work\Check.exe --live } else { & .\work\Check.exe }
    if ($LASTEXITCODE) { throw 'Updater test failed' }
} finally { Pop-Location }
