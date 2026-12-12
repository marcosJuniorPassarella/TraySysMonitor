# TraySysMonitor

[![Build](https://github.com/marcosJuniorPassarella/TraySysMonitor/actions/workflows/build.yml/badge.svg)](https://github.com/marcosJuniorPassarella/TraySysMonitor/actions/workflows/build.yml)

A lightweight **CPU temperature** and **CPU usage** monitor in real time, right in the Windows taskbar notification area.

**Website:** https://marcosjuniorpassarella.github.io/TraySysMonitor/en/ · [Versão em português](README.md)

![Icon preview](docs/icon-preview.png)

## Features

- **A single tray icon** (16x16 at 100% scaling, proportional at higher DPI): temperature as digits + a CPU usage bar.
- **Tooltip** with the exact values on hover (`CPU 12% | Temp 49°C`).
- **Context menu** (right-click): switch which value is highlighted, enable/disable start with Windows, and exit.
- **No administrator, no driver, no service, and no network access.**
- Measured footprint: **~0% CPU** and **~7 MB resident RAM** after the automatic trim.
- Colors adapt to the light/dark taskbar theme and to high-contrast mode.
- Shows `--` instead of a stale value if the sensor stops responding for 30 s.
- Self-repairs the auto-start path if the executable is moved.

## Requirements

| Item | Required? |
|---|---|
| Windows 10 or 11 (64-bit recommended) | Yes |
| PowerShell 5.1 (bundled with Windows) | Yes |
| .NET Framework 4.x (bundled with Windows) | Yes |
| SDK, extra compiler or Visual Studio | **No** — the Windows `csc.exe` is used |
| Administrator rights | **No** |

## Quick install (no build)

1. Download [TraySysMonitor.exe](https://github.com/marcosJuniorPassarella/TraySysMonitor/releases/latest/download/TraySysMonitor.exe).
2. Run the file (Windows 10/11; .NET Framework 4.x is bundled with the OS).
3. If the icon does not show, enable it in **Settings > Personalization > Taskbar > Other system tray icons** (Windows 11) or **... > Select which icons appear on the taskbar** (Windows 10).
4. To start with Windows: right-click the icon > **Iniciar com o Windows**.

> The executable is not digitally signed; SmartScreen may ask for **More info > Run anyway**.
>
> Keep the executable in a permanent folder (for example, `%LOCALAPPDATA%\TraySysMonitor`; not Downloads) before enabling start with Windows. To uninstall the quick version: turn off **Iniciar com o Windows** in the menu, choose **Sair** (Exit), and delete the file.

### Verify the download (optional)

Each release also publishes a `TraySysMonitor.exe.sha256` file. To check the downloaded executable:

```powershell
(Get-FileHash .\TraySysMonitor.exe -Algorithm SHA256).Hash
```

Compare the result with the hash published on the release page.

## Detailed installation (building from source)

### 1. Get the code

With Git:

```powershell
git clone https://github.com/marcosJuniorPassarella/TraySysMonitor.git
cd TraySysMonitor
```

Without Git: click **Code > Download ZIP**, extract it, and open PowerShell in the extracted folder.

### 2. Open PowerShell in the folder

In Explorer, hold **Shift**, right-click an empty area of the folder: on Windows 11 choose **"Open in Terminal"**; on Windows 10, **"Open PowerShell window here"**. You can also type `powershell` in the Explorer address bar. Or:

```powershell
cd "C:\path\to\TraySysMonitor"
```

### 3. Allow scripts (only if Windows blocks them)

If you see a script execution error, run this in the **same terminal** (it applies to that window only):

```powershell
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass
```

### 4. Build

```powershell
.\build.ps1
```

This creates `bin\TraySysMonitor.exe`. Nothing is installed at this step.

### 5. Install

```powershell
.\install.ps1
```

The installer:

1. stops an older instance, if any;
2. copies the executable to `%LOCALAPPDATA%\TraySysMonitor\`;
3. registers auto-start at sign-in under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`;
4. starts the app;
5. tries to promote the icon to the visible tray area.

### 6. Make sure the icon is visible

The icon should appear in the notification area (next to the clock).

- **Windows 11:** if it is in the hidden tray, open **Settings > Personalization > Taskbar > Other system tray icons** and enable **TraySysMonitor**.
- **Windows 10:** **Settings > Personalization > Taskbar > Select which icons appear on the taskbar**.
- You can also click the `^` arrow in the tray and drag the icon out.

### 7. Use it

- **Hover:** shows `CPU xx% | Temp xx°C`.
- **Right-click:** opens the menu:
  - **Mostrar CPU em destaque** (Show CPU as the main value) — switches between temperature as the main value (default) and CPU as the main value;
  - **Iniciar com o Windows** (Start with Windows) — toggles auto-start;
  - **Sair** (Exit) — quits the app.

The menu labels are in Portuguese.

### Update

```powershell
git pull
.\build.ps1
.\install.ps1
```

`install.ps1` stops the old instance and starts the new one.

Quick-install and ZIP users should download the latest version again from the Releases page and replace the executable.

### Uninstall

```powershell
.\uninstall.ps1
```

This removes the process, auto-start entry, settings, log, and the files under `%LOCALAPPDATA%\TraySysMonitor`.

Manually: turn off **Start with Windows** in the menu, choose **Exit**, and delete the `%LOCALAPPDATA%\TraySysMonitor` folder.

### Run without installing

```powershell
.\bin\TraySysMonitor.exe
```

It works, but without auto-start and without tray icon promotion. Only one instance runs at a time.

## Troubleshooting

| Symptom | Likely cause | Fix |
|---|---|---|
| `... is not recognized as a cmdlet` or script execution error | PowerShell execution policy | `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass` |
| "Windows protected your PC" (SmartScreen) | Unsigned executable | **More info > Run anyway** |
| Antivirus flags the executable | Unsigned binary / heuristic | Review the source; add an exception if you trust it |
| Icon does not show in the taskbar | Windows hides new icons | Enable it in **Settings > Personalization > Taskbar > Other system tray icons** (Windows 11) or **... > Select which icons appear on the taskbar** (Windows 10) |
| Temperature shows `--` | ACPI/WMI sensor unavailable | Check `%LOCALAPPDATA%\TraySysMonitor\error.log`; restart the app |
| A second instance does not open | Intentional behavior | Use the running instance |
| 100% CPU shows `99` | Two digits do not fit in 16x16 | The bar shows 100%; the tooltip shows the exact value |

Error log: `%LOCALAPPDATA%\TraySysMonitor\error.log` (rotated at 256 KB).

## Security and privacy

- **No network:** the app opens no connections.
- **No administrator rights**, no kernel driver, and no service.
- Read-only access to sensors exposed by Windows:
  - temperature: ACPI thermal zone via WMI (`Win32_PerfFormattedData_Counters_ThermalZoneInformation`);
  - CPU: `GetSystemTimes`.
- Settings in `HKCU\Software\TraySysMonitor`; auto-start in `HKCU\...\Run`; local log.
- Nothing leaves the machine. The code is open and auditable.

## Measured footprint (Ryzen 5 5500U, Windows 11)

| Metric | Value |
|---|---|
| CPU | ~0% (0.000% of 12 logical CPUs) |
| Resident RAM | ~7 MB after trim (~33 MB peak before it) |
| Private RAM | ~23 MB |
| GDI/handle leaks | none observed |

The icon is only redrawn when the displayed value changes. The app trims its working set at 30 s and every 10 min, returning cold pages to the system.

## How it works

- A background thread queries the thermal zone every 10 s, reusing the same WMI object.
- CPU usage comes from `GetSystemTimes` deltas every 2 s (negligible cost).
- The icon is drawn in memory with Tahoma Bold at a size proportional to the icon (12 px at 16x16) and converted to an `HICON`, with correct disposal of GDI resources.
- The hottest ACPI zone is used as the CPU temperature.

## Project structure

```
TraySysMonitor/
├─ TraySysMonitor.cs       # the whole application
├─ AssemblyInfo.cs         # executable metadata
├─ app.manifest            # DPI awareness + asInvoker
├─ build.ps1               # builds with the bundled Windows csc.exe
├─ install.ps1             # installs to %LOCALAPPDATA% + auto-start
├─ uninstall.ps1           # removes everything
├─ test.ps1                # icon regression test
├─ docs/icon-preview.png   # preview
└─ .github/workflows/      # build CI
```

## Development

```powershell
# Build
.\build.ps1

# Build with icon preview mode
.\build.ps1 -Preview

# Generate preview PNGs in %TEMP%\TraySysMonitor-preview
.\bin\preview\TraySysMonitor.exe --dump-icons

# Tests (72 icons, pixel-by-pixel comparison)
.\test.ps1
```

Among other things, `test.ps1` checks that 100% CPU never draws `-0`, that 100 °C is clamped to 99, and that the no-sensor state differs from 0 °C.

Contributions are welcome: open an issue or a pull request.

## Frequently asked questions

**How to see CPU temperature in the Windows 11 taskbar?**
Install TraySysMonitor (quick install or build from source) and it shows the temperature as digits and CPU usage as a bar in the tray icon. If the icon is hidden, enable it in **Settings > Personalization > Taskbar > Other system tray icons**.

**Does it need administrator rights or a driver?**
No. It reads the ACPI thermal zone exposed by Windows through WMI, with no driver, service, or elevated privileges.

**How much RAM and CPU does it use?**
About 7 MB resident after the automatic trim (23 MB private) and ~0% CPU.

**Does it work on Windows 10?**
Yes, on Windows 10 and 11.

**How do I start it with Windows?**
Right-click the icon > **Iniciar com o Windows** (Start with Windows). `install.ps1` also configures it.

**Where does the temperature come from?**
From the hottest ACPI thermal zone exposed by Windows. It is a system reading, not the exact CPU Tctl, and may vary by firmware.

**How is it different from HWiNFO, Core Temp, or Rainmeter?**
Those tools have many more sensors, graphs, and customization. TraySysMonitor does one thing with minimal resources: temperature and CPU in one icon, meant to run all day.

## License

[MIT](LICENSE). This project is not affiliated with Microsoft.
