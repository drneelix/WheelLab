# Guide for AI agents

How to understand, change and fix WheelLab: a driver and control program for the Logitech
WingMan Formula Force (pre-GP, USB cable version, `046D:C291`) on Windows 10/11 x64.

Read this whole file before editing. When code and this file disagree, the code wins;
fix this file in the same change.

## 1. Data flow

    wheel --USB interrupt, WinUSB--> WheelLab.exe --HID feature 0x20--> wmffvhid driver --HID input 1--> game
    game --DirectInput / HID PID reports--> wmffvhid --HID input 0x21--> WheelLab.exe --I-Force commands--> wheel

The driver is a thin pipe. **All force feedback logic is in user mode** (`FfbEngine`).
Prefer fixing things there: it needs no driver rebuild or reinstall.

## 2. Map of the repository

| Path | Content |
|---|---|
| `src/Device.cs` | `Native` (P/Invoke), `Wheel` (WinUSB + I-Force commands), `Feeder` (vendor HID channel to the driver, axis calibration, button map), `FfbEngine` (PID packets to motor commands) |
| `src/MainForm.cs` | window, pages, tray, autostart, settings, reconnect, button wizard, mixer thread |
| `src/Ui.cs` | `Theme` and custom-drawn controls |
| `src/Lang.cs` | `L.T(key)` / `L.F(key, args)` localization |
| `lang/*.lang` | UI texts (`en`, `hu`) |
| `driver/driver.c` | UMDF 2 virtual HID device |
| `driver/reportdesc.h` | HID report descriptor (**LGPL-3.0**) |
| `driver/wmffvhid.inx` | INF of the virtual device (`root\wmffvhid`) |
| `driver/wingman_usb.inf` | binds Windows' WinUSB to the wheel |
| `setup/` | installer and uninstaller |
| `ffb_registry.ps1` | DirectInput `OEMForceFeedback` registry entries |
| `make_release.ps1` | assembles `WingManFF-setup.zip` |
| `.github/workflows/release.yml` | cloud build and release |
| `ditest.cpp`, `ditest.bat` | DirectInput force feedback diagnostic |
| `install_driver.ps1` | developer install with a local WDK test certificate and `devcon` |
| `docs/protocol.md` | I-Force notes (Hungarian) |

## 3. Interfaces that must stay in sync

### Driver <-> program (vendor collection, usage page 0xFF00)
| Direction | Report | Layout |
|---|---|---|
| program -> driver | feature `0x20`, 7 bytes | `20, X lo, X hi, Y, Z, buttons, 0` |
| driver -> program | input `0x21`, 20 bytes | `21, length, up to 18 bytes of the game's PID report` |

`X` is 0..4095. `Y` and `Z` are the two pedals, 0..255, 255 = released. `Feeder.Push`
decides which pedal goes where. Sizes are `APP_SIZE`, `FFB_SIZE`, `FFB_DATA` in
`driver.c`, the descriptor, and `Feeder`. Change all of them together.

Joystick input report `1` (6 bytes): `01, X lo, X hi, Y, Z, buttons`.

### PID reports handled in `FfbEngine.Packet`
`p[0]` is the report id, `p[1]` the effect block index (1..40).

| Id | Meaning |
|---|---|
| `01` | set effect: type `p[2]`, duration `p[3..4]`, gain `p[9]`, direction enable `p[11]&2`, direction `p[12]` |
| `02` | envelope |
| `03` | condition (spring, damper, inertia, friction) |
| `04` | periodic |
| `05`, length 3 | **synthetic**, made by the driver on "create new effect": `05, type, block` |
| `05`, longer | constant force magnitude |
| `06` | ramp |
| `0A` | start / start solo / stop |
| `0B` | block free |
| `0C` | device control (enable, disable, stop all, reset, pause, continue) |
| `0D` | device gain |

Effect types: 1 constant, 2 ramp, 3 square, 4 sine, 5 triangle, 6 saw up, 7 saw down,
8 spring, 9 damper, 10 inertia, 11 friction.

`driver.c` answers feature `06` (block load) and `07` (PID pool, `MAX_BLOCKS` = 40) itself.

### Wheel protocol
See `docs/protocol.md` and the I-Force section of `Wheel`. Summary: constant, ramp and
periodic effects are mixed in software into one hardware constant effect (channel 0).
Spring (channel 2) and damper (channel 3, also inertia and friction at half strength) use
the wheel's own condition effects. Effects are replayed every 30 s. Positive level pulls
left. `FfbEngine.Tick` runs about every 4 ms on the mixer thread.

### Buttons
Physical bits from the wheel: 0 PL, 1 PR, 2 LT, 3 RT, 4 LB, 5 RB (Hungarian labels: BFU,
JFU, BF, JF, BA, JA). `map[physical bit] = virtual button`, default `{5,4,2,3,1,0}`.

### Identifiers
- Device interface GUID `{2334d3d7-5eca-45a3-9a96-e77197dc9cb1}` (`wingman_usb.inf`;
  the program reads it from the registry).
- Run key value `WheelLab` under HKCU; argument `--tray`.
- Settings: `%APPDATA%\WheelLab\settings.ini`, `key=value` lines. Keep unknown or missing
  keys harmless so old files still load.
- Certificate subject prefix `CN=WingMan FF helyi alairas` (install and uninstall must match).

## 4. Build and check

**Program** (Windows, no extra tools): `build.bat`. The compiler is the .NET Framework
`csc.exe`, so **C# 5 only**: no `?.`, no `$"..."`, no expression-bodied members, no
`nameof`, no `out var`.

**Compile check on Linux** (Mono):

    mcs -langversion:5 -target:winexe -out:/tmp/WheelLab.exe \
      -resource:assets/wheellab.ico,wheellab.ico -resource:assets/wheellab-off.ico,wheellab-off.ico \
      -resource:lang/en.lang,lang.en.lang -resource:lang/hu.lang,lang.hu.lang \
      -r:System.Windows.Forms.dll -r:System.Drawing.dll src/*.cs

Mono under `xvfb-run` can show the layout, but device calls fail there, Segoe fonts are
missing and theming APIs do nothing. It is not a test of behaviour.

**Driver**: needs Windows with the WDK (`build_driver.bat`), or the GitHub workflow. It
cannot be built on Linux.

**Release**: Actions -> release -> Run workflow (tag), or push a `v*` tag. CI generates
`driver/Directory.Build.props` from the WDK NuGet packages; do not commit it. Notes from
getting CI to work: MSBuild must be x64 (no x86 `InfVerif.dll`), the WDK tool folders must
be on `PATH` (`stampinf.exe`), and `ApiValidator` is switched off there.

For a new version update: `Version` and `AssemblyVersion` in `MainForm.cs`,
`assets/app.manifest`, the default tag in `release.yml`, `docs/release-notes.md`. If
`wingman_usb.inf` changes, raise its `DriverVer`.

## 5. Testing on real hardware

An agent usually has no wheel. **Say clearly what you compiled and what you did not test**,
and give the user concrete steps and what to send back:

1. Exit the running WheelLab (only one instance can run).
2. Build, run, check the Wheel page: axes, buttons, status indicators.
3. Full motor test (hands loose on the wheel).
4. In a game: check the FFB packet counter on the Wheel page increases.
5. Send `wheellab_log.txt` (Log page -> Save log). `TX` lines are commands to the wheel.

For DirectInput problems run `ditest.bat` from an x64 Native Tools prompt while WheelLab
is running.

| Symptom | Look at |
|---|---|
| Wheel not found | WinUSB binding, `Wheel.Paths` |
| Virtual controller missing | device `root\wmffvhid`, `wingman_install.txt`, `Feeder.Open` |
| Packet counter stays 0 | `ffb_registry.ps1`, report descriptor, `NewEffect` in `driver.c` |
| Packets arrive, no force | `FfbEngine.Packet` / `Tick`, gain sliders, `TX` lines |
| Force weak or clipped | scaling in `Tick` (10000 -> 127) |

## 6. Rules

**Forces and safety.** A motor is moving next to someone's hands. Every exit path must
stop forces. Keep "All forces off" and Esc working. Do not raise default strengths without
being asked.

**Driver and installer.** The driver has no Microsoft signature. Setup creates a
certificate per machine and deletes the private key. Never commit or ship a private key or
certificate, never turn off signature enforcement or other Windows protections. The INF is
deliberately self-contained (it does not include `mshidumdf.inf` / `wudfrd.inf`, which are
missing on some systems). Changes to `driver.c` run inside a system process: check every
buffer length.

**Licensing.** Project code is MIT; `driver/reportdesc.h` is LGPL-3.0. The Linux `iforce`
driver (GPL) was a reference only: do not copy code from it. Never add Logitech files,
artwork or other vendors' drivers. Record new third-party material in `THIRD_PARTY.md`.

**Texts.** No hard-coded UI strings: add the key to **both** `lang/en.lang` and
`lang/hu.lang`, and register the control with `Tr` so language switching works. Help
sections `help.N.*` are numbered without gaps. Code comments are Hungarian or English.

**Files.** `.bat`, `.cmd` and `.ps1` files use CRLF; keep `setup/` scripts ASCII.
`reportdesc.h` has no generator in the repository: edit it by hand with care, and keep the
report sizes consistent with section 3.

**UI.** Positions are written for 96 DPI and scaled by WinForms. Custom painting scales
with `g.DpiX / 96`. New controls must work with keyboard, both themes and both languages.

## 7. Known limits and ideas

- One force feedback axis; effect direction is simplified.
- Periodic effects are generated in software; the wheel's own periodic effects are unused.
- Combined spring or damper effects take centre and dead band from the first one.
- Axis calibration (`XMin`, `XMax`, `GasDown`) was measured on a single wheel; there is no
  calibration screen.
- No per-game profiles.
- Not yet tested on Windows 11 or a fresh Windows installation (see README status).
