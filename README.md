# <img src="docs/images/icon.svg" width="40" alt=""> OpenSimJack

[Português (Brasil)](README.pt-BR.md) · [User guide](docs/UserGuide.md) · [Discord](https://discord.gg/2UTfEWSp27) · [Changelog](CHANGELOG.md)

Configure SimJack pedals in SimHub on Windows. OpenSimJack is free and open source.

## [Download OpenSimJack 0.23.0 Beta 2 for Windows (.zip)](https://github.com/OpenSimJack/OpenSimJack/releases/download/v0.23.0-beta.2/OpenSimJack-0.23.0-beta.2.zip)

On the [release page](https://github.com/OpenSimJack/OpenSimJack/releases/tag/v0.23.0-beta.2), under **Assets**, choose **OpenSimJack-0.23.0-beta.2.zip**. The **Source code** archives are for developers.

The ZIP contains just `OpenSimJack.Plugin.dll` and `OpenSimJack.SDK.dll` at the top level. Both are required. All six languages are built in.

Usage sharing is optional. Change your choice in **Settings → Privacy**.

> **Beta** · Only firmware **2.5.1** has been validated for writing settings. Check your controller before making changes.

![Throttle, brake and clutch with separate response curves](docs/images/pedals-en-US.png)

*Beta 1 with simulated readings. The values shown are examples.*

## What you can do

- Monitor pedal input and preview the effect of dead zones and response curves.
- Calibrate each sensor, adjust smoothing and set an estimated maximum brake load in kg or lb.
- Save local profiles and write settings to one pedal or all visible pedals.

## Compatibility

You need Windows and [SimHub](https://www.simhubdash.com/). The controller tested came from a SimJack Ultimate set. USB identifies the controller, so the pedal model alone cannot confirm compatibility.

| Controller check | Validated value |
|---|---|
| USB product | Simjack Pedals |
| VID / PID | `314B` / `012A` |
| USB revision | `0200` |
| Firmware | `2.5.1` |
| Configuration | `0x0206` with valid CRC |

Writing requires a single identifiable controller and a valid serial number. Older, newer or unconfirmed firmware blocks writes. The plugin does not update firmware.

## Installation

1. Install SimHub separately. Close your simulator, SimJack Control and SimHub completely.
2. Extract `OpenSimJack-0.23.0-beta.2.zip`. If you have an older `User.SimJack.dll`, move it outside the SimHub folder.
3. Copy **both DLLs** directly into the folder containing `SimHubWPF.exe`, usually `C:\Program Files (x86)\SimHub\`. No subfolder or JSON files are required.
4. Start SimHub, enable OpenSimJack and open its panel. Choose whether to share usage data and wait for the first reading. Press and release each pedal separately to check its response.

## Updates, rollback and removal

When you open the panel, automatic checks query GitHub at most once every 24 hours. Use **Settings → Updates → Check now** for a manual check or disable automatic checks there. **Download update** opens the download in your browser. Installation is manual.

- **Update** — Save your profile, close SimHub and keep a copy of both old DLLs outside its folder. Extract the new ZIP and replace both DLLs together.
- **Roll back** — With SimHub closed, restore both previous DLLs. This leaves settings written to the pedals unchanged.
- **Uninstall** — Close SimHub and remove the two OpenSimJack DLLs. Profiles and backups remain in `%LOCALAPPDATA%\OpenSimJack`.

## First steps

| Action | Result |
|---|---|
| Save profile | Saves your settings on the PC only. |
| Save to pedal | Writes one pedal and preserves pending edits on the others. |
| Apply to pedals | Writes the current settings for visible pedals. The PC profile stays unchanged. |
| Refresh | Reads settings from the controller again. |

Save your profile before unplugging. Keep SimHub open and the USB cable connected until verification finishes. If a write is unconfirmed, read the controller again before deciding what to do. See the [user guide](docs/UserGuide.md).

## Demo mode

If no controller is connected or firmware is unsupported, select **Demo mode** to explore temporary settings. USB communication, calibration and writing are disabled in this mode. A disconnection never starts it automatically.

## Languages

English, Brazilian Portuguese, Spanish, French, German and Italian. Choose a language or automatic detection in settings.

## Support

Join the [OpenSimJack Discord](https://discord.gg/2UTfEWSp27). Use `#help` for help, `#bug-reporting` for bugs, `#feature-requests` for ideas and `#releases` for announcements. Remove personal details from logs before sharing.

## License and identity

Copyright (c) 2026 Deivd Arantes

[GPL-3.0-only](LICENSE) · [SimHub exception](SIMHUB-EXCEPTION.md) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Branding](TRADEMARKS.md)

OpenSimJack is an independent project without affiliation, sponsorship or endorsement from SimJack or SimHub. Distributed without warranty to the extent permitted by law.
