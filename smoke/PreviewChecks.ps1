# Copyright (c) 2026 Deivd Arantes
# SPDX-License-Identifier: GPL-3.0-only
# Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
$ErrorActionPreference='Stop'
$w="$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
foreach ($mode in 'Debug','Release'){
    $dir=New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ("obj\preview-$mode-"+[guid]::NewGuid())) -Force
    Copy-Item "$PSScriptRoot\..\OpenSimJack.Plugin\bin\$mode\OpenSimJack.*.dll" $dir
    Push-Location $dir
    try {
        & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /debug /platform:x86 "/r:$w\PresentationFramework.dll" "/r:$w\PresentationCore.dll" "/r:$w\WindowsBase.dll" /r:System.Xaml.dll /r:OpenSimJack.SDK.dll "$PSScriptRoot\PreviewChecks.cs"
        if($LASTEXITCODE){throw "compile $mode"}
        .\PreviewChecks.exe $mode
        if($LASTEXITCODE){throw "preview $mode"}
        Copy-Item .\privacy-*.png -Destination $PSScriptRoot -Force
        Copy-Item .\demo-*.png -Destination $PSScriptRoot -Force
        Copy-Item .\settings.png -Destination "$PSScriptRoot\settings-$mode.png" -Force
        Copy-Item .\entry.png -Destination "$PSScriptRoot\entry-$mode.png" -Force
    } finally { Pop-Location }
}