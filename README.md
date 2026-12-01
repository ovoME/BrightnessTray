# BrightnessTray

A lightweight, native Windows system-tray utility for controlling monitor brightness — built as a fast, low-memory alternative to Electron-based tools like Twinkle Tray.

## Features

- **Ultra-lightweight**: Single ~55 KB executable, ~6–15 MB idle working set, zero external runtime dependencies (uses built-in Windows .NET Framework 4).
- **DDC/CI & WMI Support**: Controls external monitors via hardware DDC/CI (`dxva2.dll`) and laptop/internal displays via WMI (`WmiMonitorBrightness`).
- **Real Monitor Names**: Reads EDID model names via `WmiMonitorID` instead of showing generic monitor labels.
- **Tray Display Modes**: Show either a sun icon or the current brightness number directly in the system tray (automatically adapts to dark/light taskbar).
- **Quick Presets & Manual Input**: Save custom brightness presets (left-click to apply, right-click to remove) or click the percentage label to type an exact value (`0–100`).
- **Link All Monitors**: Toggle **Link** to synchronize brightness across all connected displays.
- **Auto-Save & Restore**: Automatically saves each monitor's brightness on change/shutdown and restores it on startup.
- **Hotplug Detection**: Automatically refreshes the monitor list when displays are connected or disconnected.
- **Global Hotkeys & Scheduling**: `Ctrl + Alt + Up / Down` with configurable step size, plus time-of-day brightness schedules.
- **Bilingual UI**: Supports **English** and **Simplified Chinese** (in both the app and the installer).
- **Local Config**: All settings are stored locally in `%LocalAppData%\BrightnessTray\settings.ini`.

## Installation

Download `BrightnessTraySetup.exe` (installer) or `BrightnessTray.exe` (portable) from the [Releases](https://github.com/ovoME/BrightnessTray/releases) page.

## Build from Source

Requires only Windows 10/11 (uses the built-in `csc.exe` compiler):

```bat
build.bat
build_setup.bat
```
