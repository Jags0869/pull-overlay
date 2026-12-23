$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force work | Out-Null
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $metadata = "$env:WINDIR\System32\WinMetadata"
    $resources = @(
        '/resource:assets\Pull.ico,Pull.ico'
        '/resource:assets\VT323-Regular.ttf,VT323.ttf'
        '/resource:assets\OFL.txt,OFL.txt'
        '/resource:assets\words.txt,words.txt'
        '/resource:assets\FrequencyWords.txt,Attribution.txt'
    )
    $refs = @('System.Security','System.Net.Http','System.Web.Extensions',
              'System.Runtime','System.Runtime.WindowsRuntime',
              'System.Runtime.InteropServices.WindowsRuntime') | ForEach-Object {"/r:$_.dll"}
    $win = 'Foundation','Media','Graphics','Storage','Globalization' |
        ForEach-Object {"/r:$metadata\Windows.$_.winmd"}
    & $compiler /nologo /target:winexe /win32icon:assets\Pull.ico /out:work\Payload.exe /resource:src\release-public.xml,release-public.xml $resources $refs $win src\Pull.cs src\History.cs src\Community.cs src\AutoShare.cs src\Stats.cs src\ResultBook.cs src\Board.cs src\Updates.cs src\ResultsTests.cs
    if ($LASTEXITCODE) { throw 'Overlay compilation failed' }
    $exe = Join-Path $PSScriptRoot 'work\Payload.exe'
    $p = Start-Process -FilePath $exe -WorkingDirectory $PSScriptRoot -ArgumentList '--test' -PassThru -WindowStyle Hidden
    if (!$p.WaitForExit(20000) -or $p.ExitCode -ne 0) { throw 'Overlay self-test failed' }
    & $compiler /nologo /target:winexe /win32icon:assets\Pull.ico /r:System.Security.dll /resource:work\Payload.exe,base.exe /r:System.Net.Http.dll /resource:src\release-public.xml,release-public.xml /out:work\Pull.exe src\Launcher.cs src\Updates.cs
    if ($LASTEXITCODE) { throw 'Launcher compilation failed' }
    Write-Output 'Built work\Pull.exe'
} finally {
    Pop-Location
}
