# RK GameBoost

A portable Windows 11 utility for reviewing and closing optional background apps before gaming. Developed as an open-source project under the **werewolf-rk** identity.

## What it does

- Lists running applications and services with CPU and memory information.
- Suggests optional apps to close while protecting recognized game launchers and important work apps.
- Supports Steam, EA, Xbox, Rockstar and standalone/BlueStacks gaming scenarios.
- Reviews selected actions before requesting normal application exit or optional force-close.
- Checks whether selected applications exit, survive or restart.
- Runs without a background watcher, registry tweaks or changes to service startup types.

## Requirements

Windows 11 x64 with .NET Framework 4.8. No third-party package installation is required.

## Build

From the project root, open Windows PowerShell and run:

```powershell
.\build.ps1
```

The application is created as `RKGameBoost.exe`. If PowerShell execution policies block the script, use the manual compiler command in [the detailed guide](README.txt) rather than disabling system protections.

## Use safely

1. Save your work and ensure downloads, recordings and updates have finished.
2. Launch the app and choose the game profile you need.
3. Review the optional applications selected before closing them.
4. Use normal exit first. Forced closure can interrupt operations or lose unsaved work.
5. Stop an optional service only if you understand the consequences and have closed dependent apps.
6. Exit RK GameBoost and start your game.

No FPS increase is guaranteed. This utility is not affiliated with Microsoft, Steam, BlueStacks, or the other listed software vendors. Builds are unsigned; do not disable security controls just to run them.

For detailed usage and optional Windows test instructions, see [README.txt](README.txt).

## Contributing

Bug reports, reproducible performance measurements, compatibility reports, documentation improvements and carefully reviewed code contributions are welcome. Please describe your Windows version, game profile and steps to reproduce. Do not include private process paths, usernames, or personal data in reports.

Priorities include expanding tests, improving accessibility and validating app compatibility while preserving the safety checks. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE).
