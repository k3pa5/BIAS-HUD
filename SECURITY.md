# Security policy

## Supported beta
Current public beta: 0.8.3 ClearSpace. Earlier versions are retained for history; security fixes target the current development line. No formal support or response-time SLA is promised.

## Reporting
Do not publish signing keys, account tokens, personal paths, private profiles or session logs in public issues. Report suspected security or update-integrity defects through GitHub private vulnerability reporting if available; otherwise contact the repository owner privately.

## Updates
- Download only from the [official repository releases](https://github.com/k3pa5/BIAS-HUD/releases).
- The OTA client verifies the signed manifest and checks the package version, size and SHA-256. Updates require user approval.
- The EXE is not Authenticode-signed. An OTA manifest signature is not a Windows code-signing certificate.
- Compare manually downloaded assets against published SHA256SUMS.txt. Never bypass verification or replace an already-signed asset.
- Keep the private publisher key local and protected. Never upload it to GitHub or Actions.

## Fair play and privacy
BIAS HUD is intended for own-aircraft telemetry and post-flight analysis, not targeting, automation, memory reading or anti-cheat bypass. It is not officially endorsed by Gaijin. Profiles and flight records stay local; OTA checks contact GitHub. Redact identifying information when sharing diagnostics.
