# WheelLab - Logitech WingMan Formula Force Windows 10/11 alatt

[English](README.en.md)

![WheelLab](assets/logo.png)

Saját driver és vezérlőprogram a Logitech WingMan Formula Force (a GP előtti, eredetileg
game portos, USB átalakítóval használt változat, `046D:C291`) kormányhoz, force feedbackkel.

**Állapot: fejlesztés alatt.** Windows 10 (19045) alatt a kormány és a force feedback
működik a WRC 10 és a Dakar Desert Rally játékokban, a telepítő a fejlesztői gépen lefutott.
Újraindítás után is működik. Windows 11-et és frissen telepített
rendszert még nem próbáltunk.

## Felépítés
    kormány <-USB (WinUSB)-> WheelLab.exe <-vendor HID-> wmffvhid (UMDF2) <-> játék (DirectInput)

- `driver/` - virtuális HID játékvezérlő HID PID force feedbackkel, és a WinUSB leíró.
- `src/` - a vezérlőprogram: olvassa a kormányt, a játék effektjeit I-Force parancsokra fordítja.
- `lang/` - nyelvi fájlok.
- `assets/` - saját ikon és logó (`make_logo.py` állítja elő).
- `setup/` - telepítő és eltávolító.
- `docs/protocol.md` - a protokollról összegyűjtött tudás.

## A program
Effektenkénti erősség, gombbeállítás, motorpróbák, tálca és automatikus indítás, világos és
sötét téma, magyar és angol felület, beépített súgó (F1).

## Fordítás más nyelvre
Másold le a `lang/en.lang` fájlt a nyelv kódjával (pl. `de.lang`), fordítsd le az `=` utáni
szövegeket (a `{0}`, `{1}` jelölők maradjanak), és tedd a `%APPDATA%\WheelLab\lang` mappába.
Újraindítás után a nyelv választható a Beállítások lapon. A hiányzó sorok angolul jelennek
meg. Ha a fájl a repó `lang/` mappájába kerül, fordításkor bekerül az exe-be.

## Fordítás forrásból
Csak a program: `build.bat` (a Windowsba épített .NET fordítót használja).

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
