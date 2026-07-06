# TaskbarDivider

A visual divider for the Windows 11 taskbar, implemented as the thing
Windows actually allows: a pinned executable that does nothing.

> **Project status: experimental / shelved** — on hold pending discovery
> of a better Windows 11 taskbar separator technique. The current
> implementation works and is usable day-to-day, but it is a workaround,
> not a real separator. See [The Challenge](#the-challenge) below.

## The problem

Windows 11 appears to expose **no supported API for true separators
between pinned taskbar items**. Pins are shortcuts to launchable things;
the shell offers no notion of an inert spacer, divider, or group
boundary in the pinned area.

## Current approach

TaskbarDivider is a best-effort *fake pinned app*: an exe whose entire
product is its icon — a thin, semi-transparent vertical hairline on a
fully transparent background — pinned between your app groups.

It exploits how the taskbar actually works: the running-indicator dot
and Alt-Tab entries track *windows*, not processes or pins. The normal
launch path never creates a window and exits in milliseconds, so:

- **no background process** after pinning
- **no running indicator** in normal use
- **no Alt-Tab entry** in normal use
- **transparent divider-style icon** (no box, no filled background)
- the `--pin` helper exists **only** to make Windows expose the
  "Pin to taskbar" action: it briefly holds an invisible window alive so
  a real taskbar button appears for you to right-click and pin
  (pinning a raw .exe from the file context menu is unreliable on
  Windows 11)

## Known limitations

- Still occupies a **real taskbar app slot** — same width as any app.
- The **hover highlight** cannot currently be avoided.
- The **pressed animation** on click cannot currently be avoided
  (a pin must target something launchable).
- Windows **icon/taskbar pin caching can be weird** — stale icons may
  linger until you unpin/repin or clear `%localappdata%\IconCache.db`.
- Pinning requires running once with `--pin`.
- **Multiple dividers** may require separate exe identities/paths
  (Windows treats one exe as one pin — copy the exe under different
  names and pin each).

## The Challenge

**Can you do better?**

We are looking for a solution that:

- works on stock Windows 11
- does not patch Explorer
- does not require ExplorerPatcher, StartAllBack, Start11, Windhawk, or
  a shell replacement
- does not require a background process after pinning
- produces something closer to a true separator between pinned taskbar
  icons

If you know a documented or well-understood undocumented technique,
please open an issue or pull request.

## Research summary

Current research suggests **all existing taskbar separator tools are
fake pinned executables, not real taskbar separators** — dummy exes (or
shortcuts to instantly-exiting commands) with divider-style icons,
occupying ordinary pin slots. Tools that go further (true spacing or
styling changes) do it by injecting into or restyling Explorer itself,
which this project deliberately avoids.

## Install / test

Requires the .NET 8 SDK on Windows 11 (Windows 10 works too).

```
cd D:\dev\TaskbarDivider
dotnet publish -c Release
copy /Y bin\Release\net8.0\win-x64\publish\TaskbarDivider.exe D:\dev\Tools\TaskbarDivider.exe
D:\dev\Tools\TaskbarDivider.exe --pin
```

Then:

1. A "Taskbar Divider" button appears on the taskbar (no window).
2. Right-click it → **Pin to taskbar**.
3. Right-click it again → **Close window**.
4. Drag the pinned divider wherever you want it.

The pin persists across reboots on its own (a pin is just a shortcut);
no startup entry and no running process are needed. Deploy the exe to a
permanent path before pinning — the pin points at the exe's location,
so pinning from a temp/publish folder breaks when the file moves.

## Folder layout

```
├── Program.cs           # instant exit by default; --pin = invisible-window helper
├── TaskbarDivider.csproj
├── taskbardivider.ico   # multi-size hairline icon (16/24/32/48/64/128/256)
├── make-icon.ps1        # regenerates the .ico
└── README.md
```

## Behavior notes

- `OutputType=WinExe` means the OS launches it under the Windows GUI
  subsystem: no console window, ever.
- The taskbar's running-indicator dot and Alt-Tab both track *windows*,
  not processes or pins. The default launch path never creates a window
  and exits in milliseconds, so the pinned divider never gets a dot and
  never appears in Alt-Tab.
- `--pin` mode holds one top-level window alive that is fully
  transparent (layered, alpha 0), click-through, parked off-screen, and
  never takes focus — just enough for Windows to show a real taskbar
  button you can right-click and pin. It idles at 0% CPU (blocked in
  `GetMessage`), is single-instance via a named mutex, and exits when
  you pick "Close window". While it runs it does appear in Alt-Tab;
  that goes away once you close it.

## Regenerating the icon

```
powershell -ExecutionPolicy Bypass -File .\make-icon.ps1
```

Then rebuild. The drawing constants (line width %, height %, color,
alpha) are at the top of `New-DividerPng` in `make-icon.ps1`. The
current design is a ~6%-wide soft light-gray hairline at ~82% alpha —
clearly visible on dark taskbars, subtle on light ones.

## License

[MIT](LICENSE)
