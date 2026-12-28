# Orthodox Radio Cast AI DJ

**Orthodox Radio Cast** is a Windows radio studio for mixing music and broadcasting a live station from one app. It includes two DJ decks, a local audio mixer, a built-in MP3 streaming server, and a listener page with a music-reactive visualizer.

## Download

### Windows 10 and Windows 11

**Version 1.2.4.0 (portable ZIP, 25 MB)**

**[Download Orthodox Radio Cast for Windows 10 / 11](https://github.com/Stanicheff/Ortodox-Radio-Cast/raw/main/Orthodox-Radio-Cast-DJ-Edition/Orthodox-Radio-Cast-DJ-Edition.zip)**

1. Extract the whole zip into a folder and keep all files together (the app, `NAudio.dll`, and the `tools` and `licenses` folders).
2. Double-click `OrthodoxRadioCast.exe` (or `Start-Orthodox-Radio-Cast.cmd`).
3. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. The app is not code-signed, so Windows may warn once.
4. If Windows Firewall asks when the listener server starts, allow access so listeners can reach your station (default port 8000).

The mixer, MP3 encoder, YouTube-to-MP3 tool and listener server are included. No extra software is needed.

### Windows 8 and Windows 8.1

**Version 1.2.4.0 (single-file EXE installer, 25 MB)**

**[Download Orthodox Radio Cast for Windows 8 / 8.1](https://github.com/Stanicheff/Ortodox-Radio-Cast/raw/main/Orthodox-Radio-Cast-DJ-Edition/windows8_version_OrthodoxRadioCast.exe)**

Double-click the installer and click **INSTALL**. It needs no administrator rights, installs for your Windows account only, adds Desktop and Start Menu shortcuts, and starts the app. It needs .NET Framework 4.5 or newer (included with Windows 8 and 8.1). Windows RT (ARM) is not supported.

### Listeners on other devices

The station computer hosts the listener page. On the station PC open `http://localhost:8000/`. On the same home network open `http://station-computer-ip:8000/` in any browser. Internet Explorer 11 and older devices get a simple player automatically; add `/lite` to the address for the simple player in any browser.

Full instructions, including AI DJ, sound effects, microphone, listener chat, multiple stations and the listener YouTube-to-MP3 panel, are in `Orthodox-Radio-Cast-Quick-Start.txt` inside the download.

## Features

- **Two independent decks** with local monitoring and on-air controls. Each deck can play locally, go on air, or do both.
- **Crossfader and deck levels** for balancing the two decks in the local mix and listener stream.
- **AI DJ mode** that estimates each track’s tempo and loudness, selects a compatible next track, and blends across decks with an adaptive 8–16 second transition.
- **Ad breaks** from your own audio files, with a configurable interval and optional AI timing that varies the schedule and waits for a track boundary.
- **Hot cues, seek controls, microphone input, and audio effects.**
- **Selectable Windows playback device** for local monitoring.
- **Built-in listener page** with an MP3 player, current track information, listener count, M3U playlist, and visualizer.

AI DJ uses local track analysis to guide selection and transitions; it does not require an online AI service.

## Quick start

1. Download and extract the complete Windows zip (see [Download](#download)). Keep the executable, `NAudio.dll`, and the `tools` and `licenses` folders together.
2. Run `OrthodoxRadioCast.exe` or `Start-Orthodox-Radio-Cast.cmd`.
3. Add music, load tracks into the decks, then use **ON AIR** to broadcast and **APP / HEADPHONES** to control local monitoring.
4. Click **AI DJ SPIRIT** to start automatic mixing. Add ad audio under ADVERTISEMENTS and set up AI AD if you want scheduled breaks.
5. Open the listener page at `http://localhost:8000/`.

To make the station available outside your computer, configure your router and firewall to allow inbound TCP port 8000.

## Supported audio

MP3, WAV, WMA, AAC, M4A, and AIFF.

## Build from source

Open `Orthodox-Radio-Cast.csproj` in Visual Studio or run `Build-Orthodox-Radio-Cast.cmd` on Windows with .NET Framework build tools installed.

## Third-party components

The package includes NAudio and the LAME MP3 encoder. See `THIRD-PARTY-NOTICES.txt` and the `licenses` folder for notices and license texts.
