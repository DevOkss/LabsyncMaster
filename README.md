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
| Teacher scope | Lock/unlock, view screen, and share files only with the PCs of the **active scheduled laboratory** (bulk or right-click a single PC). The target set is recomputed from the backend schedule before every command, screen view, or file share, so a teacher can never touch a PC outside their active lab. |
| Administrator tools | Lock/Unlock/Restart/Shutdown/Get Info for every client, screen view, file sharing, admin password sync, network settings (port + shared secret), change password, teacher account list, check for updates. |
| Per-PC commands | Right-click a connected PC in the console grid to send **Lock / Unlock / Restart / Shutdown / Get Info** to that PC only, without affecting the rest of the lab. Restart/Shutdown ask for confirmation. |
| Screen view | Right-click a PC → **View Screen** opens a live view-only window (~2 fps, max 1024 px wide, JPEG). Only one viewer per PC (clicking again focuses it). Frames are accepted only from the PC's active stream; viewers close automatically if the PC disconnects or leaves the teacher's active lab. |
| Live monitor | Toolbar **Live Monitor** opens a modeless grid window with a live tile for every visible PC (administrator: all connected PCs; teacher: active lab PCs only). Tiles show display name, lock state, hostname and a live status, update as PCs join/leave/reconnect, and warn when no frames arrive. Opening Live Monitor closes single-PC viewers and vice versa, because the Master PC keeps one active screen stream per client. |
| File sharing | Toolbar **Share File to All** (teacher: **Share File to My Lab**) or right-click **Send File to This PC...** sends a file to every target PC with a progress dialog and cancel button (max 1 GB). Each client saves it to `Downloads\LabSync`, verifies SHA-256, sanitizes the filename, and de-duplicates names (`name (1).ext`). |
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
   ├─ MasterScreenViewerForm.cs # live screen viewer window (~2 fps JPEG)
   ├─ MasterScreenWallForm.cs # Live Monitor grid of all visible screens
   ├─ MasterFileShareForm.cs # file send progress + cancel dialog
   ├─ MasterTheme.cs         # colours, fonts, logo/icon loading, rounded cards
   ├─ MasterEnv.cs           # env file parser + MasterConfig accessors
   ├─ MasterUpdater.cs       # GitHub release check, download, self-update
   ├─ MasterApiClient.cs     # backend API client
   ├─ LanHostServer.cs        # LAN listener (commands, screen streams, file sends)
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

### Screen view & file sharing (requires updated agent)

On-demand messages added to `LanMessages.cs` / `LanMedia.cs`:

| Message | Direction | Payload |
| --- | --- | --- |
| `screen_start` / `screen_stop` | Master → agent | `TransferId` = stream id. Starts/stops screen capture on the agent. |
| `screen_frame` | agent → Master | `TransferId` (stream id), `FrameId`, `ChunkIndex`/`ChunkTotal`, `Payload` = base64 JPEG chunk. |
| `file_begin` | Master → agent | `TransferId`, `FileName`, `FileSize`, `ChunkTotal`. |
| `file_chunk` | Master → agent | `TransferId`, `ChunkIndex`/`ChunkTotal`, `Payload` = base64 chunk. |
| `file_end` | Master → agent | `TransferId`, `ChunkTotal`, `Sha256`. Agent replies with a `result` (`CommandId` = `TransferId`, `CommandType` = `file_share`). |
| `file_cancel` | Master → agent | `TransferId`. Agent deletes the partial file and sends no result. |

- Chunks are 32 KB raw (base64 inside the existing encrypted envelope stays under the 64 KB wire cap — do not raise `ChunkBytes` or `MaxWireBytes`).
- Screen frames: 2 fps, scaled to at most 1024 px wide, JPEG quality 50, max 4 MB per frame. Viewing is view-only; closing a viewer, removing a wall tile, or closing Live Monitor sends `screen_stop`; disconnects clear the server's stream state. The Master PC keeps one active screen stream per client, so Live Monitor and single-PC viewers are mutually exclusive: opening one closes the other.
- File limits: 1 GB per file, max 100,000 chunks; transferred sequentially per target PC with progress and cancellation. The agent saves to `%UserProfile%\Downloads\LabSync` with temp `.labsync-*.part` files, verifies SHA-256, and discards mismatches.
- Roles: Administrators can view/share with any connected PC, including the full Live Monitor; Teachers are limited to the PCs in their active scheduled laboratory, revalidated before each screen start or file share. The Live Monitor only shows the teacher's active-lab PCs and updates as scope/clients change; viewers and wall tiles close when their PC leaves scope.
- **Backward compatibility:** older agents simply ignore the new message types; screen view and file sharing require deploying an agent build that includes `LanScreenStreamer.cs` and `LanFileReceiver.cs`.
