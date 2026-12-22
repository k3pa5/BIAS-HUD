# BIAS HUD

> [!IMPORTANT]
> **BIAS HUD is a telemetry companion, not a cheat. / BIAS HUD — телеметрический помощник, а не чит.**
>
> BIAS HUD is designed as a separate desktop display of your own aircraft's telemetry and a post-flight analysis tool. It does not modify the War Thunder client, inject code, read game-process memory, automate gameplay, reveal enemy positions or provide tactical targeting assistance.
>
> Проект показывает телеметрию собственного самолёта и предназначен для настройки HUD и анализа завершённых вылетов. Не вмешивается в процесс игры, не автоматизирует управление и не показывает позиции противников. Подробнее о технических ограничениях — ниже.

<div align="center">

**Your flight telemetry. Your layout. Your debrief.**

![Beta](https://img.shields.io/badge/version-0.8.3%20ClearSpace-20cbb1?style=flat-square) ![Windows](https://img.shields.io/badge/platform-Windows%2010%20%2F%2011-222d37?style=flat-square) ![Local](https://img.shields.io/badge/telemetry-local-222d37?style=flat-square) ![Status](https://img.shields.io/badge/status-public%20beta-e6a23c?style=flat-square)

Independent, customizable telemetry HUD and post-flight review studio for War Thunder.

**[Download 0.8.3 beta (.exe)](https://github.com/k3pa5/BIAS-HUD/releases/download/v0.8.3-beta/BIAS-HUD-0.8.3-public.exe)** · [Release notes](https://github.com/k3pa5/BIAS-HUD/releases/tag/v0.8.3-beta) · [Quick start (PDF)](docs/BIAS-HUD-Quick-Start-and-Overview.pdf) · [Report a bug](https://github.com/k3pa5/BIAS-HUD/issues)

[English](#why-it-is-not-designed-as-a-cheat) · [Русская версия](#русская-версия) · [Roadmap / Дорожная карта](#roadmap--дорожная-карта)

</div>

> **Public beta:** BIAS HUD is under active development. Expect missing telemetry, estimates and occasional bugs. Screenshots below were captured from the released 0.8.3 build using a demo profile and sample flight data.

## Why it is not designed as a cheat

| Technical boundary | How BIAS HUD works |
| --- | --- |
| Data source | The game's local HTTP interface at `127.0.0.1:8111`; aircraft telemetry and session metadata, not game-process memory. |
| Overlay | A separate Windows desktop window, not code injected into the game or a modification of its files. |
| Own position | When recording analytics, the map-object response is filtered to the unique own-player marker. Other objects are not retained or displayed. |
| Gameplay | No automated controls, aiming, target tracking, enemy-position overlays or anti-cheat bypass. |
| Analytics | Local telemetry recording and post-flight review; unavailable fields and unknown outcomes are not invented. |

**Fair play and third-party tools:** Gaijin's [Terms of Service](https://legal.gaijin.net/termsofservice/) prohibit automation, unauthorized modifications and unfair advantages. In its [official forum clarification (June 9, 2026)](https://forum.warthunder.com/t/custom-localhost-map-for-air-sim/331827/8), Gaijin explained that use of exposed localhost data is generally permissible in non-ESP forms, while declining to validate or endorse third-party tools. See also its [May 13, 2024 clarification](https://forum.warthunder.com/t/tools-using-data-provided-on-port-8111/106664/197).

BIAS HUD is not officially approved, certified or endorsed by Gaijin. Its design boundaries are not a guarantee of immunity from account enforcement; rules and available data can change. If a feature conflicts with the rules, it must be changed or removed rather than bypassing restrictions.

## ClearSpace · 0.8.3 beta

![ClearSpace 0.8.3 Dashboard](assets/dashboard.png)

| HUD Studio | Telemetry & display | Analytics |
| --- | --- | --- |
| Add, remove and hide widgets directly in the editor. | Adjustable display smoothing and radial gauges in Glass / Avionics. | Locally recorded sessions and synchronized charts. |
| Approximate reserved game-interface areas and overlap warnings during editing. | All-indicator diagnostic preset with unavailable values shown explicitly. | Post-flight review and export of available session data. |
| Profiles, mouse-based layout editing, demo and monitor selection. | Improved editor scrolling and refresh handling. | Unknown outcomes remain unknown; demo records are marked. |

![ClearSpace 0.8.3 HUD Studio — demo profile and reserved-area warnings](assets/hud-studio.png)

![ClearSpace 0.8.3 Flight Replay — demo data](assets/flight-replay.png)

### Installation

1. Download the [portable Windows EXE](https://github.com/k3pa5/BIAS-HUD/releases/download/v0.8.3-beta/BIAS-HUD-0.8.3-public.exe). Windows 10/11 and .NET Framework 4.8 are required; administrator access is normally unnecessary.
2. Close the previous instance including its tray process, back up your profiles and launch the new executable.
3. Choose a preset, monitor and preferred language. Preview in Demo and edit the layout.
4. Save the profile, launch HUD and optionally enable local recording.
5. Review the available history after your flight. Use the tray menu if you want to close the application completely.

### OTA and verification

The [OTA feed](bias-update.json) is published for 0.8.3.0. The signed manifest and exact executable passed package verification by the 0.8.2 client. On some systems, the network check may fail; direct release download is the current fallback. The EXE is **not Authenticode-signed**. Compare its SHA-256 with [the published checksum](https://github.com/k3pa5/BIAS-HUD/releases/download/v0.8.3-beta/SHA256SUMS.txt). Updates require user approval; the running EXE is not silently replaced.

### Known limitations

- Some telemetry fields are absent or duplicated; Mach precision and estimated fuel time require further live testing.
- Reserved areas are approximate for a typical 16:9 interface, not automatic detection of the in-game layout.
- Automatic import of official battle results from replays is not available in 0.8.3.
- Fuel duration is an estimate based on observed data, not the game's fuel timer.

### Build and privacy

- For the exact released source, use the [v0.8.3-beta tag](https://github.com/k3pa5/BIAS-HUD/tree/v0.8.3-beta); the main branch now includes the released source and updated CI; future work may be in development branches.
- On Windows, run `source\build-public.cmd` from the checked-out release source. The build produces `BIAS-HUD-0.8.3-public.exe`; run `source\tests.ps1` for regression checks.
- Profiles, recordings and diagnostic files stay local. The OTA check contacts GitHub. Public builds omit unlicensed aircraft and cockpit photographs.

### Documentation & feedback

[Quick start PDF](docs/BIAS-HUD-Quick-Start-and-Overview.pdf) · [Russian quick start / Русская инструкция](docs/QUICK-START-RU.md) · [Publisher OTA guide](docs/OTA-PUBLISHER.md) · [Security policy](SECURITY.md) · [GitHub Issues](https://github.com/k3pa5/BIAS-HUD/issues)

Please provide the app and Windows versions, display resolution, reproduction steps and affected fields. Redact personal paths, account names and flight logs. Never share private signing keys.

**Source availability:** the source is publicly visible; a redistribution license has not yet been selected. Do not assume an open-source license. War Thunder and associated marks belong to their respective owners.

---

## Русская версия

**BIAS HUD 0.8.3 — ClearSpace** — независимый инструмент для настройки телеметрического HUD и анализа собственных вылетов в War Thunder.

[Скачать для Windows (.exe)](https://github.com/k3pa5/BIAS-HUD/releases/download/v0.8.3-beta/BIAS-HUD-0.8.3-public.exe) · [Инструкция на русском](docs/QUICK-START-RU.md) · [Патчноут на русском](https://github.com/k3pa5/BIAS-HUD/releases/tag/v0.8.3-beta#русская-версия) · [Исходники релиза](https://github.com/k3pa5/BIAS-HUD/tree/v0.8.3-beta)

### Почему BIAS HUD не предназначен для читерства

- Использует локальный HTTP-интерфейс игры, а не чтение памяти её процесса.
- HUD работает как отдельное окно Windows, без инъекций и изменения файлов игры.
- При записи карты сохраняется только собственная позиция; остальные объекты не сохраняются и не показываются.
- Нет автоматизации управления, наведения, сопровождения целей, показа координат противников или обхода античита.
- Аналитика завершённых вылетов не подменяет неизвестные результаты придуманными данными.

В [разъяснении от 9 июня 2026 года](https://forum.warthunder.com/t/custom-localhost-map-for-air-sim/331827/8) представитель Gaijin указал, что использование открытых localhost-данных в формах, не являющихся ESP, в общем случае допустимо. Однако [правила Gaijin](https://legal.gaijin.net/termsofservice/) запрещают средства, дающие несправедливое преимущество. BIAS HUD не имеет официальной сертификации или одобрения Gaijin, поэтому нельзя гарантировать отсутствие санкций во всех обстоятельствах.

### Что нового в ClearSpace

- Гибкий редактор с добавлением, удалением и скрытием виджетов.
- Приблизительные безопасные области и предупреждения о пересечениях.
- Круговые шкалы вокруг чисел и регулируемая плавность показаний.
- Диагностический пресет со всеми известными показателями, включая недоступные.

### Запуск и обновления

Скачайте EXE, закройте предыдущую версию в том числе в трее, сохраните копию профилей и запустите приложение. Выберите монитор и пресет, настройте виджеты в демо-режиме.

Подписанный OTA-манифест опубликован, проверка цифровой подписи и контрольной суммы старым клиентом прошла. Если сетевая проверка обновления завершается ошибкой, скачайте EXE напрямую. Проблема сетевого подключения пока нуждается в исправлении. EXE не подписан сертификатом Authenticode.

Некоторые показатели недоступны, дублируются или требуют проверки точности. Импорт результатов боя из реплеев ещё не реализован. Бета не является стабильным релизом 1.0.

Следите за разработкой в [GitHub Releases](https://github.com/k3pa5/BIAS-HUD/releases) и сообщайте об ошибках в [Issues](https://github.com/k3pa5/BIAS-HUD/issues).

---

## Roadmap / Дорожная карта

**From ClearSpace to 1.0 · От текущей беты к первому стабильному релизу**

```mermaid
flowchart TD
    A["0.8.3 • ClearSpace<br/>PUBLIC BETA — released"] --> B["0.8.4 • Refinement<br/>UI + stability + OTA"]
    B --> C["0.9 • Debrief<br/>Post-battle analytics"]
    C --> D["0.9.5 • Final Approach<br/>Release candidate"]
    D --> E["1.0 • Official Release<br/>First stable version"]
    classDef released fill:#113d36,stroke:#39cdb1,color:#e5fff7
    classDef next fill:#173d54,stroke:#65b8e4,color:#e6f5ff
    classDef planned fill:#242f3d,stroke:#758a9e,color:#eef3f8
    class A released
    class B next
    class C,D,E planned
```

| Milestone | Focus / Направление | Exit criteria / Критерии готовности | Status |
| --- | --- | --- | --- |
| **0.8.3 · ClearSpace** | Flexible HUD editing / Гибкий редактор | Windows compilation and regression checks passed; live validation continues. | 🟢 Released |
| **0.8.4 · Refinement** | UI polish, telemetry, OTA / Полировка интерфейса и технической части | Verify telemetry mappings and smoothing, secure update flow, DPI and localization; resolve critical issues. | 🔵 Next |
| **0.9 · Debrief** | Post-battle analytics / Аналитика авиационных и наземных боёв | Verify permitted source data and session matching; validate import where feasible. | ⚪ Planned |
| **0.9.5 · Final Approach** | Release candidate / Кандидат в релиз | Complete regression and real-game tests, profile migration, documentation, release-security checks. | ⚪ Planned |
| **1.0 · Official Release** | First stable version / Первый стабильный релиз | No known release-blocking defects; verified download and update flow; clear licensing and documentation. | ⚪ Planned |

> Milestones after 0.8.3 are a development plan, not functionality already delivered or guaranteed release dates. Features depending on data availability or Gaijin rules may change. / Последующие этапы — план, а не гарантированные сроки и готовые функции. Приоритет — стабильность и соблюдение правил игры.
