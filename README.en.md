# WheelLab - Logitech WingMan Formula Force on Windows 10/11

[Magyar](README.md)

![WheelLab](assets/logo.png)

An independent driver and control program, with force feedback, for the Logitech WingMan
Formula Force, replacing the original Windows XP software.

## Screenshots
| Settings | Help |
|---|---|
| ![Settings page](docs/screenshots/settings-en.jpg) | ![Help page](docs/screenshots/help-en.jpg) |

## Supported device
The **pre-GP** WingMan Formula Force, originally a game port wheel, used over its USB
add-on cable (`046D:C291`) with its own power supply. The WingMan Formula GP, the Formula
Force GP and other wheels are **not** supported.

## Status
| What | Result |
|---|---|
| Windows 10 22H2 (19045), development machine | wheel, pedals, buttons and force feedback work, also after a reboot |
| WRC 10, Dakar Desert Rally | force feedback works |
| Installer downloaded from Releases (v0.7.0) | works |
| Windows 11 | not tested yet |
| Fresh Windows installation | not tested yet |

## Install
Requirements: 64-bit Windows 10 or 11, administrator rights.

1. Download `WingManFF-setup.zip` from the [Releases](../../releases) page.
2. Right-click the zip → Properties → **Unblock** → OK.
3. Extract it to a folder.
4. Connect the wheel (power and USB).
5. Run `Setup.cmd` and accept the administrator prompt.
6. Restart the computer if Setup asks for it.
7. Start **WingMan WheelLab** from the Start menu.

Setup writes a log to the Desktop (`wingman_install.txt`). The installer's messages are in
Hungarian; the control program is available in English and Hungarian.

**Update:** run `Setup.cmd` of the new release. Settings are kept.

**Uninstall:** `Uninstall.cmd`. Settings remain in `%APPDATA%\WheelLab`.

### Security note
The driver is not signed by Microsoft. Setup creates a **new certificate** on your machine,
adds it to the trusted root and publisher stores, signs the driver with it and deletes the
private key. This changes the machine's trust settings. The uninstaller removes the
certificate. Use at your own risk.

## First steps
1. On the **Wheel** page move the wheel and pedals: the bars should follow.
2. Press the buttons: the matching box lights up. If the layout is wrong, use
   **Assign buttons**.
3. Hold the wheel loosely and run the **Full motor test**.
4. On the **Settings** page you can enable start with Windows.
5. In the game, enable force feedback and assign the axes.

| Label | Button | Default role | Number in games |
|---|---|---|---|
| RB | right bottom | accept | 1 |
| LB | left bottom | respawn | 2 |
| LT | left top | change view | 3 |
| RT | right top | handbrake | 4 |
| PR | right paddle | shift up | 5 |
| PL | left paddle | shift down | 6 |

Roles are assigned to these numbers in each game's own settings.

## Control program
- Overall force and centering spring, plus separate strength for constant force,
  vibration, spring and damping (0-150%).
- Button assignment, motor tests, live axis and button display.
- Tray, autostart, automatic reconnect.
- Light and dark theme, English and Hungarian, built-in help (F1).

Force feedback only works while WheelLab is running.

## Troubleshooting
| Symptom | What to do |
|---|---|
| "No wheel" | Check power and USB, then run `Setup.cmd` again with the wheel connected. |
| "Game driver missing" | Setup did not finish; see `wingman_install.txt`. |
| No force in a game | Keep WheelLab running, enable force feedback in the game, restart the game. |
| Pulls the wrong way | Forces page → "Reverse direction of game forces". |
| Forces stuck | Esc or "All forces off". |

When reporting a problem, attach `wheellab_log.txt` (Log page → Save log).

## Architecture
    wheel <-USB (WinUSB)-> WheelLab.exe <-vendor HID-> wmffvhid (UMDF2) <-> game (DirectInput)

| Folder | Content |
|---|---|
| `driver/` | virtual HID game controller with HID PID force feedback, and the WinUSB INF |
| `src/` | control program |
| `lang/` | language files |
| `assets/` | own icon and logo |
| `setup/` | installer and uninstaller |
| `docs/` | [protocol notes](docs/protocol.md) (Hungarian), [translation guide](docs/translating.md) |

## Translating
The program can be translated by editing a single text file, without programming or
rebuilding. Step by step: [translation guide](docs/translating.md).

## Build from source
**Program only:** `build.bat` (uses the .NET compiler built into Windows).

**Full installer package:** requires Visual Studio (C++), Windows SDK and WDK.
1. From an "x64 Native Tools" prompt: `build_driver.bat`
2. `make_release.bat` → `WingManFF-setup.zip`

**Making a release:** on GitHub use Actions → release → **Run workflow** (enter the tag), or
push a `v*` tag. `.github/workflows/release.yml` builds the driver and the program and
publishes the installer package.

## For AI agents
How to change and fix the code: [AGENTS.md](AGENTS.md).

## License
MIT (`LICENSE`), except `driver/reportdesc.h` (LGPL-3.0). See `THIRD_PARTY.md`.

Logitech and WingMan are trademarks of their owners. This project is independent, not
endorsed by Logitech, and contains no original Logitech software.
