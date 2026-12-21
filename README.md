<div align="center">

# BIAS HUD

**Your flight telemetry. Your layout. Your debrief.**

![Beta](https://img.shields.io/badge/version-0.8.2%20beta-20cbb1?style=flat-square) ![Windows](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-222d37?style=flat-square) ![Local](https://img.shields.io/badge/telemetry-local-222d37?style=flat-square)

An independent, customizable telemetry HUD and post-flight review studio for War Thunder.

[Get the beta](https://github.com/k3pa5/BIAS-HUD/releases/tag/v0.8.2-beta) · [Quick start (PDF)](docs/BIAS-HUD-Quick-Start-and-Overview.pdf) · [Report a bug](https://github.com/k3pa5/BIAS-HUD/issues)

</div>

> **Public beta:** BIAS HUD is under active development. Expect missing telemetry, estimates and occasional bugs. It is an independent community project, not an official Gaijin product.

![Dashboard, public beta](assets/dashboard.png)

## New in 0.8.2

Avionics palettes (Green, Amber and White), radial scales, post-flight overview, comparison of up to six sessions and shareable local profiles.

## Make the display yours

| HUD Studio | Flight Review |
| --- | --- |
| Drag and resize widgets; customize labels, opacity and scales. | Browse locally recorded sessions and replay synchronized telemetry. |
| Smooth display interpolation; actual recorded samples stay unchanged. | Review available data after a flight; unknown outcomes remain unknown. |
| Presets, monitor selection and demonstration mode. | Export available session data; demo records are marked. |

![HUD Studio, sample values](assets/hud-studio.png)

![Flight Replay, demo data](assets/flight-replay.png)

## Quick start

1. Download the Windows executable from the beta release. Windows 10/11 and .NET Framework 4.8 are required. No administrator access is normally needed.
2. Run the portable EXE. The initial language follows a supported Windows language, otherwise English; change it in Settings.
3. Open HUD Studio, select a preset or import your profile, choose the monitor and preview with Demo.
4. Save the layout and start the HUD. Enable recording in Settings if you want session history. Check the connection status.
5. After a flight, check Flight History and Flight Replay. If a session ends ambiguously or data is unavailable, the software does not invent a result.
6. In Settings, enable tray mode if desired. Use the tray menu to exit completely.

### Updates

The beta includes a trusted GitHub HTTPS feed and checks for newer signed versions at launch by default. You can turn this off in the Update Center. Downloads are verified against the publisher signature and SHA-256 hash. You approve the download and launch the new executable after exiting the older version. The EXE itself is not Authenticode-signed; Windows may display a reputation warning. Always confirm the publisher's published checksum.

### Scope and privacy

Only own-aircraft telemetry exposed through the game's local interface is used. No process-memory access, hidden opponent data, control automation or tactical recommendations. Post-flight analysis is separate from the live display. Profiles, telemetry and diagnostic files remain local; the update check contacts GitHub. Availability varies by aircraft and game version, and fuel duration is an estimate, not the game's timer. Third-party use is subject to the [War Thunder rules](https://warthunder.com/en/support/termsofuse/). This project is not certified or endorsed by Gaijin.

## Build from source

On Windows with .NET Framework 4.8, run `source\build-public.cmd`. The output is `BIAS-HUD-0.8.2-public.exe` at repository root. See the included test script and CI workflow. Public builds omit unlicensed aircraft and cockpit photographs.

## Beta feedback

Please include app version, Windows version, display resolution, reproduction steps and which fields were missing. Redact personal paths, account names and flight logs before posting. For security concerns, see [SECURITY.md](SECURITY.md).

- [Release notes](RELEASE-NOTES.md)
- [Changelog](source/CHANGELOG.md)
- [Publisher update instructions](docs/OTA-PUBLISHER.md)

**Source availability:** the source is publicly visible; a redistribution license has not yet been selected. Do not assume an open-source license. War Thunder and associated marks belong to their respective owners.
