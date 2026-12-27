# WheelLab - Logitech WingMan Formula Force Windows 10/11 alatt

[English](README.en.md)

![WheelLab](assets/logo.png)

Saját driver és vezérlőprogram a Logitech WingMan Formula Force kormányhoz, force
feedbackkel, a gyári Windows XP-s szoftver helyett.

## Képernyőképek
| Kormány | Erők |
|---|---|
| ![Kormány lap](docs/screenshots/wheel-hu.jpg) | ![Erők lap](docs/screenshots/forces-hu.jpg) |
| **Beállítások** | **Napló** |
| ![Beállítások lap](docs/screenshots/settings-hu.jpg) | ![Napló lap](docs/screenshots/log-hu.jpg) |
| **Súgó** | |
| ![Súgó](docs/screenshots/help-hu.jpg) | |

## Támogatott eszköz
A **GP előtti**, eredetileg game portos WingMan Formula Force, a hozzá való USB
kiegészítő kábellel (`046D:C291`), saját tápegységgel. A WingMan Formula GP, a Formula
Force GP és más kormányok **nem** támogatottak.

## Állapot
| Mi | Eredmény |
|---|---|
| Windows 10 22H2 (19045), fejlesztői gép | kormány, pedálok, gombok, force feedback működik, újraindítás után is |
| WRC 10, Dakar Desert Rally | force feedback működik |
| A Releases oldalról letöltött telepítő (v0.7.0) | működik |
| Windows 11 | még nem próbáltuk |
| Frissen telepített Windows | még nem próbáltuk |

## Telepítés
Kell: 64 bites Windows 10 vagy 11, rendszergazdai jog.

1. Töltsd le a `WingManFF-setup.zip` fájlt a [Releases](../../releases) oldalról.
2. Letöltés után: jobb kattintás a zipen → Tulajdonságok → **Tiltás feloldása** → OK.
3. Csomagold ki egy mappába.
4. Csatlakoztasd a kormányt (táp és USB).
5. Indítsd el a `Setup.cmd` fájlt, és engedélyezd a rendszergazdai kérést.
6. Ha a telepítő kéri, indítsd újra a gépet.
7. Indítsd el a Start menüből: **WingMan WheelLab**.

A telepítő naplója az Asztalra kerül (`wingman_install.txt`).

**Frissítés:** futtasd az új kiadás `Setup.cmd` fájlját. A beállítások megmaradnak.

**Eltávolítás:** `Uninstall.cmd`. A beállítások a `%APPDATA%\WheelLab` mappában maradnak.

### Biztonsági tudnivaló
A driver nincs Microsoft által aláírva. A telepítő a gépen **új tanúsítványt** készít,
felveszi a megbízható gyökér és közzétevő tárba, aláírja vele a drivert, majd törli a
privát kulcsot. Ez módosítja a gép megbízhatósági beállításait. Az eltávolító a
tanúsítványt is törli. Saját felelősségre használd.

## Első beállítás
1. A **Kormány** lapon mozgasd a kormányt és a pedálokat: a sávoknak követniük kell.
2. Nyomd meg a gombokat: a megfelelő mező kigyullad. Ha nem jó a kiosztás, használd a
   **Gombok beállítása** funkciót.
3. Fogd lazán a kormányt, és indítsd el a **Teljes motortesztet**.
4. A **Beállítások** lapon bekapcsolhatod az indítást a Windowszal.
5. A játékban kapcsold be a force feedbacket, és rendeld hozzá a tengelyeket.

| Jelölés | Gomb | Alapértelmezett szerep | Sorszám a játékban |
|---|---|---|---|
| JA | jobb alsó | elfogadás | 1 |
| BA | bal alsó | újra útra (respawn) | 2 |
| BF | bal felső | nézetváltás | 3 |
| JF | jobb felső | kézifék | 4 |
| JFU | kormány alatti jobb | váltás fel | 5 |
| BFU | kormány alatti bal | váltás le | 6 |

A szerepeket a játék beállításaiban kell hozzárendelni a sorszámokhoz.

## A program
- Teljes erő és központosító rugó, valamint külön erősség az állandó erőre, rezgésre,
  rugóra és csillapításra (0-150%).
- Gombbeállítás, motorpróbák, élő tengely- és gombkijelzés.
- Tálca, automatikus indítás, automatikus újracsatlakozás.
- Világos és sötét téma, magyar és angol felület, beépített súgó (F1).

A force feedback csak futó WheelLab mellett működik.

## Hibaelhárítás
| Jelenség | Teendő |
|---|---|
| „Nincs kormány” | Ellenőrizd a tápot és az USB-kábelt, majd futtasd újra a `Setup.cmd` fájlt csatlakoztatott kormánnyal. |
| „Hiányzik a játékdriver” | A telepítés nem fejeződött be; nézd meg a `wingman_install.txt` naplót. |
| Nincs erő a játékban | Fusson a WheelLab, legyen bekapcsolva a force feedback a játékban, és indítsd újra a játékot. |
| Rossz irányba húz | Erők lap → „Játékerő irányának megfordítása”. |
| Beragadt erő | Esc vagy „Minden erő le”. |

Hiba bejelentésekor csatold a `wheellab_log.txt` fájlt (Napló lap → Napló mentése).

## Felépítés
    kormány <-USB (WinUSB)-> WheelLab.exe <-vendor HID-> wmffvhid (UMDF2) <-> játék (DirectInput)

| Mappa | Tartalom |
|---|---|
| `driver/` | virtuális HID játékvezérlő HID PID force feedbackkel, és a WinUSB leíró |
| `src/` | a vezérlőprogram |
| `lang/` | nyelvi fájlok |
| `assets/` | saját ikon és logó |
| `setup/` | telepítő és eltávolító |
| `docs/` | [protokoll](docs/protocol.md), [fordítási útmutató](docs/translating.hu.md) |

## Fordítás más nyelvre
A program egyetlen szövegfájl lefordításával bármilyen nyelvre átültethető, programozás
és újrafordítás nélkül. Lépésről lépésre: [fordítási útmutató](docs/translating.hu.md).

## Építés forrásból
**Csak a program:** `build.bat` (a Windowsba épített .NET fordítót használja).

**Teljes telepítőcsomag:** Visual Studio (C++), Windows SDK és WDK kell.
1. „x64 Native Tools” parancssorból: `build_driver.bat`
2. `make_release.bat` → `WingManFF-setup.zip`

**Kiadás készítése:** GitHubon az Actions → release → **Run workflow** gombbal (a címke
megadásával), vagy egy `v*` címke feltöltésével. A `.github/workflows/release.yml` lefordítja
a drivert és a programot, majd közzéteszi a telepítőcsomagot.

## AI ügynököknek
A kód módosításához, javításához: [AGENTS.md](AGENTS.md) (angolul).

## Licenc
MIT (`LICENSE`), kivéve `driver/reportdesc.h` (LGPL-3.0). Részletek: `THIRD_PARTY.md`.

A Logitech és a WingMan a tulajdonosaik védjegyei. A projekt független, a Logitech nem
támogatja, és eredeti Logitech szoftvert nem tartalmaz.
