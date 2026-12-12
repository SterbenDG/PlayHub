# PlayHub — Lightweight Native Windows Game Launcher

PlayHub is a fast, native Windows WPF game launcher designed to organize all your games and launchers (Steam, Epic Games, GOG, CurseForge, and local shortcuts) in one sleek, customizable interface — with zero bloat and zero background console windows.

## Features

- **Automatic Library Discovery, Desktop Organizer & Live Watching**
  - Automatically discovers installed games from **Steam** (`libraryfolders.vdf` & `appmanifest_*.acf`), **Epic Games**, **GOG Galaxy**, **Xbox / Game Pass** (`XboxGames`), **Ubisoft Connect**, **EA App / Origin**, and **Riot Games**.
  - **Auto-Organize Desktop:** automatically detects game & launcher shortcuts (`.lnk` / `.url`) on your Desktop and moves them cleanly into `Desktop\Games` and `Desktop\Launchers` (leaving normal apps untouched), both during setup and in real time when new games are installed (plus optional UAC import for `Public\Desktop`).
  - Scans `Desktop\Games`, `Desktop\Launchers`, plus your own **custom games & folders** (`+ Add` or **Drag & Drop**).
  - Live `FileSystemWatcher` updates the grid automatically when you install or add new games.
  - Filters out redistributables, runtimes, DLC manifests, and duplicates automatically.
- **High-Resolution Icons, Posters & Auto-Cover Fetch**
  - Native WPF `IconBitmapDecoder` + `128x128` executable icon extraction (zero static/noise artifacts on GOG/modern icons).
  - Toggle between **Icons Grid** and **Posters / Covers** (loads Steam `librarycache`, local store covers, and automatically fetches missing vertical covers in the background).
  - **Drag & Drop Images:** drop any `.png` / `.jpg` / `.ico` onto a card to update its icon or poster immediately.
- **Playtime Tracking, Tags & System Tray**
  - Tracks total **Playtime** across all games/stores and sorts by `A-Z`, `★ First`, `Recent`, and `Most Played`.
  - **Custom Tags / Collections:** organize games into `#Co-op`, `#RPG`, `#Backlog`, or custom tags with quick filter pills.
  - **System Tray & Auto-Minimize:** minimizes cleanly to the tray when launching a game and restores automatically when you finish playing.
  - **Profile Backup & GitHub Auto-Updates:** 1-click `.zip` export/import of settings, favorites, tags, stats, and custom covers, plus built-in update checks against GitHub Releases.
- **Deep Customization (`⚙ Customize`)**
  - **6 Built-in Themes:** Midnight Purple, Cyber Neon, Crimson Ember, Emerald Matrix, Oceanic Blue, Nordic Light.
  - **Custom Accent Colors**, **Card Size** (`Compact`, `Medium`, `Large`), **Corner Style** (`Sharp`, `Rounded`, `Pill`), and **Window Transparency / Wallpaper Background**.
  - **Sort Modes:** `A-Z`, `★ First`, `Recent`, and `Most Played`.
- **Per-Game Controls (Right-Click Menu)**
  - Launch / Run as Administrator
  - Add/Remove Favorites (`★`)
  - Smart **Show in Folder** (resolves Steam/Epic/CurseForge installation directories instead of `cmd.exe`)
  - **Rename...**, **Change Icon...**, **Change Poster / Cover...**, **Copy Target Path**, and **Hide from Library**
- **Keyboard Shortcuts**
  - `Ctrl+F` — Focus search bar
  - `Enter` — Launch the top search result
  - `Esc` — Close customization drawer / rename dialog / clear search

## Installation (Windows 10 / 11)

1. Download **`PlayHub_Setup.exe`** from the [Releases](https://github.com/SterbenDG/PlayHub/releases) page.
2. Run `PlayHub_Setup.exe` — no administrator privileges or extra runtimes required (uses built-in Windows .NET Framework 4.x).
3. To uninstall later, use **Windows Settings → Apps → Installed apps → PlayHub** or the Start Menu **Uninstall PlayHub** shortcut.

## Building from Source

Requires Windows with .NET Framework 4.x (`csc.exe` included with Windows):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs:
- `release\PlayHub.exe`
- `release\PlayHub_Setup.exe` (single-file standalone installer)

## License

Licensed under the [MIT License](LICENSE). Copyright © 2026 Sterben.
