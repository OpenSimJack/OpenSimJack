# Copyright (c) 2026 Deivd Arantes
# SPDX-License-Identifier: GPL-3.0-only
# Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
Set-Location $PSScriptRoot
$ErrorActionPreference='Stop'
$ms="C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe"
& $ms OpenSimJack.sln /t:Rebuild /p:Configuration=Release /p:UseSharedCompilation=false /nr:false /v:minimal /nologo
if($LASTEXITCODE){exit 1}
./OpenSimJack.Tests/bin/Release/OpenSimJack.Tests.exe
if($LASTEXITCODE){exit 1}
Copy-Item OpenSimJack.Plugin/bin/Release/OpenSimJack.*.dll smoke -Force
Set-Location smoke
$c=Join-Path (Split-Path $ms) 'Roslyn\csc.exe'
& $c /nologo /out:SessionChecks.exe /r:OpenSimJack.SDK.dll SessionChecks.cs ..\OpenSimJack.Plugin\UsbSessionManager.cs ..\OpenSimJack.Plugin\UsbOperationManager.cs
if($LASTEXITCODE){exit 1}
./SessionChecks.exe
if($LASTEXITCODE){exit 1}
& ./Demo.ps1
if($LASTEXITCODE){exit 1}
& ./LogChecks.ps1
if($LASTEXITCODE){exit 1}
Set-Location $PSScriptRoot
& $ms OpenSimJack.sln /t:Rebuild /p:Configuration=Debug /p:UseSharedCompilation=false /nr:false /v:minimal /nologo
if($LASTEXITCODE){exit 1}
& $c /nologo /out:smoke\UpdateChecks.exe /r:System.Net.Http.dll /r:System.Web.Extensions.dll smoke\UpdateChecks.cs OpenSimJack.Plugin\UpdateFeed.cs
if($LASTEXITCODE){exit 1}
./smoke/UpdateChecks.exe
if($LASTEXITCODE){exit 1}
& $c /nologo /out:smoke\TelemetryChecks.exe /r:System.Net.Http.dll /r:System.Web.Extensions.dll smoke\TelemetryChecks.cs OpenSimJack.Plugin\Telemetry.cs
if($LASTEXITCODE){exit 1}
./smoke/TelemetryChecks.exe
if($LASTEXITCODE){exit 1}
& ./smoke/PreviewChecks.ps1
