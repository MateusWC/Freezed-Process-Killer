# Freezed Process Killer

<img src="docs/logo.png" alt="App icon" width="72" align="right">

A small Windows utility that keeps an eye on one process and closes it when its window stops responding. I built the first version as a WinForms tool for game sessions; the current code is a WPF rewrite on .NET 10.

![Freezed Process Killer, dark theme](docs/preview-responsive.png)

## What it does

- Watches a process by name or PID. You can type it, pick it from the running apps list, or choose an `.exe` file.
- Can wait for a process that is not running yet, which is handy for games and repeated test runs.
- Closes the process tree after it has been unresponsive for a set number of seconds (1 to 300, default 10). A short busy period resets the timer.
- Shows CPU, memory, threads, handles, window title, and uptime while monitoring.
- Keeps a local activity log with the reason for each event.
- Optional restart after a kill, dark and light themes, a tray icon, and single-instance behavior.

| Waiting for a process | Light theme |
| --- | --- |
| ![Waiting for a process](docs/preview-waiting.png) | ![Light theme](docs/preview-light.png) |

| Process picker |
| --- |
| ![Process picker](docs/preview-picker.png) |

## How it detects a frozen window

Windows doesn't expose a "process stopped responding" event. Task Manager polls for the same reason, and so does this app. About once per second it sends a harmless `WM_NULL` message to the target's visible top-level windows and waits up to two seconds for an answer. It also checks the shell's `IsHungAppWindow` flag.

If a window doesn't answer, a timer starts. Any answer resets it, so the process has to stay stuck continuously. When the timer reaches your timeout, the process tree is terminated. A healthy application answers in microseconds, so the probe costs almost nothing.

![Hang detected and process terminated](docs/preview-toast.png)

## Requirements

- Windows 10 version 1809 or later, or Windows 11 (x64).
- .NET 10 SDK to build from source.
- .NET 10 Desktop Runtime if you run a framework-dependent build.

## Build

```powershell
dotnet build FreezedProcessKiller.sln -c Release
dotnet run --project src/FreezedProcessKiller/FreezedProcessKiller.csproj
```

For a self-contained build that does not need a separate runtime:

```powershell
dotnet publish src/FreezedProcessKiller/FreezedProcessKiller.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

The output goes to `src/FreezedProcessKiller/bin/Release/net10.0-windows/win-x64/publish/`.

The repository has a `Directory.Build.props` that disables the .NET workload resolver. The app uses no workloads, and skipping the resolver avoids build errors on machines with incomplete SDK manifests.

## Using it

1. Enter a process name (`chrome`), a PID (`4820`), or pick a running app with the search button. The folder button fills the name from an `.exe` file.
2. Turn on **Wait for process to start** if the process may not be open yet.
3. Set how long it may stay unresponsive before being closed (**Close after**).
4. Optionally turn on **Restart after kill**. The executable is reopened, but its original command-line arguments are not restored.
5. Click **Start monitoring**. The main panel shows the current state, live metrics, hang progress, and the activity log.
6. **Stop monitoring** detaches without touching the process.

Closing the window keeps the app in the tray by default. Turn off **Keep running in tray on close** if you prefer the process to exit when the window closes.

### Settings and history

Everything is stored locally in `%AppData%\FreezedProcessKiller\`:

| File | Contents |
| --- | --- |
| `settings.json` | Target, timeout, wait/restart/notification behavior, and theme |
| `history.json` | Last 200 activity entries |
| `error.log` | Only written if the app hits an unexpected error |

Use **Open data folder** in the footer to get there. **Clear** removes the activity history.

## Known limitations

- Responsiveness is read from **visible windows**. Background processes and services without a window are watched for existence but are not killed; the app warns about this.
- Processes running at a higher integrity level may deny metrics or termination. Run the app as administrator if you need to manage elevated programs.
- UWP apps whose windows are hosted by `ApplicationFrameHost`, and some exclusive-fullscreen games, can report the wrong window ownership.
- If several processes share a name, the first one with a visible window is attached. The activity log records the real PID.
- Waiting matches by **process name**, not by executable path. If a launcher starts a child process with a different name, use the child's name.
- Restart uses only the executable path. Arguments and environment-specific options are not preserved.
- Notifications appear as an in-app toast when the window is visible, or as a tray balloon when it is hidden.
- The executable is unsigned, so Windows SmartScreen may warn on first launch.

## Project layout

```
FreezedProcessKiller.sln
src/
  FreezedProcessKiller/
    Models/          Settings, monitor state, activity entries
    Services/        Monitor loop, probe, termination, metrics, stores, theme, tray
    ViewModels/      Main window and process picker view models
    Themes/          Palettes, typography, buttons, inputs, scrolling, icons
    Views/           Sidebar, process summary, activity, footer panels
    Infrastructure/  MVVM helpers, converters, Win32 interop
    MainWindow.xaml
    ProcessPickerWindow.xaml
docs/                Screenshots and app icon
```

The original WinForms prototype is still in the git history if you want to look at it. It is not part of the current solution.

## License

Apache License 2.0. See [LICENSE](LICENSE).

## Author

**MateusWC** - [github.com/MateusWC](https://github.com/MateusWC)
