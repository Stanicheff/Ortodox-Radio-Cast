# Ortodox-Radio-Cast AI DJ  
# Orthodox Radio Cast AI DJ

Orthodox-Radio-Cast-DJ-Edition/Orthodox-Radio-Cast-DJ-Edition.rar

**Orthodox Radio Cast** is a Windows radio studio for mixing music and broadcasting a live station from one app. It includes two DJ decks, a local audio mixer, a built-in MP3 streaming server, and a listener page with a music-reactive visualizer.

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

1. Download and extract the complete Windows package. Keep the executable, `NAudio.dll`, and `tools` folder together.
2. Run `OrthodoxRadioCast.exe` or `Start-Orthodox-Radio-Cast.cmd`.
3. Add music, load tracks into Deck A and Deck B, then use **ON AIR** to broadcast and **APP / HEADPHONES** to control local monitoring.
4. Click **START AI DJ** to automate two-deck mixing. Add ad audio and set its interval if you want scheduled breaks.
5. Open the listener page at `http://localhost:8000/`.

To make the station available outside your computer, configure your router and firewall to allow inbound TCP port 8000.

## Supported audio

MP3, WAV, WMA, AAC, M4A, and AIFF.

## Build from source

Open `Orthodox-Radio-Cast.csproj` in Visual Studio or run `Build-Orthodox-Radio-Cast.cmd` on Windows with .NET Framework build tools installed.

## Third-party components

The package includes NAudio and the LAME MP3 encoder. See `THIRD-PARTY-NOTICES.txt` and the `licenses` folder for notices and license texts.
