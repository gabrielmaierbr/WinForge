<p align="center">
  <img src="assets/logo.png" alt="WinForge" width="96" />
</p>

<h1 align="center">WinForge</h1>

<p align="center">
  Build a customized <b>Windows 11 ISO</b> and finish setting up the computer after installation — offline, no cloud services.
</p>

<p align="center">
  <a href="https://github.com/gabrielmaierbr/WinForge/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/gabrielmaierbr/WinForge?label=download"></a>
  <img alt="Platform" src="https://img.shields.io/badge/platform-Windows%2010%20%7C%2011%20x64-0078D4">
  <img alt=".NET" src="https://img.shields.io/badge/.NET-10-512BD4">
  <a href="LICENSE"><img alt="License" src="https://img.shields.io/github/license/gabrielmaierbr/WinForge"></a>
</p>

<p align="center">
  <img src="assets/screenshots/home.png" alt="WinForge Studio home screen" width="860" />
</p>

WinForge is made of three desktop apps:

| App | What it does |
|---|---|
| **WinForge Studio** | Builds the `autounattend.xml` (language, users, personalization, security, debloat, domain) and creates a new ISO from the official Microsoft ISO, bundling the installers, wallpapers and driver backups you choose. It can also write the ISO to a USB drive. |
| **WinForge Setup Center** | Travels inside the ISO and opens on the first sign-in to the new Windows: installs runtimes, offers to restore drivers, installs your apps, then shows a panel for network, domain, users, printers, power and diagnostics. |
| **WinForge Drivers** | Standalone tool to back up a computer's drivers before formatting it and reinstall them afterwards. |

> The original ISO is never modified. Every change to Windows is optional, starts unchecked and asks for confirmation.

The interface is available in **English**, **Spanish** and **Brazilian Portuguese**. It follows the Windows display language on first run, and you can switch at any time with the language button next to the update button in the title bar.

## Download

Get the `.zip` of the latest version from **[Releases](https://github.com/gabrielmaierbr/WinForge/releases)**, extract it to a folder and run `WinForge Studio.exe`.

```
WinForge Studio.exe
Tools\
  WinForge SetupCenter.exe   (goes inside the ISO)
  WinForge Drivers.exe       (driver backup and restore)
  oscdimg.exe                (builds the ISO)
```

Studio checks for new versions when it starts (button next to the title). One click downloads the release zip, verifies the SHA-256 published by GitHub, replaces the files and reopens already updated. If the folder is not writable, it opens the download page instead.

## How it works

1. **Source ISO** — pick the official Windows ISO; editions, languages and architecture are detected.
2. **Windows and language** — language, keyboard, region, computer name, time zone and, optionally, joining a domain during setup.
3. **Users** — Microsoft account, local account, or users defined now.
4. **Personalization** — File Explorer, taskbar, colors, keyboard and wallpapers (desktop and lock screen, from a file or a URL).
5. **Security and system** — options that change protection (always unchecked, with a warning) and the power plan.
6. **Debloat** — selective removal of built-in Windows apps; nothing comes checked.
7. **Apps** — a library of programs (downloaded now with their official installer, hash verified) plus installers from your own folder.
8. **Drivers** — back up this computer's drivers and, if you want, carry the backup inside the ISO.
9. **Review** and **Build ISO** — check the answer file (or export only the XML), build the new ISO and save the project.
10. **USB drive** — optional: write the ISO to a USB drive.

<table>
  <tr>
    <td><img src="assets/screenshots/personalization.png" alt="Personalization" /></td>
    <td><img src="assets/screenshots/security.png" alt="Security and system" /></td>
  </tr>
  <tr>
    <td align="center"><sub>Personalization</sub></td>
    <td align="center"><sub>Security and system</sub></td>
  </tr>
  <tr>
    <td><img src="assets/screenshots/debloat.png" alt="Debloat" /></td>
    <td><img src="assets/screenshots/apps.png" alt="Apps library" /></td>
  </tr>
  <tr>
    <td align="center"><sub>Debloat</sub></td>
    <td align="center"><sub>Apps library</sub></td>
  </tr>
</table>

### After Windows is installed

Setup Center runs in this order: runtimes → offer to restore drivers → library apps → installers from your folder. Then its panel lets you set DNS and a static IP, join a domain, rename the computer, create users, add printers and network drives, adjust power, Remote Desktop and proxy, check Windows Update, verify the settings applied by the ISO, export a report and save a configuration profile to repeat on other computers.

<table>
  <tr>
    <td><img src="assets/screenshots/setupcenter-queue.png" alt="Setup Center installing apps" /></td>
    <td><img src="assets/screenshots/setupcenter-panel.png" alt="Setup Center verification panel" /></td>
  </tr>
  <tr>
    <td align="center"><sub>Installing apps (demo mode)</sub></td>
    <td align="center"><sub>Checking what the ISO applied</sub></td>
  </tr>
</table>

## Security and privacy

- No telemetry. The only automatic request is the check for the latest version on GitHub Releases.
- Passwords are never saved in the project or in logs. When Windows requires a password inside the ISO (predefined users or joining a domain), Studio warns you.
- External processes are started with separate arguments (no shell command lines are built).
- Drivers: only backup and restore of packages you exported; nothing is downloaded from the internet. A tampered package is rejected.

## Requirements

- Windows 10/11 x64 to run Studio; the target ISO is Windows 11 x64.
- Free space of about twice the ISO size to build the new image.
- To build from source: [.NET 10 SDK](https://dotnet.microsoft.com/download).

## Building

```powershell
dotnet build WinForge.slnx
dotnet test WinForge.slnx
.\build.bat
```

`build.bat` compiles, runs the tests and produces the executables in `dist\` and the release zip in `release\`. Setup Center and Drivers accept `--demo` to show their screens without installing anything.

## Project structure

| Project | Role |
|---|---|
| `WinForge.Core` | Models, catalogs, validation and translations (no Windows dependency) |
| `WinForge.Unattend` | Generates `autounattend.xml` and the scripts |
| `WinForge.Application` | Install queue, reports, drivers, profiles, updates |
| `WinForge.Windows` | Windows integration (APIs, PowerShell, winget, pnputil) |
| `WinForge.Deployment` | Reading and building the ISO |
| `WinForge.Studio` | Main app (WPF UI) |
| `WinForge.SetupCenter` | Post-install setup and panel (WPF UI) |
| `WinForge.Drivers` | Standalone driver tool (WPF UI) |

## License

Copyright (C) 2026 gabrielmaierbr

WinForge is free software under the **[GNU General Public License v3.0](LICENSE)**: you may use, study, modify and redistribute it, including in companies, as long as distributed modified versions are also GPL v3 with their source code available. It may not be turned into closed-source software.
