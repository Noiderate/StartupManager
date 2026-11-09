# Startup Manager

A tiny, free, open-source Windows app that shows you **everything** set to launch when you log in or boot — and lets you turn any of it off, safely and reversibly.

![Main view](screenshots/main-view.png)

## Why not just use Task Manager?

Windows' built-in Task Manager has a "Startup apps" tab, so you might wonder why you'd need a separate tool. The short answer: **Task Manager only looks in two places.**

It reads:
- The registry `Run` / `RunOnce` keys (`HKCU` and `HKLM`)
- The Startup folder shortcuts (`shell:startup` and `shell:common startup`)

That's it. It does **not** read **Task Scheduler**, which is one of the most common ways apps launch themselves at login — precisely because it's invisible to the one tool most people check. On a typical Windows PC, dozens of tasks are configured with an "At log on" trigger: OneDrive's update launcher, hardware vendor tools (Samsung Magician, AMD utilities), peripheral/RGB control software, Office background maintenance tasks, and more. None of it shows up in Task Manager. You'd only find it by opening Task Scheduler itself and manually hunting through hundreds of entries — or by running a tool like this one.

Startup Manager scans all of it in one list:

| Source | Task Manager | Startup Manager |
|---|:---:|:---:|
| Registry `Run` / `RunOnce` (current user) | ✅ | ✅ |
| Registry `Run` / `RunOnce` (all users, 64-bit) | ✅ | ✅ |
| Registry `Run` / `RunOnce` (all users, 32-bit / Wow6432Node) | ⚠️ inconsistent | ✅ |
| Startup folder shortcuts | ✅ | ✅ |
| **Task Scheduler tasks that trigger "At log on"** | ❌ | ✅ |
| Full literal command / path shown | ⚠️ often just a name | ✅ |

On the machine this was built and tested on, Startup Manager found **33 real startup entries** — Task Manager's equivalent list only ever shows a subset of the registry/folder ones.

## Features

- **One list, everything in it** — registry Run keys, Startup folder shortcuts, and logon-triggered Scheduled Tasks, merged together.
- **Reversible by design** — disabling an item backs up its original registry value (or safely relocates its shortcut file) so re-enabling restores it exactly. Nothing is permanently deleted.
- **Security-aware warnings** — entries that look like antivirus, VPN, or anti-cheat software (Windows Defender, GlobalProtect, Riot Vanguard, etc.) are highlighted and require an extra confirmation before you disable them.
- **Search/filter** to quickly find an entry by name or command.
- **No installer, no background service, no telemetry, no network access at all.** It's one .exe that reads your startup configuration when you open it and changes it only when you click a button.
- **~25 KB.** It opens instantly because it isn't bundling a runtime — it uses the .NET Framework that's already built into Windows.

## Screenshots

**Full list, maximized:**

![Full list](screenshots/full-list-maximized.png)

**Searching for an entry:**

![Search](screenshots/search-demo.png)

**Disabling an entry** (status flips to "Disabled", and the original registry value is safely backed up):

![Disable](screenshots/disable-demo.png)

**Re-enabling it** restores it exactly as it was:

![Enable](screenshots/enable-demo.png)

## How to use it

1. Download `StartupManager.exe` (see [Download](#download) below) and run it. No installation needed.
2. Browse the list. Each row shows:
   - **Status** — Enabled or Disabled
   - **Name** — the entry's name
   - **Command / Path** — exactly what will run
   - **Scope** — Current User, All Users, or the account a scheduled task runs as
   - **Source Location** — where it's configured (registry key, folder, or Task Scheduler path)
3. Rows shaded light orange are flagged as security/VPN/anti-cheat-related — think twice before disabling these.
4. Select a row and click **Disable / Enable** to toggle it. You'll get a confirmation prompt for flagged items.
5. Click **Open Location** to jump to the Registry Editor, File Explorer, or Task Scheduler to inspect an entry further.
6. Click **Refresh** any time to re-scan.

### A note on permissions

Entries scoped to "Current User" can be toggled freely. Entries scoped to "All Users" live in `HKLM` and require Administrator privileges to change — if you try to toggle one without elevation, Startup Manager will tell you to re-launch it as Administrator (right-click → **Run as administrator**).

## What it intentionally does NOT do

This is a transparency tool, not a one-click "optimize my PC" button:

- It doesn't delete anything permanently — disabling always leaves a way back.
- It doesn't touch Windows Services, browser extensions, or deep system hooks (AppInit_DLLs, Image File Execution Options, etc.) — those are outside the scope of "startup apps" and better left to dedicated tools like Sysinternals Autoruns if you need that level of depth.
- It doesn't rate, score, or auto-recommend what to disable. You decide; it just shows you the truth and makes the change reversible.
- It never phones home. There is no network code in this app at all.

## Download

Grab the latest `StartupManager.exe` from the [Releases](../../releases) page.

## Build from source

No Visual Studio or .NET SDK required — it builds with the C# compiler already included in Windows:

```powershell
git clone <this-repo-url>
cd StartupManager
.\build.ps1
```

This produces `StartupManager.exe` directly via `csc.exe` (ships with every Windows install under `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`).

## License

MIT — do whatever you want with it, no warranty.
