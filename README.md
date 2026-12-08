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

| App | What it does |
|---|---|
| **WinForge Studio** | Builds the `autounattend.xml` and a new ISO from the official Microsoft ISO, with your apps, wallpapers and driver backups. Also backs up this computer's user data and writes the ISO to a USB drive. |
| **WinForge Setup Center** | Goes inside the ISO and runs on the first sign-in: installs apps, restores drivers and user data, then offers a panel for network, domain, users, printers, power and diagnostics. |
| **WinForge Drivers** | Backs up drivers and user data before formatting a computer and restores them afterwards. |

> The original ISO is never modified. Every change is optional and starts unchecked.

Available in **English**, **Spanish** and **Brazilian Portuguese**.

## Download

Get the `.zip` from **[Releases](https://github.com/gabrielmaierbr/WinForge/releases/latest)**, extract it and run `WinForge Studio.exe`. Setup Center, Drivers and `oscdimg.exe` live in the `Tools\` folder. Studio updates itself with one click (SHA-256 verified).

## How it works

1. **Source ISO** · 2. **Windows and language** · 3. **Users** · 4. **Personalization** · 5. **Security and system** · 6. **Debloat** · 7. **Apps** · 8. **Drivers** · 9. **User data** → **Review**, **Build ISO** and, optionally, **USB drive**.

Ready-made presets (privacy, gaming, developer's pick) fill the steps for you.

<table>
  <tr>
    <td><img src="assets/screenshots/personalization.png" alt="Personalization" /></td>
    <td><img src="assets/screenshots/security.png" alt="Security and system" /></td>
  </tr>
  <tr>
    <td><img src="assets/screenshots/debloat.png" alt="Debloat" /></td>
    <td><img src="assets/screenshots/apps.png" alt="Apps library" /></td>
  </tr>
  <tr>
    <td><img src="assets/screenshots/setupcenter-queue.png" alt="Setup Center installing apps" /></td>
    <td><img src="assets/screenshots/setupcenter-panel.png" alt="Setup Center verification" /></td>
  </tr>
</table>

## Security and privacy

- No telemetry; the only automatic request is the update check on GitHub Releases.
- Passwords and product keys are never saved in the project or in logs.
- Drivers come only from your own backups or Windows Update; tampered packages are rejected.

## Building

```powershell
dotnet build WinForge.slnx
dotnet test WinForge.slnx
.\build.bat
```

`build.bat` produces `dist\` and the release zip in `release\`. Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download). Setup Center and Drivers accept `--demo`; all apps accept `--lang en|es|pt`.

## License

Copyright (C) 2026 gabrielmaierbr — **[GNU GPL v3.0](LICENSE)**.
