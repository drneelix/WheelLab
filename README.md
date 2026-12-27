# WheelLab - Logitech WingMan Formula Force Windows 10/11 alatt

[English](README.en.md)

Saját driver és vezérlőprogram a Logitech WingMan Formula Force (a GP előtti, eredetileg
game portos, USB átalakítóval használt változat, `046D:C291`) kormányhoz, force feedbackkel.

**Állapot: fejlesztés alatt.** Windows 10 (19045) alatt a kormány és a force feedback
működik a WRC 10 és a Dakar Desert Rally játékokban, a telepítő a fejlesztői gépen lefutott.
Újraindítás után is működik. Windows 11-et és frissen telepített
rendszert még nem próbáltunk.

## Felépítés
    kormány <-USB (WinUSB)-> WheelLab.exe <-vendor HID-> wmffvhid (UMDF2) <-> játék (DirectInput)

- `driver/` - virtuális HID játékvezérlő HID PID force feedbackkel, és a WinUSB leíró.
- `WheelLab.cs` - olvassa a kormányt, a játék effektjeit I-Force parancsokra fordítja.
- `setup/` - telepítő és eltávolító.
- `docs/protocol.md` - a protokollról összegyűjtött tudás.

## Fordítás
Kell: Visual Studio (C++), Windows SDK és WDK.

1. „x64 Native Tools” parancssorból: `build_driver.bat`
2. `make_release.bat` -> `WingManFF-setup.zip`

## Telepítés
A csomagot kicsomagolva: `Setup.cmd` (rendszergazdai jogot kér). Eltávolítás: `Uninstall.cmd`.

**Biztonság:** a driver nincs Microsoft által aláírva. A telepítő a gépen új tanúsítványt
készít, felveszi a megbízható gyökér és közzétevő tárba, aláírja vele a drivert, majd törli
a privát kulcsot. Ez a gép megbízhatósági beállításait módosítja; saját felelősségre használd.

## Licenc
MIT (`LICENSE`), kivéve `driver/reportdesc.h` (LGPL-3.0). Részletek: `THIRD_PARTY.md`.
