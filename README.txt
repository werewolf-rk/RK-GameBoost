RK GameBoost 1.1  |  Portable Windows app
========================================
Windows 11 x64 with .NET Framework 4.8. Open the standalone RK GameBoost executable
normally. No installation, network access, administrator launch or typing is needed.
This is a new, unsigned build. Do not disable Windows protections to run it.

Getting ready
-------------
1. Save work, finish updates and recordings, and close any running game.
2. Select a profile. "Keep all launchers" is the default. "BlueStacks / standalone"
   makes known launchers eligible to close. "Steam + EA" protects both for A Way Out.
   Switching profiles resets checkmarks to the suggested selection.
3. Choose Select apps > Suggested apps, All eligible apps, or Microsoft & Windows apps. Click individual app rows to change the selection. Close selected asks for confirmation.
   This sends a normal window-close request to the supported apps in this session.
   The list groups processes. Some tray apps have no window or simply minimize.
4. Results checks again for roughly 15 seconds while the app remains open.
   "Still open" means an original instance remains. "New processes" means the
   original instances were replaced between scans. "Reappeared" means a group
   disappeared and came back, or a service changed its host PID. A parent is a
   clue about what launched a process, and does not prove what caused a restart.
5. For leftovers, prefer the application's Exit or Quit command in the system tray.
   Select remaining, or choose individual rows, then Force close only if needed.
   It ends the selected eligible instances immediately after a second review.
   Unsaved work can be lost and calls or transfers can be interrupted. Office
   documents, Mendeley, OBS and other work apps are excluded from forced exit.
6. Services is optional. Only five recognized service names with matching hosts
   are eligible. The two launchers require a compatible preset and a closed client.
   Select a single service and choose Stop once. Confirm the exact service.
   Windows may ask to run its Service Controller. Cancel if you are unsure.
   Some services may be busy, have dependencies or restart. A manual start type
   still allows apps to request a service. Stopping a launcher service may affect
   downloads, sign-in or game startup until the launcher starts it again.
7. Exit RK GameBoost and launch the game yourself. Nothing is automatically reopened.

What is scanned
---------------
Apps lists recognized desktop and Microsoft Store programs in the current session. The updated recognized list covers Office, Copilot, Edge, OneDrive, Phone Link, Xbox, Microsoft Store, Photos, Widgets, Teams, media apps, desktop tools and common third-party apps. Xbox / Microsoft Store and Rockstar game profiles protect their launchers. Shared hosts (including WebView2), Windows shell components, Windows Update, Defender, Office Click-to-Run, drivers, and unknown programs remain view-only. Some optional apps with a background-only process may require a manual exit; force-close is only available for eligible reviewed apps. All processes
shows processes visible to Windows, including view-only system and unknown apps.
Background only shows processes in this session without a main window, excluding
identified service hosts and RK GameBoost. Services lists active non-driver services
and any installed optional services even when stopped. Hover over rows for details.
Some paths, processor times and other details can be unavailable without elevation.
The CPU sample is brief. RAM working sets can include shared pages. Changes in
available RAM include unrelated activity. No FPS gain is guaranteed.

RK GameBoost never changes service startup types, registry values, power plans, security
settings, drivers or scheduled tasks. It never starts games, installs a watcher,
writes a scan log or sends process information over the network. No automatic
cleanup happens in the background after exit. Windows and apps can restart their
own processes. Refresh to check again.

Building the included C# source
-------------------------------
Extract the whole source archive. Open Windows PowerShell in the extracted folder.
The icon file is included. The following command builds the portable app.

& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:work\RKGameBoost.ico /out:RKGameBoost.exe RKGameBoost.cs

Optional development checks
---------------------------
Checks uses simulated rows to test protections and render four tabs and a small
window in work. It also queries process and service visibility without changes.
ExitChecks uses only its own temporary fixture windows. No service stops are tested.

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:exe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:work\RKGameBoost.ico /out:work\Checks.exe /main:RKGameBoost.Check RKGameBoost.cs work\Checks.cs
& .\work\Checks.exe
& $csc /nologo /target:exe /platform:x64 /optimize+ /r:System.Drawing.dll /r:System.Windows.Forms.dll /out:work\RKGameBoostFixture.exe /main:RKGameBoost.Fixture RKGameBoost.cs work\ExitChecks.cs
& .\work\RKGameBoostFixture.exe


