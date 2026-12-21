@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /target:winexe /win32icon:bias.ico /optimize+ /out:"..\BIAS-HUD-0.8.0-public.exe" /resource:locales.tsv,locales.tsv /resource:ota-config.json,ota-config.json /define:PUBLIC_BETA /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll Program.cs Telemetry.cs FlightLog.cs AnalyticsUi.cs Localization.cs FlightTests.cs HudWindow.cs Version.cs DiagnosticLog.cs BattleTracking.cs Ota.cs AssetLibrary.cs StudioDesign.cs AppTheme.cs GlassWidgets.cs FluidScale.cs PresetLibrary.cs DisplayMotion.cs
exit /b %errorlevel%
