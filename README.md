# Orthodox Radio Cast AI DJ

**Orthodox Radio Cast** is a Windows radio studio for mixing music and broadcasting a live station from one app. It combines a four-deck DJ mixer, an automatic AI DJ, a master sound processor, a built-in MP3 streaming server, live video broadcasting to YouTube with sound-reactive visuals and Bible verses, and a listener page with live chat, song requests, uploads, YouTube to MP3, a live poll and web admin remote control. A local diagnostics log records app actions, freezes and crashes for troubleshooting.

**Website:** [https://stanicheff.github.io/Ortodox-Radio-Cast/](https://stanicheff.github.io/Ortodox-Radio-Cast/)

**Microsoft Store:** [https://apps.microsoft.com/detail/9P0KKZJHQ748](https://apps.microsoft.com/detail/9P0KKZJHQ748)

**Owner and developer:** George Georgiev, software engineer — [georgigeorgievwm@gmail.com](mailto:georgigeorgievwm@gmail.com) · +44 7476282070

## Download

### Windows 10 and Windows 11

**Version 1.2.17.0 (portable ZIP, 25 MB)**

**[Download Orthodox Radio Cast for Windows 10 / 11](https://github.com/Stanicheff/Ortodox-Radio-Cast/raw/main/Orthodox-Radio-Cast-DJ-Edition/Orthodox-Radio-Cast-DJ-Edition.zip)**

1. Extract the whole zip into a folder and keep all files together (the app, `NAudio.dll`, and the `tools` and `licenses` folders).
2. Double-click `OrthodoxRadioCast.exe` (or `Start-Orthodox-Radio-Cast.cmd`).
3. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**. The app is not code-signed, so Windows may warn once.
4. If Windows Firewall asks when the listener server starts, allow access so listeners can reach your station (default port 8000).

The mixer, MP3 encoder, YouTube-to-MP3 tool, video broadcaster and listener server are included. No extra software is needed.

### Microsoft Store

**[Orthodox Radio Cast on the Microsoft Store](https://apps.microsoft.com/detail/9P0KKZJHQ748)**

The app is also published on the Microsoft Store for Windows 10 and 11, listed as "Orthodox Radio Cast". Install and updates are handled by the Store.

### Windows 8 and Windows 8.1

**Version 1.2.17.0 (single-file EXE installer, 25 MB)**

**[Download Orthodox Radio Cast for Windows 8 / 8.1](https://github.com/Stanicheff/Ortodox-Radio-Cast/raw/main/Orthodox-Radio-Cast-DJ-Edition/windows8_version_OrthodoxRadioCast.exe)**

Double-click the installer and click **INSTALL**. It needs no administrator rights, installs for your Windows account only, adds Desktop and Start Menu shortcuts, and starts the app. It needs .NET Framework 4.5 or newer (included with Windows 8 and 8.1). Windows RT (ARM) is not supported.

### Listeners on other devices

The station computer hosts the listener page. On the station PC open `http://localhost:8000/`. On the same home network open `http://station-computer-ip:8000/` in any browser. Internet Explorer 11 and older devices get a simple player automatically; add `/lite` to the address for the simple player in any browser.

Full instructions, including AI DJ, voice ads, sound effects, microphone, video broadcast, listener chat, multiple stations and the listener YouTube-to-MP3 panel, are in `Orthodox-Radio-Cast-Quick-Start.txt` inside the download.

## Features

### Four decks and mixer

- **Four decks (A, B, C, D)**, each with play/pause and stop, timeline seek, quick jump to a time, SET CUE / GO TO CUE, four HOT CUES per deck, BPM display, key control, beat SYNC, ECHO and FILTER.
- **Music library**: ADD MUSIC opens a menu to add individual songs or a whole folder, including every song in all of its subfolders, in one go. Dragging songs or folders onto the window works too, and songs already in the library are skipped.
- **Per-deck mixer strip**: level slider and three-band equalizer (LO, MID, HI) that steps through 0, +3, +6, -3 and -6 dB. Right-click a band to flatten it; RESET also clears the deck's EQ.
- **CROSSFADER A / B** and **CROSSFADER C / D**, each with a smooth equal-power blend, plus separate **OUTPUT 1**, **OUTPUT 2** and **ON-AIR** levels.
- **Separate local and on-air control** for every deck: ON AIR sends that deck to listeners, MONITOR controls what you hear on your Windows output (turn it off to keep broadcasting silently). Several decks can be on air at once, and ON AIR ALL puts the whole rig on air. MONITOR ALL mirrors every deck that is on air into your local output so you hear what listeners hear; it never starts a stopped deck, and a deck loaded later keeps its own MONITOR setting until it goes on air.
- **Selectable Windows playback device** (OUTPUT menu) for local monitor sound and headphone preview, plus an optional **second playback device** (OUTPUT 2 menu, or OFF) that plays the same local monitor sound at the same time (for example speakers and headphones). Two separate volume sliders, **OUTPUT 1** and **OUTPUT 2**, set the level of each local device independently.
- **AI LOCK per deck**: every deck has an AI LOCK button. Lit orange means the AI DJ may mix on that deck; switch a deck off to keep it for your own mixes. While the AI DJ is on air at least two decks stay locked so it can always mix without interrupting the stream.
- **Microphone input** with device selection (MIC INPUT), its own level (MIC LEVEL) and a MIC OFF AIR switch, independent of the music level.
- **Push to talk**: click PUSH TO TALK under MIC LEVEL and choose ALT, CTRL or SHIFT (or OFF for the MIC button only). Hold the key while the studio window is active and the microphone goes live; release the key and it stops. Switching to another window or minimizing also stops it. Push to talk never turns off a microphone started with the MIC button or the web admin page, and the chosen key is remembered.

### AI DJ SPIRIT

- **Automatic mixing** with no manual setup: once started, the AI DJ analyses the library in the background (beat grids and grid stability, musical key, loudness and energy, phrase structure, dynamics, drops, entry and outro cues) and looks ahead to prepare the next track.
- **Smart selection**: by tempo fit (including half/double-time), harmonic key compatibility, relative energy, recent play history and artist separation (an artist heard in the last few songs takes a rest before playing again). Before it chooses, the AI DJ looks ahead: it ranks the best candidates, checks how each one leads into the songs that could follow it, and picks the pair that flows best. In Club Mix it also shapes a gentle energy build-and-release arc across the songs between ad breaks, leaning toward songs with real drops while the arc climbs and calmer ones while it settles.
- **Crowd loves**: listeners tap **♥ LOVE THIS SONG** on the listener page for the song on air. Each listener counts once per song and the likes are remembered between shows in `track-loves.tsv` next to the ListenerUploads folder. The AI DJ status line shows `· ♥ N` next to loved songs, popular songs get a small selection boost, and when a song reaches three loves the chat room cheers it.
- **Listener requests**: when listeners request a song from the listening page and it is in the DJ library, the AI DJ plays the oldest request next (picked from the list or typed by title). The request leaves the booth list the moment the song starts on air, the status line marks it `(REQUEST)`, and the chat room cheers the listener.
- **Listener poll songs**: the status line marks a poll pick with `(POLL)`, and when a voted poll song comes on air the chat room announces the poll winner with its votes.
- **Fair requests**: each listener can keep up to three requests waiting, asking twice for the same song is gently refused, and the listener page shows how many requests are waiting in the booth.
- **Uses all four decks**: the AI DJ rotates through decks A, B, C and D and prepares the next idle deck before the transition, so you can keep previewing other tracks on the remaining decks. It mixes only on decks whose **AI LOCK** is on.
- **Automated mix settings**: it chooses its own transition and mixing parameters for each mix (transition length, phrase length of 4, 8 or 16 bars, energy preference, tempo range up to ±6%, key lock, beat sync, bass handover, filter sweeps, echo tails, drop punches and gain trims) and adapts them to the material. Short tracks, distant keys, dense midrange or incompatible tempos get shorter, more conservative handovers.
- **AI mixer EQ**: the AI DJ drives each deck's LO, MID and HI equalizer live during every transition (for example a bass and mid/high swap, a filter-and-EQ sweep, an echo send with a darker tail, or a low/high punch on a drop) and applies a gentle track-aware trim while a song plays alone. The EQ buttons show the AI DJ's live values read-only on its decks. Advertisements always stay flat and clean.
- **Rules for hard material**: tracks with uncertain or drifting beats get short natural-speed handovers instead of forced beat sync, and the AI DJ avoids random mid-song drops.
- **Ad breaks**: add spots under ADVERTISEMENTS. With AI AD ON the AI DJ plays ads after the chosen minimum/maximum number of songs and waits for a track boundary; turn AI AD off to use a fixed interval in minutes. Music fades out before an advertisement and the AI DJ returns to music afterwards. STOP AI DJ hands control back to the decks without cutting playback; a transition already in progress is allowed to finish.
- **Runs locally**: the analysis is an estimate, not human musical judgment, so unusual rhythms, live recordings and changing tempos get conservative handovers. The first run re-analyses the library and caches the results. No online AI service is needed.

### Voice advertisements (VOICE AD)

- **Text-to-speech ad builder**: click VOICE AD to create an advertisement with any installed Windows broadcaster voice, give it a name and a script, click PREVIEW to listen, then CREATE AD to add it to the ADVERTISEMENTS list and the AI DJ rotation.
- **15 broadcast styles or CUSTOM**: presets from NATURAL and CLASSIC RADIO HOST to DEEP MALE ANNOUNCER, HYPE DJ, NEWS ANCHOR, MOVIE TRAILER, CARTOON FUN and INTIMATE. Moving SPEED (-4 slow to +4 fast) or PITCH (-5 deep to +5 high) fine-tunes a preset and switches it to CUSTOM, or pick CUSTOM to set everything yourself.
- **Fine sound controls**: SPEED, PITCH, VOLUME (50-100%), PAUSES (NATURAL, SHORT, LONG, DRAMATIC) and NORMALISE LOUDNESS to even the finished ad next to your songs. A live estimate shows the approximate length before you create the ad.
- **Ready-made scripts and more voices**: pick a template above the script box (STATION ID, AD BREAK INTRO, AD BREAK OUTRO, COMING UP NEXT, SHOW PROMO, SONG REQUEST PROMO, EVENING COMPANY); `{station}` becomes your station name. GET MORE VOICES... opens Windows Settings > Time & language > Speech to add extra voices, which appear in the list the next time you open VOICE AD. The last used voice, style and settings are remembered.

### Master Sound Studio (EFFECTS)

- **Live processing on both buses**: every change applies to local headphones and the on-air stream, with separate processing for each.
- **AUTO - AI music calibration**: listens to the unprocessed audio separately for headphones and broadcast (and uses the AI DJ's cached track analysis) and gradually adapts gentle EQ corrections, restrained harmonics, mono-safe stereo width and light compression to the music. Already-compressed masters keep their dynamics, silence causes no noise boost, and tone calibration holds during AI DJ crossfades so it does not fight the deck bass handover. Works with manual deck playback too.
- **6-band equalizer**: Sub 55 Hz, Bass 130 Hz, Body 350 Hz, Mid 1 kHz, Presence 2.6 kHz and Treble 6.5 kHz, each with up to 9 dB of boost or cut.
- **Enhancement**: enable the enhancer, set its Master Amount, and adjust Harmonic Warmth, Vocal Clarity and Air / Sparkle independently.
- **3D + Bass**: enable 3D sound and adjust Stereo Width, 3D Depth and Bass Punch. Width favours upper frequencies and narrows low-frequency stereo information; depth adds short stereo ambience while preserving the mono sum; Bass Punch adds low-frequency body and harmonics without a separate sub-bass oscillator.
- **Dynamics**: stereo-linked broadcast compressor with selectable amount; peak protection always stays active.
- **Presets**: Natural, Broadcast, Deep Bass, Wide Ambient, Vocal Clarity and Soft Listening. **BYPASS** compares the original sound without losing settings, **RESET FLAT** clears the processing, and **DONE** saves your changes for that station. Advertisements and the microphone use clean, conservative voice processing without stereo widening or bass enhancement. Effects never alter the song files.

### Video broadcast (VIDEO BROADCAST)

- **Live video to YouTube or any RTMP service**: click **VIDEO BROADCAST**, check the RTMP server address (YouTube Live's `rtmp://a.rtmp.youtube.com/live2` is already filled in) and paste your stream key, then click START VIDEO. The button changes to STOP VIDEO and the status shows LIVE with the bitrate and running time. The stream key is saved in your station settings for next time.
- **Sound-reactive visualizer**: the video shows the app logo and ORTHODOX RADIO CAST top left, an ON AIR badge top right, the name of your radio station, NOW PLAYING with the song on air, and a background in the style of the listener page (dark blue glow, gold rings and crosses). A 72-band equalizer follows the rhythm of the music with falling peak caps and a reflection, and twelve Orthodox crosses circle the central cross and ring, brightening, growing and moving faster on every beat.
- **Bible verses in the video**: verse text with its reference (for example PSALM 23:1) appears on the left and right sides of the picture, in the middle of the frame above the station name. The verses change with the music: when a beat hits, one side shows and lights up its verse while the other side rests, and the verse stays in full view for about one and a half to two seconds before it fades away; the next beat after it has gone brings a new verse on the other side. Every verse is drawn in a new color picked at random (gold, warm white, sky blue, lavender, mint, rose, amber, cyan, pink, or pale green). The text stays upright and readable, and the circling crosses pass in front of it.
- **Built into the app**: the picture drawing, sound analysis, encoding and RTMP streaming are the app's own code; only the H.264 and AAC encoders built into Windows are used, so no OBS, ffmpeg or other software is needed.
- **Light on resources**: automatic settings of 1280x720 at 15 frames per second, H.264 video and AAC stereo audio at 128 kbps, about 1.2 Mbps upload. The broadcast uses about 40% of one CPU core and about 37 MB of memory, and nothing is recorded to disk.

### Stability and diagnostics

- **No more freezes**: the audio engine no longer holds the window's lock while it waits for a song to be read, and picking a BPM on a newly loaded song no longer pauses the window while the song is analyzed. This fixes the intermittent multi-second freezes when starting songs, seeking or during AI DJ transitions.
- **Diagnostics log**: the app keeps a detailed activity log at `%LOCALAPPDATA%\OrthodoxRadioCast\diagnostics-log.txt` (a second station keeps its own log in `OrthodoxRadioCast-2`, and so on). It records startup details (version, exe build time, Windows and .NET version), deck actions, volume and output changes, AI LOCK, ON AIR, AI DJ, video and microphone events, web admin commands, slow operations, window freezes (which part of the app was busy and for how long, and when the window responds again) and crashes. The file rotates to `diagnostics-log.old` when it passes 4 MB, and nothing is sent anywhere.

### Listener page, chat and uploads

- **Built-in streaming server** on port 8000 by default: the listener page is at `http://localhost:8000/`, the M3U playlist at `/radio.m3u`. The PORT box next to STATION accepts any port from 1024 to 65535 and APPLY switches a running server immediately. COPY M3U URL copies `http://localhost:8000/radio.m3u`.
- **Ready for large audiences**: the server was rebuilt for big listener counts and stress-tested on one PC with over 85,000 simultaneous listeners; 50,000 listeners received the full 128 kbps stream (about 20 MB of server memory). Listener connections use almost no threads or memory, audio is fanned out to listeners by a small pool of background workers so the live encoder is never delayed, large audiences are served in bigger network packets (about one second of extra stream delay), stalled connections are dropped automatically within seconds, and the connection queue accepts bursts of thousands of listeners. The listener page is cached and gzip-compressed, connections stay alive between requests, and the page, chat and status polling slow down while a tab is hidden or the chat is quiet, so large web crowds do not load the server. Your real audience limit is your internet upload speed (about 128 kbps per listener: 1,000 listeners need about 160 Mbps, 50,000 about 6.4 Gbps); audiences in the hundreds of thousands or millions need relays or a CDN in front of the station.
- **Listener page**: optimized music-reactive visualizer with a waveform ring, beat-reactive cross and light ripples, a SKIN button that switches the colors between NEON, PASCHA, AURORA, ROYAL and EMBER (remembered by the browser), START/STOP player with a large volume control, current song, listener count, M3U download and copy, live chat, song requests, a live poll, uploads and the YouTube converter. The visualizer lowers its quality automatically on slower computers and calms down for visitors who ask for reduced motion. When the AI DJ has planned the following song, the page shows **UP NEXT** under the current song, and **RECENTLY PLAYED** lists the songs heard earlier on both the full and the simple listener page. A **♥ LOVE THIS SONG** button lets listeners love the song on air and shows how many listeners love it.
- **Live chat room**: between 10 and 50 friendly participants join and leave through the day and talk about Orthodox Christian faith, the Church, prayer, the Liturgy, icons, fasting, the saints, the feasts and everyday Christian life. Listeners join with a username, send messages, ask faith questions, share prayer requests and exchange Paschal and Orthodox greetings. When a listener's requested song comes on air, the room cheers them by name, when a voted poll song comes on air, the room announces the poll winner with its votes, and when a song reaches three crowd loves the room cheers it.
- **Anti-spam cooldown**: after posting, every listener and every bot gets a random wait of 5 seconds to 2 minutes before posting again, and the chat shows how many seconds remain.
- **Web-aware chat bots**: they look up current news (Orthodox Times, BBC News for world, tech and science/health, NME for music events and releases, BBC Sport, plus date-sorted Bing News and Google News for specific topics) and answer with how recent the story is, the source and a link. Ask "latest Orthodox Christian news", "any tech news?", "what music events are coming up?", "more news" or "tell me more". For general knowledge they use Wikipedia and DuckDuckGo, and for music they answer questions about the track on air or about a named song or artist (who sings it, who wrote it, what album it is from, what it is about). If the internet is unavailable they fall back to built-in answers. No API key is needed. The app's own web and news lookups use Google Public DNS (8.8.8.8, backup 8.8.4.4) and switch automatically to DNS over HTTPS at 8.8.8.8 when the network blocks ordinary DNS, with the computer's normal DNS kept as a last fallback.
- **Chat memory**: each listener's name, visit count, favourite topics, prayer requests, the last headline and news category they heard, and anything they ask a bot to remember are stored per station in a small local `chat-memory.tsv` file next to the ListenerUploads folder under `%LOCALAPPDATA%`. Returning listeners get a personal welcome, and follow-ups like "tell me more" or "more news" continue the previous subject.
- **Song requests and live poll**: listeners use SEND REQUEST TO THE DJ to send requests straight to the booth and vote in the live poll set up in the app (LISTENER POLL & REQUESTS) or in the web admin page. Each listener can keep up to three requests waiting, and the page confirms how many requests are in the booth. Typed titles do not need to be exact: small typos or a partial song title still match the song in your library.
- **Listener uploads**: listeners upload music to the station with UPLOAD SONG FOR THE DJ. New files appear in the app's UPLOADS tab for review; test them on a deck, then accept or delete them.
- **YouTube to MP3 on the listener page**: a listener pastes a YouTube video link (youtube.com, youtu.be, music.youtube.com or Shorts) and presses CONVERT TO MP3 AND SEND TO THE DJ. The bundled `tools/x64/yt-dlp.exe` downloads the audio, converts it to a 192 kbps MP3 named after the video title and places it in the UPLOADS tab like a normal upload. Videos longer than 30 minutes, live streams and private or age-restricted videos are refused with a message. Needs internet access on the station PC and 64-bit Windows (the bundled yt-dlp.exe is 64-bit).
- **Web admin remote control**: create a login in the app (CREATE WEB ADMIN LOGIN) and sign in at `http://localhost:8000/admin`. Station Control gives you remote control of Decks, AI DJ, Master Levels, the live poll, the admin password and the station state from any browser.
- **Simple player for older devices**: Internet Explorer 11 on Windows 8/8.1, Windows Phone, Xbox, Surface Hub and HoloLens get a lightweight player with START and STOP buttons, large volume controls, now playing, listener count and M3U/direct MP3 links. Add `/lite` to use it in any browser, or `/?full=1` to force the full page.
- **Multiple stations on one PC**: start the app again to run several stations from the same computer. Windows are titled "Orthodox Radio Cast", "Orthodox Radio Cast 2", "Orthodox Radio Cast 3" and so on; each station has its own songs, ads, settings, listener uploads, chat memory and web admin login, and starts on the next free port (8001, 8002, ...). Settings are stored under `%LOCALAPPDATA%\OrthodoxRadioCast`, `OrthodoxRadioCast-2`, `OrthodoxRadioCast-3` and so on.

## Quick start

1. Download and extract the complete Windows zip (see [Download](#download)). Keep the executable, `NAudio.dll`, and the `tools` and `licenses` folders together.
2. Run `OrthodoxRadioCast.exe` or `Start-Orthodox-Radio-Cast.cmd`.
3. Add music with **ADD MUSIC** (pick songs or a whole folder with subfolders), load tracks into the decks, then use **ON AIR** to broadcast and **MONITOR** to control local monitoring.
4. Click **AI DJ SPIRIT** to start automatic mixing. Add ad audio under ADVERTISEMENTS and turn on AI AD if you want scheduled breaks.
5. Click **EFFECTS** to open the Master Sound Studio and try **AUTO - AI music calibration** or a preset such as Broadcast.
6. Click **START SERVER** and open the listener page at `http://localhost:8000/`.

To make the station available outside your computer, configure your router and firewall to allow inbound TCP port 8000 (or the port you chose). Keep the computer awake while broadcasting.

## Supported audio

MP3, WAV, WMA, AAC, M4A, and AIFF.

## Requirements

- Windows 10 or Windows 11 (x64) for the portable zip and Microsoft Store package, or Windows 8 / Windows 8.1 desktop (x86 or x64) for the single-file EXE installer.
- .NET Framework 4.5 or newer on Windows 8/8.1 (included with Windows 8 and 8.1).
- Internet access on the station computer for the chat bots' news and web lookups, the YouTube-to-MP3 converter and the live video broadcast; all other features work offline.
- 64-bit Windows for YouTube-to-MP3 (the bundled yt-dlp.exe is 64-bit).

## Build from source

Open `Orthodox-Radio-Cast.csproj` in Visual Studio or run `Build-Orthodox-Radio-Cast.cmd` on Windows with .NET Framework build tools installed.

## Third-party components

The package includes NAudio (MIT), the LAME MP3 encoder (LGPL 2) and yt-dlp (Unlicense). See `THIRD-PARTY-NOTICES.txt` and the `licenses` folder for notices and license texts.

## Contact

Orthodox Radio Cast DJ Edition is owned and developed by George Georgiev, software engineer. The app, the AI DJ, the streaming server and the website are the owner's own work.

- Email: [georgigeorgievwm@gmail.com](mailto:georgigeorgievwm@gmail.com)
- Phone: [+44 7476282070](tel:+447476282070)
- Website: [https://stanicheff.github.io/Ortodox-Radio-Cast/](https://stanicheff.github.io/Ortodox-Radio-Cast/)
