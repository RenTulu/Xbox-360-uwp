# Neo360

Neo360 is a game frontend for Xbox Dev Mode. It is a launcher, not an emulator. Pick a game and it opens that game in an installed emulator such as RetroArch.

This project is early. It does not include games, BIOS files, firmware, or box art. You supply your own legally dumped files from a folder you pick or from a USB drive.

## What it does

- Boots with an original green-orb animation and an original synthesized boot sound. The name Neo360 glows out of the orb, then the Metro-style home screen fades in.
- Settings can turn the boot sound off, change volume, pick a custom `.wav` or `.mp3` from a folder or USB drive, or reset to the built-in sound.
- Tabs: home, games, music, video, settings. Music and video are separate. Theme folders are documented in `docs/THEMES.md`. My Media uses the same category list and carousel as My Games. It plays local movies, videos, and music, and it can load an M3U or M3U8 playlist and an optional XMLTV guide that you provide. Neo360 includes no channels or playlists. Home has a my games tile. Games opens the same My Games view: a vertical category list and a box-art carousel. Categories are All Games, Recently Played, Pinned, each console that has games, and each emulator. Up, down, LB, and RB change the category. Left and right move the covers. Custom icons can be placed in LocalState\icons. Settings covers themes, boot, library, emulators, controls, and about. Controller only: D-pad or stick, A, B, Y, LB, RB. No cursor.
- Scans chosen folders and USB drives for NES, SNES, N64, Game Boy, GBA, Genesis, PlayStation, PS2, PSP, GameCube, Wii, Switch, arcade, and similar files. System is detected from the extension and the folder name.
- Launches a game from the frontend:
  - RetroArch UWP URI with the system core and ROM path, and `launchOnExit=neo360:` so closing RetroArch returns here.
  - Standalone Xbox emulators, using the same URI form RetroPass uses: XBSX2 for PS2, DuckStation for PS1, PPSSPP for PSP, and Dolphin for GameCube and Wii.
  - Nintendo Switch uses Jadyx, the Eden Xbox port: `jadyx:?game=<path>&launchOnExit=neo360:`. If that link cannot start the game, Neo360 opens Jadyx and says the game must be picked inside Eden.
  - Each system can use RetroArch, its standalone emulator, or file launch. Change that in settings, including the Jadyx package family name.
  - PS2 defaults to XBSX2. If XBSX2 is not installed, Neo360 says so.
  - Switch emulation needs an Xbox Series X|S and your own keys and firmware. Neo360 shows that note and still tries the launch.
  - The older file launch Dreamland uses, `LaunchFileAsync` with a package family name, is still available.
  - If the emulator is missing or the launch fails, Neo360 shows a message instead of failing silently.
- Scrapes box art in the background from libretro thumbnails, with optional ScreenScraper using account details you type in settings. No credentials are built in.
- Uses local images next to a game or in a `media` folder first, then cached art, then a generated title tile.
- Saves recent and pinned games in LocalState.

## Controls

- A: select or launch
- B: back, or cancel a scrape
- Y: pin a game, or scrape the open game again
- LB / RB: change tabs
- Settings can turn the boot animation and UI sounds off

## Install with Device Portal

1. Download the latest `Neo360-x64` artifact from GitHub Actions and unzip it.
2. On the Xbox, open Dev Home and note the Device Portal address.
3. On a phone or another device on the same network, open that address in a browser.
4. If asked, trust the console certificate prompt, then sign in with the Device Portal user name and password.
5. Open **Apps** or the add/install page. Choose `Neo360_1.0.x.0_x64.msix`.
6. Enable the option to select dependency packages and add every file in `Dependencies\x64`, including VCLibs.
7. Install `Neo360.cer` if Device Portal asks for the certificate.
8. Launch Neo360 from Dev Home.

The package identity is still `Neo360.Frontend`, so this build updates the existing Neo360 install. If Device Portal refuses the update, uninstall the previous package first. Each CI build signs with a new certificate, and the package version increases on every run.

## Settings you will likely change

- Choose add folders. The folder browser lists LocalState, USB drives, and drive letters. A opens a folder, X or Y ticks it, and Start adds every ticked folder. Settings can rescan or remove each saved folder.
- For each system, choose RetroArch, the standalone emulator, or file launch. PS2 defaults to XBSX2. Switch defaults to Jadyx. Set the package family name when a launch needs it, including Jadyx.
- RetroArch cores default to common libretro cores. Change the core from the system tile in settings if your RetroArch install uses a different DLL.
- ScreenScraper stays off until you enter your own user name, password, developer id, and developer password.

## Build

GitHub Actions builds the x64 package on every push and pull request. Unit tests and an installed-package smoke test must pass before the package artifact is published. The smoke test writes screenshots as the `Neo360-Screenshots` artifact. The owner installs the `Neo360-x64` artifact; a PC is not required to use the app.

## Legal

Neo360 ships no Microsoft keys, firmware, dashboard files, or copyrighted games or artwork. Cover art is downloaded only when you ask it to scrape, and only for games already in your library.
