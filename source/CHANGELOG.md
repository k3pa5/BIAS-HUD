# BIAS HUD 0.8.2 Beta - Avionics Plus

- Green, Amber and White Avionics themes and radial scales.
- Flight overview, synchronized replay and comparison of up to six completed flights.
- Three new local presets and profile export. Existing telemetry, tray, monitor selection and update verification retained.
- Windows regression and simulated HTTP tests passed. Real-game performance remains to be verified.

# BIAS HUD 0.8.0 Beta — Telemetry Reliability

## HUD
- Independent display-only state polling: target 100 ms while a live surface is visible, 350 ms when disconnected. Separate 500 ms flight-session pipeline is preserved.
- Interpolation applies to displayed values, including those without bars. Retargeting starts from the current displayed value; no prediction beyond the newest measurement. Numeric transition ≈130 ms; fuel estimate transition ≈300 ms.
- Bars and numbers share display values by default; per-bar "Smooth scale" and global "Smooth values" switches are retained. The ~ marker still identifies estimated fuel time.
- Missing/stale values are cleared; adaptive HUD hides unavailable fields. Never substitutes unsupported parameters. Raw flight recording and fuel estimator inputs are unchanged.

## Desktop
- Optional Close to tray setting; explicit Minimize to tray button; icon menu opens window, starts/stops HUD, and exits with session finalization. Closing still exits by default.
- Guard against simultaneously opening two 0.8 instances. Close earlier releases before testing.
- First launch without saved preference uses supported Windows UI language (English fallback); existing preference wins.
- Eight-language resource additions.

## Reliability
- Resume after confirmed terminal mission status transitions back to running even on the same map. Does not infer victory, loss, or enemy information.
- Existing fuel slope, quantization and throttle-change regression retained; new smoothing is display-only, not a new game fuel formula.
- Existing 0.7 profiles, history, OTA tools and Glass/Classic/Minimal layouts retained.

## Beta notes
- Windows-only desktop overlay. Actual cadence depends on API, Windows timer scheduling and performance. Real flight and frame-time profiling still required.
- Public candidate removes embedded unverified gameplay/aircraft photos; local version retains user-provided photos. Users may import their own permitted images.
- Public release not published or certified. Verify distribution rights, name, permitted API use and choose source license before publication. No publisher keys or configured release feed are bundled.
