# LabSync Master PC

Windows desktop app for the **Mother station** (Master PC) of LabSync. It runs on the
teacher's control PC, listens on the local network for LabSync agent PCs, and lets the
teacher lock / unlock the machines of their active scheduled laboratory.

Repository: <https://github.com/DevOkss/LabsyncMaster>

---

## Features

| Area | Detail |
| --- | --- |
| Two sign-in modes | Local **Administrator** password (full console control) and **Teacher** account (backend login, limited to the active scheduled lab). |
| Teacher scope | Only **Lock My Lab** / **Unlock My Lab**. The target set is recomputed from the backend schedule before every command, so a teacher can never touch a PC outside their active lab. |
| Administrator tools | Lock/Unlock/Restart/Shutdown/Get Info for every client, admin password sync, network settings (port + shared secret), change password, teacher account list, check for updates. |
| Configuration | `labsync-master.env` file next to the executable (server URL, update channel). No recompilation needed to point at a different backend. |
| Auto-update | Checks the GitHub releases API, downloads the release zip, stages it and replaces the installed files, then restarts. |
| Branding | Embedded LabSync logo and application icon (no loose asset files to lose). |

---

## Project layout

```
LabsyncMaster/
├─ LabsyncMaster.sln
├─ build.ps1                 # build + package + installer
├─ build-release.ps1         # version bump + build + GitHub release
├─ installer/
│  └─ LabsyncMasterSetup.iss # Inno Setup script (per-user install)
├─ lib/
│  └─ Newtonsoft.Json.dll    # vendored so a clone builds without NuGet restore
├─ labsync-lan/              # shared LAN protocol library (crypto + messages)
└─ LabsyncMaster/
   ├─ MasterLoginForm.cs     # administrator / teacher sign-in screen
   ├─ MasterForm.cs          # console (client grid, command log, toolbar)
   ├─ MasterTheme.cs         # colours, fonts, logo/icon loading, rounded cards
   ├─ MasterEnv.cs           # env file parser + MasterConfig accessors
   ├─ MasterUpdater.cs       # GitHub release check, download, self-update
   ├─ MasterApiClient.cs     # backend API client
   ├─ LanHostServer.cs        # LAN listener (host side of the protocol)
   ├─ Resources/             # logo.png + icon.ico (embedded resources)
   └─ labsync-master.env     # runtime configuration
```

---

## Build

Requirements: Visual Studio 2022 (MSBuild), .NET Framework 4.8, Inno Setup 6 (optional, for the installer).

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

Outputs:

- `LabsyncMaster\bin\Release\LabsyncMaster.exe`
- `dist\LabsyncMaster-Release.zip` (portable package)
- `installer\Output\LabsyncMasterSetup-<version>.exe`

## Release (version bump + GitHub release)

```powershell
powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 1.1.0
```

The script bumps `AssemblyInfo.cs`, `App.config`, `labsync-master.env` and the installer
script, builds both artifacts, commits, tags `vX.Y.Z`, pushes and creates the GitHub release
with the zip + setup attached.

---

## Configuration (`labsync-master.env`)

The file lives next to `LabsyncMaster.exe` (per-user install:
`%LocalAppData%\Programs\LabsyncMaster\labsync-master.env`).

| Key | Default | Purpose |
| --- | --- | --- |
| `ServerBaseUrl` | `https://labsync.devokss.online` | Backend API root (no trailing slash). |
| `MasterVersion` | assembly version | Version reported to the update check. |
| `GitHubOwner` | `DevOkss` | Repository owner for release checks. |
| `GitHubRepo` | `LabsyncMaster` | Repository name for release checks. |
| `GitHubApiBase` | `https://api.github.com` | GitHub API root. |
| `GitHubToken` | *(empty)* | Optional token, only needed for private repos / rate limits. |
| `UpdateCheckOnStartup` | `true` | Check for updates when the console starts. |
| `UpdateCheckIntervalHours` | `6` | Minimum hours between automatic checks. |

Precedence: **process environment variable → `labsync-master.env` → `LabsyncMaster.exe.config` → built-in default.**

Lines starting with `#` or `;` are comments; values may be quoted. The installer ships the
file with `onlyifdoesntexist`, so reinstalling never overwrites a deployment's local values.

---

## Backend endpoints used

| Method | Endpoint | Purpose |
| --- | --- | --- |
| `POST` | `/api/master/login` | Teacher sign-in, returns a Sanctum token. |
| `GET` | `/api/master/context` | Active schedule (laboratories) for the signed-in teacher. |
| `POST` | `/api/master/logout` | Revokes the teacher token. |

All requests send `Accept: application/json` so Laravel returns JSON validation errors
instead of an HTML redirect.

---

## LAN protocol

`labsync-lan` holds the shared crypto and message contracts used by both the Master PC and
the agent app (`DevOkss/LABSYNC-AGENT`). The copy in this repository is identical to the one
in the agent repository — **keep both in sync** when the protocol changes.

Master PC settings (port + shared secret) are stored per user in
`%LocalAppData%\LABSYNC\master-settings.json`, with the secret protected by DPAPI.
