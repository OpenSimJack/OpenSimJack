# OpenSimJack · User guide

[Installation](../README.md) · [Português](UserGuide.pt-BR.md) · [Discord](https://discord.gg/2UTfEWSp27)

## Optional usage sharing

When you first open the panel after installing Beta 2, choose whether to share usage data. Either choice gives you full access to the same features. You can change your choice and check the last successful send in **Settings → Privacy**.

With permission, OpenSimJack sends a random installation ID and two milestones. These indicate whether a compatible controller has been detected and whether a write to one or more pedals has been verified. Turning sharing off stops future sends. Previously sent data is retained.

The plugin sends data when you opt in, when each milestone is first reached and when you open the panel at least 24 hours after the last attempt. The payload excludes names, serial numbers, profiles and pedal settings.

## Before changing settings

Close SimJack Control and your simulator. USB monitoring starts after you make your usage sharing choice. Wait for a successful read. Check the controller and firmware under the gear icon. Save a profile for your current settings. For a device-specific backup, enable automatic backup before writing in settings. It is off by default.

If firmware cannot be confirmed, use **Refresh**. If the firmware is unvalidated, use **Demo mode** to explore the interface or report the version on Discord. Demo changes are temporary. Exit demo to resume device detection.

## Reading the graph

The large percentage and bar show the live USB signal during normal use. **Input** is the normalized sensor reading before dead zones. **Output** previews the zones and curve before firmware smoothing. The two outputs can differ even without a fault.

- Drag a vertical line or edit its percentage. Double-click the line to clear that dead zone.
- Choose one of five curves. Double-click a point to make its output match its input without moving other points. The yellow marker follows the preview and the white point is editable.
- **Invert preview** changes the local display only. Editing a curve does not require recalibration.

## Calibration and brake load

1. Select **Calibrate** on one pedal. Release it and press through the intended range within 15 seconds. The capture uses the extremes observed, so avoid accidental spikes.
2. **Finish** becomes available after a span of 500 sensor counts. Check the proposed limits. On the brake, keep the previous load or use the measured peak. Repeat or cancel if necessary.
3. Confirm to update the local preview. Check the response before choosing **Save to pedal**. Disconnecting during capture cancels it and preserves the previous calibration.

Adjust the brake slider or enter the target and press Enter. The estimate uses 270 sensor counts per kg above the calibrated minimum. The upper dead zone is compensated when setting the target. The range must fit a signed 16-bit reading. A value shown on the scale does not establish the pedal’s mechanical capacity.

## Profiles and backups

**New** creates a profile from the screen. **Save profile** updates the local copy. Load a profile to review it before applying. Use **More** to rename or delete. **Discard** restores the last USB reading on screen. Profile and pedal status are independent.

OpenSimJack profiles leave the physical calibration limits on the current device. Import also accepts legacy drafts and SimJack Pedals v1. Review the brake target, which can affect its upper limit. SimJack Control v1 exports include the current calibration. Check the file before sharing.

| Local data | Folder |
|---|---|
| Profiles | `%LOCALAPPDATA%\OpenSimJack\Profiles` |
| Optional backups by device | `%LOCALAPPDATA%\OpenSimJack\Backups` |
| Logs | `%LOCALAPPDATA%\OpenSimJack\Logs` |

## Writing and reconnecting

**Save to pedal** writes calibration, zones, smoothing and the 11-point curve for the selected channel. **Apply to pedals** writes the visible pedals together. A hidden clutch retains its saved settings. Keep the cable connected through readback. The plugin never repeats an unconfirmed write automatically.

| Event | What to expect |
|---|---|
| Switch panels or minimize SimHub | USB session and pending edits remain active. |
| Normal reconnection | Device settings reload. Unsaved edits may be lost. |
| Reconnect after a single write | Other edits remain if controller identity and readings match. |
| Reconnect after a combined write | All submitted settings are checked. |
| Unconfirmed write | Read the same controller again. Compare its settings with local edits before deciding whether to write again. |

## Troubleshooting

For a travel check, release, press and release each pedal separately. The test looks for a transition from at most 2% to at least 98% and back, or the reverse. Brief peaks may be missed. Restarting the test only clears its measurements.

Under **Diagnostics**, WARNING is the default. DEBUG adds USB timings and calibration details. OFF stops recording. Export creates a diagnostic ZIP with a report and available logs. The serial is masked. Profiles and backups are excluded. Review the archive before posting in `#bug-reporting`. Include the plugin, SimHub and firmware versions and steps to reproduce.

## Language

Automatic selection tries SimHub, then Windows, then English. For another language, use [the English template](../OpenSimJack.Plugin/Languages/en-US.json) and save a UTF-8 file such as `OpenSimJack\Languages\nl-NL.json` under the SimHub folder. Preserve keys and placeholders. Restart SimHub. Missing strings fall back to English. External files cannot override the six built-in translations.
