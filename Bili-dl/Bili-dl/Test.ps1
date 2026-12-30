$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'bin\Release'
$framework = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'WPF'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
$compiler = Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$client = Join-Path $bin 'Bili-dl.exe'
$tests = Join-Path $bin 'BiliDlTests.exe'
& $compiler /nologo /codepage:65001 "/out:$tests" "/reference:$client" "/reference:$framework\PresentationFramework.dll" "/reference:$framework\PresentationCore.dll" "/reference:$framework\WindowsBase.dll" (Join-Path $PSScriptRoot 'BiliDlTests.cs')
if ($LASTEXITCODE) { throw 'Test compilation failed' }
$dir = Join-Path $PSScriptRoot ('obj\test ' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $dir | Out-Null
$ffmpeg = Join-Path $bin 'ffmpeg.exe'
if (Test-Path $ffmpeg) {
    & $ffmpeg -v error -f lavfi -i 'color=blue:s=160x90:d=1' -c:v libx264 (Join-Path $dir 'video.mp4')
    if ($LASTEXITCODE) { throw 'Test video generation failed' }
    & $ffmpeg -v error -f lavfi -i 'anullsrc=r=44100:cl=stereo' -t 1 -c:a aac (Join-Path $dir 'audio.m4a')
    if ($LASTEXITCODE) { throw 'Test audio generation failed' }
}
& $tests $dir
if ($LASTEXITCODE) { throw 'Tests failed' }
if (Test-Path $ffmpeg) {
    & $ffmpeg -v error -xerror -i (Join-Path $dir 'merged.mp4') -map 0:v:0 -map 0:a:0 -f null -
    if ($LASTEXITCODE) { throw 'Merged file verification failed' }
    Write-Output 'PASS decoded video and audio'
} else { Write-Output 'SKIP FFmpeg not present in bin\Release' }
