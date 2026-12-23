# OpenSimJack

Configure SimJack pedals from SimHub on Windows. Monitor live pedal input, calibrate the sensors, adjust dead zones and response curves, and keep profiles on your PC.

**Distribution preview for 0.23.0 · Based on 0.22.2 alpha**  
Copyright (c) 2026 Deivd Arantes

This snapshot prepares the licensing and attribution files. The assemblies retain version 0.22.2.0. If you already use 0.22.2, you do not need to reinstall it for these documentation changes.

[Guia em português](README.pt-BR.md) · [Contributing](CONTRIBUTING.md) · [Third-party notices](THIRD-PARTY-NOTICES.md)

## Check your controller

The tested setup uses SimHub 9.13.14 and a controller from a SimJack Ultimate pedal set. USB identification describes the controller and cannot confirm the physical pedal model.

| Write check | Validated value |
|---|---|
| USB product | Simjack Pedals |
| Vendor and product IDs | 314B / 012A |
| USB revision | 0200 |
| Firmware | 2.5.1 |
| Configuration | 0x0206 with valid CRC |

Writes also require a valid device identity and an unambiguous connection. Newer firmware requires separate validation. Do not bypass the compatibility checks.

## Install or roll back

1. Install [SimHub](https://www.simhubdash.com/) separately. Close the simulator, SimJack Control and SimHub completely.
2. Keep any previous pair of OpenSimJack DLLs outside the SimHub directory. Move a legacy User.SimJack.dll out of that directory if present.
3. Copy **OpenSimJack.Plugin.dll** and **OpenSimJack.SDK.dll** from the package's Plugin folder next to SimHubWPF.exe. Always use both files from the same build.
4. Start SimHub, enable OpenSimJack and open its panel. Wait for the first read. Move one pedal at a time and verify the displayed output before making changes.

To roll back, close SimHub, remove the two new DLLs and restore the previous pair. Rolling back the plugin does not restore values saved to the controller.

## Save changes deliberately

| Action | Effect |
|---|---|
| Save profile | Updates the profile on your PC without sending settings to the pedals |
| Save to pedal | Writes the selected pedal and preserves pending edits on the others |
| Apply to pedals | Writes the current settings for the enabled pedals without overwriting the PC profile |
| Refresh | Reads the controller again |

Opening the panel for the first time starts USB monitoring. Switching panels or minimizing SimHub keeps the session and pending edits. A normal cable reconnection reloads the controller and may discard unsaved edits. Save a profile before disconnecting.

Calibration takes up to 15 seconds. Review the proposed limits before confirming. Confirmation updates the local preview. Writing to the controller is a separate action. Brake force is an estimate based on sensor counts.

Keep the cable connected and SimHub running until verification finishes. If a write is unconfirmed, read the same controller again before deciding what to do. The plugin never retries a write automatically.

## Diagnostics

Open settings and expand Diagnostics. WARNING is the default. DEBUG records USB timing and calibration details. Export creates a local ZIP with a report and available logs. Review it before sharing. The report masks the USB serial number. Profiles and backups are excluded.

## Build and test

Use Visual Studio MSBuild, the .NET Framework 4.8 Developer Pack and a local SimHub installation. Run these commands from the directory containing OpenSimJack.sln in a Developer PowerShell session.

```powershell
MSBuild OpenSimJack.sln /p:Configuration=Release
.\OpenSimJack.Tests\bin\Release\OpenSimJack.Tests.exe
```

For a custom install path, pass `/p:SimHubDir="D:\SimHub"` to MSBuild. The output is in `OpenSimJack.Plugin\bin\Release`. The full local test script, `Validate.ps1`, expects Visual Studio 18 Community and the default SimHub path. Review those paths before running it elsewhere. The simulated tests do not replace hardware validation.

## License and identity

The original OpenSimJack software is licensed under the [GNU General Public License, version 3 only](LICENSE) with an [additional permission for SimHub interoperability](SIMHUB-EXCEPTION.md). This includes the original source, build and test scripts, panel markup and bundled project translations. Files without inline notices follow the same terms unless separately identified. The complete corresponding project source and build files are included alongside the Plugin directory.

Commercial distribution is permitted subject to the license. If you distribute binaries, meet the GPL's source obligations and preserve the applicable notices. This software comes without warranty to the extent permitted by law.

The [name and logo policy](TRADEMARKS.md) describes how to identify independent versions. OpenSimJack is an independent project. No sponsorship or endorsement is claimed.
