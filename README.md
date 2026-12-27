# GammaNut

Switch your NVIDIA color settings with a hotkey. Set up to ten profiles of brightness, contrast, gamma, digital
vibrance and hue, then jump between them from any game, a keyboard or a stream deck.

GammaNut is one small file for Windows 10 and 11. There is no installer.

![GammaNut window](docs/window.png)

## Get started

1. Download `GammaNut.zip` from Releases and extract it to a folder you will keep.
2. Run `GammaNut.exe`. Windows may say it does not recognize the app, because the file is not signed. Choose
   **More info**, then **Run anyway**.
3. Choose **Add profile**, give it a name and a hotkey, and move the sliders. Every change shows at once and saves
   itself.

| Default hotkey | What it does |
| --- | --- |
| Ctrl+Alt+1 to Ctrl+Alt+0 | Switch to profile 1 to 10 |
| Ctrl+Alt+Z | Switch back to the previous profile |
| Ctrl+Alt+Backspace | Return to the NVIDIA defaults |

You can change all of them. Any key works with Ctrl, Alt or Win. Keys that type nothing, such as F1 to F24 and the
number pad, also work on their own.

**Stream deck:** add a Hotkey action for the same keys. F13 to F24 are a good choice because no keyboard shortcut
uses them. Pick them from the arrow beside the hotkey box, or click the box and press the stream deck button.

**Options** has the switch to start GammaNut when you sign in, and what the minimize and close buttons do.

## Share profiles

**Export** writes a plain text file that holds only names and numbers. **Import** adds profiles from such a file to
your free slots. It never replaces your own profiles.

An imported file cannot run anything. GammaNut reads it as text, accepts only a name and five kinds of number, and
checks each number against its slider's range. One unexpected line, and the whole file is refused. The code is in
[`SectionedText.cs`](src/Core/SectionedText.cs) and [`ProfileShare.cs`](src/Core/ProfileShare.cs).

## Good to know

- **The NVIDIA Control Panel sliders do not move.** Brightness, contrast and gamma go straight to the graphics
  card. If you changed them in the NVIDIA Control Panel or NVIDIA App before, set those to their defaults first.
- **HDR:** Windows may ignore brightness, contrast and gamma while HDR is on.
- **Laptops:** vibrance and hue work only on a screen that the NVIDIA card drives.
- **Streaming:** these settings act on the signal to your monitor, after capture, so viewers normally see the
  original colors.
- **Calibration:** a profile replaces a monitor calibration curve while it is active.
- **Game rules:** GammaNut does not touch games. It changes the monitor output, as the NVIDIA Control Panel does.
  Some games restrict visual tools, so check the rules where you play.

To remove GammaNut, turn off its sign-in switch, choose **Exit** in the tray menu, and delete its folder and
`%APPDATA%\GammaNut`.

## Build it yourself

Double-click `build.cmd`. It uses the C# compiler that comes with Windows. With the .NET SDK you can also run
`dotnet build GammaNut.csproj -c Release` and `dotnet test tests/GammaNut.Tests.csproj`.

| Folder | Contents |
| --- | --- |
| `src/Core` | Profiles, switching, file formats and the curve. No Windows or NVIDIA code. |
| `src/Driver` | NVAPI for vibrance and hue, and the Windows call for the curve |
| `src/App` | Window, tray icon and hotkeys |
| `tests` | Tests for `src/Core`, including a damaged-file test for imports |

## License

MIT. GammaNut is not made or endorsed by NVIDIA or Elgato. Their names are trademarks of their owners.
