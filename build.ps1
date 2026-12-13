# ZoneSync build — با csc.exe فریم‌ورک (dotnet SDK روی سیستم نیست)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$files = @("$root\AssemblyInfo.cs","$root\Core.cs","$root\WindowsTime.cs","$root\WindowsRegion.cs","$root\VpnDetector.cs","$root\Blacklist.cs","$root\BlacklistWarningForm.cs","$root\BlacklistManageForm.cs","$root\MainForm.cs","$root\Program.cs")
$refs = @('/r:System.dll','/r:System.Core.dll','/r:System.Xml.dll','/r:System.Runtime.Serialization.dll','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
$outArg = '/out:"' + $root + '\ZoneSync.exe"'
$args = @('/nologo','/target:winexe','/optimize',$outArg) + $refs + $files
& $csc $args
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
Write-Host "OK: $root\ZoneSync.exe"
