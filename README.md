<img src="docs/icon.png" width="96" height="96" alt="">

# GammaNut

Switch your NVIDIA color settings with a hotkey. Set up to ten profiles of brightness, contrast, gamma, digital
vibrance and hue, then jump between them from any game, a keyboard or a stream deck.

GammaNut is one small file for Windows 10 and 11. There is no installer. It needs an NVIDIA graphics card with its
driver installed, and does not start without one.

![GammaNut window](docs/window.png)

## Get started

1. Download the zip from the [latest release](https://github.com/The-Mouser/GammaNut/releases/latest) and extract it to a
   folder you will keep.
2. Run `GammaNut.exe`. Windows may say it does not recognize the app, because the file is not signed. Choose
   **More info**, then **Run anyway**.
3. Choose **Add profile**, give it a name and a hotkey, and move the sliders. Every change shows on screen at once as
   a preview.
4. Press **Apply** to keep the new colors in the profile, or **Cancel** to go back to the old ones. You can switch to
   other profiles to compare before you decide.

| Default hotkey | What it does |
| --- | --- |
| Ctrl+Alt+1 to Ctrl+Alt+0 | Switch to profile 1 to 10 |
| Ctrl+Alt+Z | Switch back to the previous profile |
| Ctrl+Alt+Backspace | Return to the NVIDIA defaults |

You can change all of them. Any key works with Ctrl, Alt or Win. Keys that type nothing, such as F1 to F24 and the
number pad, also work on their own.

**Any stream deck:** add a Hotkey action for the same keys. F13 to F24 are a good choice because no keyboard shortcut
uses them. Pick them from the arrow beside the hotkey box, or click the box and press the stream deck button.

**Options** has the switch to start GammaNut when you sign in, and what the minimize and close buttons do.

## Several monitors

Each profile has an **Apply to** list. Pick one monitor, several, or all of them. Switching to a profile changes only
its own monitors, so the game screen can change while chat and OBS stay as they are. While the list is open, every
monitor shows its name.

GammaNut remembers a monitor by its connection. Unplug it and the profile waits. Plug it back into the same port and
it gets its colors back.

## Stream Deck plugin (optional)

With an Elgato Stream Deck and its app, version 7.1 or later, double-click
`io.github.the-mouser.gammanut.streamDeckPlugin` to install the plugin. It adds three actions:

| Action | What the key does |
| --- | --- |
| Profile | Switches to the profile you pick. Press it again to switch back. |
| Switch back | Returns to the previous profile |
| Next profile | Steps through your profiles |

A Profile key gets a green frame while its profile is active. Choose its icon and text in GammaNut with
**Stream Deck key...**. There are 16 icons, or use your own PNG or JPEG picture. An icon or title that you set in the
Stream Deck app comes first.

![Stream Deck key window](docs/stream-deck-key.png)

GammaNut has to be running. The plugin talks to it over a connection that only your own Windows account can open and
that does not accept the network. It can only switch profiles.

GammaNut redraws your picture at key size and keeps only that copy, so nothing else in the file is used. Pictures and
key texts are never part of an export.

## Share profiles

**Export** writes a plain text file that holds only names and numbers. **Import** adds profiles from such a file to
your free slots. It never replaces your own profiles.

An imported file cannot run anything. GammaNut reads it as text, accepts only a name and five kinds of number, and
checks each number against its slider's range. One unexpected line, and the whole file is refused. The code is in
[`SectionedText.cs`](src/Core/SectionedText.cs) and [`ProfileShare.cs`](src/Core/ProfileShare.cs).

## Good to know

- **The NVIDIA Control Panel sliders do not move.** Brightness, contrast and gamma go straight to the graphics
  card. If you changed them in the NVIDIA Control Panel or NVIDIA App before, set those to their defaults first.
- **Nothing changes on screen:** turn off **Override to reference mode** in the NVIDIA Control Panel, under **Adjust
  desktop color settings**. It makes the driver ignore color changes from every app.
- **HDR:** brightness, contrast and gamma also work while HDR is on. GammaNut adjusts everything up to the "SDR content
  brightness" set in Windows and leaves brighter highlights alone. Vibrance and hue are up to the NVIDIA driver.
- **NVIDIA only:** GammaNut looks for an NVIDIA card with a working driver before it does anything else. If there is
  none, it says so and closes, and no display setting has been touched.
- **Laptops and PCs with two graphics chips:** GammaNut changes only the monitors that the NVIDIA card drives. Many
  laptops run their own screen from the Intel or AMD chip. Such a screen is greyed out in the **Apply to** list.
- **Streaming:** these settings act on the signal to your monitor, after capture, so viewers normally see the
  original colors.
- **Calibration:** a profile replaces a monitor calibration curve while it is active.
- **After a crash:** if Windows or GammaNut stops suddenly within half a minute after GammaNut started or put new colors
  on screen, no profile is switched on at the next start. If that start is at sign-in, GammaNut also asks before it
  touches the graphics driver.
- **Starting with Windows:** GammaNut waits ten seconds before it touches the graphics driver, and gives a slow driver
  up to a minute.
- **Sleep, lock and monitor changes:** GammaNut leaves the driver alone until the monitors are ready again. A switch
  you make in the meantime follows right after.
- **Other color tools:** GammaNut can put your colors back when a game resets them. If another program keeps changing
  them, GammaNut gives way until your next switch.
- **Game rules:** GammaNut does not touch games. It changes the monitor output, as the NVIDIA Control Panel does.
  Some games restrict visual tools, so check the rules where you play.

To remove GammaNut, turn off its sign-in switch, choose **Exit** in the tray menu, and delete its folder and
`%APPDATA%\GammaNut`.

## Build it yourself

Double-click `build.cmd`. It uses the C# compiler that comes with Windows. With the .NET SDK you can also run
`dotnet build GammaNut.csproj -c Release` and `dotnet test tests/GammaNut.Tests.csproj`.

The Stream Deck plugin needs Node.js 24. In `streamdeck`, run `npm ci`, `npm run build` and `npm run pack`.

| Folder | Contents |
| --- | --- |
| `src/Core` | Profiles, switching, file formats and the curve. No Windows or NVIDIA code. |
| `src/Driver` | NVAPI for the NVIDIA check, vibrance and hue, and the Windows call for the curve |
| `src/App` | Window, tray icon, hotkeys and the connection for the Stream Deck plugin |
| `streamdeck` | The Stream Deck plugin, in TypeScript with Elgato's SDK |
| `tests` | Tests for `src/Core`, including a damaged-file test for imports |
| `stress` | Drives and crashes the real app on a throwaway Windows machine, with a stand-in for the NVIDIA library |

## License

MIT. GammaNut is not made or endorsed by NVIDIA or Elgato. Their names are trademarks of their owners.
