param([string]$Output='SpinDesk.exe')
if(![IO.Path]::IsPathRooted($Output)){$Output=Join-Path (Split-Path -Parent $PSScriptRoot) $Output}
Set-Location -LiteralPath $PSScriptRoot
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$metadata = "${env:ProgramFiles(x86)}\Windows Kits\10\UnionMetadata\10.0.26100.0\Windows.winmd"
& "$fx\csc.exe" /nologo /target:winexe "/out:$Output" "/r:$metadata" "/r:$fx\System.Runtime.WindowsRuntime.dll" "/r:$fx\System.Runtime.dll" /main:SpinDesk SpinDesk.cs RobTable.cs Analytics.cs Dashboard.cs Million.cs Theme.cs Competition.cs Hud.cs
exit $LASTEXITCODE
