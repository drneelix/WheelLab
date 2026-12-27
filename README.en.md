# WheelLab - Logitech WingMan Formula Force on Windows 10/11

[Magyar](README.md)

![WheelLab](assets/logo.png)

Own driver and control program, with force feedback, for the Logitech WingMan Formula Force
(the pre-GP, originally game port wheel used over its USB add-on cable, `046D:C291`).

**Status: work in progress.** Steering and force feedback work in WRC 10 and Dakar Desert
Rally on Windows 10 (19045), and the installer ran on the development machine.
It keeps working after a reboot. Not yet tested on Windows 11 or on a fresh installation.
The control program is available in English and Hungarian; the installer messages are in Hungarian.

## Architecture
    wheel <-USB (WinUSB)-> WheelLab.exe <-vendor HID-> wmffvhid (UMDF2) <-> game (DirectInput)

## Control program
Per-effect strength, button assignment, motor tests, tray and autostart, light and dark theme,
built-in help (F1). Sources are in `src/`, the icon in `assets/`.

## Translating
Copy `lang/en.lang`, name it with the language code (e.g. `de.lang`), translate the text after
`=` (keep `{0}`, `{1}`), and put it into `%APPDATA%\WheelLab\lang`. Restart and pick the
language on the Settings page. Missing lines are shown in English. Files placed in the
repository `lang/` folder are embedded into the exe at build time.

## Build
The program alone: `build.bat` (uses the .NET compiler built into Windows).

Requires Visual Studio (C++), Windows SDK and WDK. Run `build_driver.bat` from an
x64 Native Tools prompt, then `make_release.bat` to get `WingManFF-setup.zip`.

## Install
Unzip and run `Setup.cmd` (asks for administrator rights). Remove with `Uninstall.cmd`.

**Security:** the driver is not signed by Microsoft. Setup creates a new certificate on the
machine, adds it to the trusted root and publisher stores, signs the driver and deletes the
private key. This changes the machine's trust settings; use at your own risk.

## License
MIT (`LICENSE`), except `driver/reportdesc.h` (LGPL-3.0). See `THIRD_PARTY.md`.
