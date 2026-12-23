# Copyright (c) 2026 Deivd Arantes
# SPDX-License-Identifier: GPL-3.0-only
# Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    $compiler="C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\csc.exe"
    & $compiler /nologo /r:System.IO.Compression.dll /out:LogChecks.exe LogChecks.cs ..\OpenSimJack.Plugin\EventLog.cs
    if($LASTEXITCODE){throw "Build failed"}
    ./LogChecks.exe
    if($LASTEXITCODE){throw "Log tests failed"}
}finally{Pop-Location}
