<p align="center"><img src="docs/cover.jpg" alt="CMR Home Video" width="360"></p>

# CMR Anime MKV Manager

A Windows desktop tool for organizing anime in Plex. Preview episode names, set audio and subtitle defaults, and add cover art without re-encoding your video.

**[Download v3.5.2 for Windows](docs/CMR-Anime-Manager-v3.5.2.zip?raw=true)** · [Full guide](START-HERE.txt) · [Source](Source/)

The ZIP includes the unsigned executable, instructions and C# source. Version 3.5.2 adds **Choose files** and **Ctrl+O** for selecting individual MKVs.

## First scan

1. Install [MKVToolNix](https://mkvtoolnix.download/downloads.html#windows) on Windows with [.NET Framework 4.8](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48).
2. Extract the ZIP and run **CMR-Anime-Manager.exe**. If prompted, select your MKVToolNix installation under **Tools folder**.
3. Pick **Audio → Inspect only**. Press **Ctrl+O** and select a test episode. Hold Ctrl to select several files or Shift to select a range.
4. Choose your settings, scan again and review **Before / after**. Close playback and check free space before using **Apply selected**.

## What you can change

| Task | How it works |
| --- | --- |
| Audio | Set English or Japanese as default when the app identifies both main tracks. Check ambiguous language tags manually. |
| Subtitles | Pair English audio with signs and songs or Japanese audio with full English dialogue. Forced flags are independent. |
| Filenames | Format explicit episode numbers, add an optional [CMR] prefix and update internal titles independently. |
| Artwork | Embed a cover or create a matching external PNG. Verified removal and recovery are available. |
| Collection checks | Find episode gaps, repeated numbers and identical files. Export the scan to CSV. |
| Optional TMDB lookup | Match movies, seasons and specials. Fetch titles, posters and stills. Review uncertain matches by TMDB ID. |

For example, with season 1 and the prefix enabled, `Night Train - E03 - The Signal.mkv` becomes `[CMR] Night Train - S01E03 - The Signal.mkv`.

## Before editing a library

- Start with a copy. The app infers languages from metadata. Plex playback settings may override file defaults.
- Each edited MKV may need space for a full backup. Keep the hidden or visible **.CMR-Backups** directory and its records together. Use **Undo preview → Restore selected** for matching versions.
- External subtitles and existing images keep their original filenames. Review them after renaming.
- Online mode starts off. Enter your own key or read token under **TMDB → Connection**. Lookups send queries, years, IDs and artwork requests to TMDB. Video files stay local. Never post credentials in issues.

## Build and verification

Run [Source/Build.cmd](Source/Build.cmd) on Windows with the .NET Framework 4.8 compiler available. It writes `Source/CMR-Rebuilt.exe`. MKVToolNix is a separate runtime requirement. MediaInfo CLI is optional.

The packaged file picker and folder workflows were tested under Mono. Native Windows behavior and live TMDB access still need verification.

SHA-256 for the v3.5.2 ZIP

```text
e0b120dc45ac498584a2f04af40b95c3d0db7ae551d649e1a0610b77b7cbae0b
```

<img src="docs/TMDB.png" alt="TMDB" width="110">

This product uses the TMDB API but is not endorsed or certified by TMDB.
