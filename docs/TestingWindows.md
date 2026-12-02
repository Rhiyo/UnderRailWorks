# Testing on Windows

UnderRailWorks is built and tested on Linux, and its Windows route has been tested with Microsoft's .NET Framework
and XNA inside Wine, but not yet on a real Windows PC. If you have Windows and UnderRail (Steam or GOG), these steps
check everything that only a real Windows PC can show. It takes about 20 minutes. Every step says what a pass looks
like; on a failure, note the step and send the files it names.

**You need:** Windows 10 or 11 (64-bit), UnderRail 1.3.1.2, and a save you don't mind copying (steps 9-11 only read
and copy saves; back up `Documents\My Games\Underrail\Saves` first if you like).

**Where the logs are:** in the game folder's `UnderRailWorks` folder (`UnderRailWorks.log`, `UnderRailLauncher.log`),
and `UnderRailWorks.start.log` in the game folder itself if the start files had a problem.

## Install

1. **Download** the release zip with your browser and extract it with Explorer (right-click, "Extract All"). Don't
   click "Unblock" in the file's properties: testing the normal download is the point.
   *Pass:* Windows Security removes nothing (Windows Security, Protection history).
2. **Copy** what's inside the extracted folder into the UnderRail folder, beside `underrail.exe`: the `UnderRailWorks`
   folder and the three start files `underrail.exe.config`, `UnderRailWorks.Start.dll` and `mscoree.dll`.
   (Steam: right-click UnderRail, Manage, Browse local files. GOG Galaxy: the game's settings, Manage installation,
   Show folder.)
   *Pass:* all three start files are still there a minute later (no antivirus quarantine).

## First start

3. **Start the game** as usual, from Steam or GOG.
   *Pass:* within about 15 seconds the main menu appears with a **Mods** button, and the version line at the bottom
   says UnderRailWorks. No SmartScreen, .NET or "install .NET" window.
   *On failure:* `UnderRailWorks.start.log`, `UnderRailLauncher.log`, and Event Viewer, Windows Logs, Application:
   errors from ".NET Runtime" or "Application Error".
4. **Task Manager**, Details tab, while the game runs.
   *Pass:* `underrail.exe`, `UnderRailLauncher.exe` and `UnderrailSteamHost.exe` are listed; Steam (or GOG Galaxy)
   shows the game as running.
5. **Which start route Windows used**: open Windows PowerShell **(x86)** (Start menu: "Windows PowerShell (x86)") and
   run:
   ```powershell
   (Get-Process underrail).Modules | ? ModuleName -match 'mscoree|clr' | select FileName
   ```
   *Pass:* `mscoree.dll` comes from `C:\Windows\SysWOW64` and `clr.dll` is listed. Send the output either way.
6. **The log header:** open `UnderRailWorks\UnderRailWorks.log`.
   *Pass:* it says Windows (not Wine), "64-bit FNA mode" with D3D11, and `helper: InitSteam -> 1` (Steam) or
   `helper: GalaxyInit -> 1` (GOG). Send the file.

## Playing

7. **Overlay:** press Shift+Tab (Steam) or Shift+Tab (GOG Galaxy's overlay, if on).
   *Pass:* the overlay opens over the game.
8. **Five minutes of play** with Windows display scaling at 125-150 % if you can: load or start a game, change the
   resolution in Options, switch windowed / fullscreen, right-drag the camera, listen for music, read a few dialogs and
   item descriptions.
   *Pass:* the picture isn't stretched or blurry, the cursor is where it should be, text looks as in the unmodded game.
   *On failure:* a screenshot and `UnderRailWorks.log`.
9. **Save** (a new save slot), then quit from the game's menu.
   *Pass:* all three processes from step 4 are gone within 5 seconds, and Steam / GOG shows the game stopped.

## Saves in the unmodded game

10. **Play without Works:** move `underrail.exe.config` out of the game folder first, then `UnderRailWorks.Start.dll`
    and `mscoree.dll`. Start the game and load the save from step 9.
    *Pass:* it loads and plays, and your settings are as before.
    *On failure:* that save's folder (`Documents\My Games\Underrail\Saves\<name>`) and
    `Documents\My Games\Underrail\config.dat`.
11. **Back again:** make a new save in the unmodded game, put the three start files back, start, and load both saves.
    *Pass:* both load with Works.

## Stopping and uninstalling

12. Start the game, then press **Stop** in Steam (or end it from GOG Galaxy).
    *Pass:* the game window closes and no `UnderRailLauncher.exe` is left in Task Manager.
13. **The patcher:** double-click `UnderRailWorks\UnderRailWorks-Patcher.exe`.
    *Pass:* a console window that says it installed, without asking for administrator rights. (A "Windows protected
    your PC" prompt is expected for a new unsigned program: send a screenshot either way.)
    Then open a Command Prompt in that folder and run `UnderRailWorks-Patcher.exe --uninstall`.
    *Pass:* the start files and the `UnderRailWorks` folder are gone (it may say two files are still in use: they go
    when the window closes), and the game starts unmodded.

## If you can

14. **A path with spaces and non-English letters:** a Steam library in a folder like `D:\Spiele Übung\`. Repeat step 3.
15. **GOG under Program Files:** if your GOG copy is in `C:\Program Files (x86)`, repeat step 3 and send the output of
    `icacls "<the game folder>"`. If Works says it can't write there, that's the expected message; say whether the
    fix it suggests works.

Thank you! Report on GitHub (Issues) with the step numbers, your Windows version, Steam or GOG, and the files
above.
