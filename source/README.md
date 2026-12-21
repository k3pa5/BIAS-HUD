# BIAS HUD public beta source

Build on Windows with .NET Framework 4.8 by running build-public.cmd. The result is BIAS-HUD-0.8.0-public.exe in the parent folder. Test with powershell -NoProfile -ExecutionPolicy Bypass -File tests.ps1. Python is optional for local HTTP simulation, and UI tests require an interactive Windows session.

The existing 0.7 profile format and local history are retained. The public build includes a neutral UI fallback, a public OTA verification key and a default GitHub update URL. It does not contain telemetry recordings, personal profile data, signing keys, or third-party game screenshots. See the repository README and docs/OTA-PUBLISHER.md for user and release guidance.

Animation is display-only, with a nominal 16 ms Windows timer; actual refresh rate depends on system and game API performance. Fuel time is an estimate, and unavailable telemetry stays unavailable.
