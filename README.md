# Neo360

Neo360 is a game frontend for Xbox Dev Mode. It is a launcher, not an emulator. Pick a game and it opens that game in an installed emulator such as RetroArch.

This project is early. It does not include games, BIOS files, firmware, or box art. You supply your own legally dumped files from a folder you pick or from a USB drive.

## What it does

- Boots with an original green-orb animation and an original synthesized boot sound. The name Neo360 glows out of the orb, then the Metro-style home screen fades in.
- Settings can turn the boot sound off, change volume, pick a custom `.wav` or `.mp3` from a folder or USB drive, or reset to the built-in sound.
- Tabs: home, games, apps, settings. Controller only: D-pad or stick, A, B, Y, LB, RB. No cursor.
- Scans chosen folders and USB drives for NES, SNES, N64, Game Boy, GBA, Genesis, PlayStation, PSP, arcade, and similar files. System is detected from the extension and the folder name.
- Launches a game from the frontend:
  - Default: RetroArch UWP URI with the system core and ROM path, and `launchOnExit=neo360:` so closing RetroArch returns here.
  - Fallback: the same file launch Dreamland uses, `LaunchFileAsync` with a package family name.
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
5. Open **Apps** or the add/install page. Choose the `.msix` (or `.appx`).
6. Enable the option to select dependency packages and add every file in `Dependencies\x64`, including VCLibs.
7. Install `Neo360.cer` if Device Portal asks for the certificate.
8. Launch Neo360 from Dev Home.

If an update is refused, uninstall the previous Neo360 package first. The package version increases on every CI build.

## Settings you will likely change

- Add the folder that holds your games.
- For each system, leave launch mode on RetroArch, or switch it to file launch and set the emulator package family name.
- RetroArch cores default to common libretro cores. Change the core from the system tile in settings if your RetroArch install uses a different DLL.
- ScreenScraper stays off until you enter your own user name, password, developer id, and developer password.

## Build

GitHub Actions builds the x64 package on every push and pull request. The owner installs that artifact; a PC is not required to use the app.

## Legal

Neo360 ships no Microsoft keys, firmware, dashboard files, or copyrighted games or artwork. Cover art is downloaded only when you ask it to scrape, and only for games already in your library.
