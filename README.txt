Link Player - WPF (.NET Framework 4.8) - FULL
-----------------------------------------------

How to open
- Open LinkPlayer.sln in Visual Studio 2022
- Build and Run (Target .NET Framework 4.8).

Features implemented
- 5 audio channels with manual on/off toggles.
- Each channel can have multiple streaming links (primary + backups). On failure, the app automatically rotates to the next link and will loop back to the first when all fail.
- Configurable retry seconds on main window.
- Scheduling per channel (multiple Start-End entries, format HH:mm-HH:mm).
- Automatic playback for scheduled times (automatic has priority unless user manually stops).
- Settings are saved in config.json (application folder).
- Option to enable/disable "Start with Windows" (writes to HKCU Run registry key).

Notes about codecs & HLS (.m3u8)
- Playback uses Windows Media Foundation via MediaPlayer. Support for modern formats (HLS .m3u8, AAC, certain codecs) depends on Windows support and installed codecs.
- If you need guaranteed HLS support without relying on OS codecs, integrating a library like FFmpeg or libVLC would be necessary (but that violates the "no external player" constraint).

Limitations & suggestions
- Media failure detection uses MediaFailed; some streams that appear stuck may not trigger failure. We can add heartbeat checks or buffer monitoring for more robust detection.
- The UI is intentionally simple and modern-looking; you can expand it (logs, history, icons) as needed.
- If you want a single EXE installer or signed binary, we can add an installer project later.

If you want me to adjust anything (icons, translations, installer, or add robust HLS support), tell me and I will update the project.
