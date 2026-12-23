# Copyright (c) 2026 Deivd Arantes
# SPDX-License-Identifier: GPL-3.0-only
# Additional permission under GPLv3 section 7: see SIMHUB-EXCEPTION.md at the project root.
$w="$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /debug /nologo /platform:x86 "/r:$w\PresentationFramework.dll" "/r:$w\PresentationCore.dll" "/r:$w\WindowsBase.dll" /r:System.Xaml.dll /r:OpenSimJack.SDK.dll /r:OpenSimJack.Plugin.dll Demo.cs
if($LASTEXITCODE){exit 1}
./Demo.exe



