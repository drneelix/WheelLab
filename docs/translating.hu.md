# Fordítási útmutató

[English](translating.md)

A vezérlőprogram minden szövege nyelvi fájlokban van. Új nyelvhez nem kell programozni.
A telepítő (`setup/`) üzenetei nincsenek benne, azok magyarul jelennek meg.

## A fordítás menete

### 1. Szerezd be az angol mintát
Töltsd le a [`lang/en.lang`](../lang/en.lang) fájlt. Ez a legteljesebb minta.

### 2. Nevezd el a nyelv kódjával
A fájlnév a kétbetűs ISO 639-1 kód: `de.lang`, `fr.lang`, `pl.lang`. Ha a kód egyezik a
Windows nyelvével, a program első indításkor magától ezt választja.

### 3. Tedd a helyére
Nyomd meg a Win+R billentyűt, írd be: `%APPDATA%\WheelLab`, és hozz létre benne egy
`lang` mappát. Ide másold a fájlt. (A program mellé tett `lang` mappa is működik, de a
Program Files alatt rendszergazdai jog kell hozzá.)

### 4. Fordítsd le
UTF-8 kódolással mentsd (a Jegyzettömb alapból így ment). Egy sor így néz ki:

    nav.wheel = Wheel

Csak az `=` **utáni** részt fordítsd, a kulcsot ne.

- Az első a `language.name`: a nyelv saját neve (pl. `Deutsch`). Ez jelenik meg a listában.
- A `{0}`, `{1}`, `{2}` helyére a program értéket ír. Mindegyik maradjon meg; a sorrendjük
  a mondatban változhat.
- A `\n` sortörés.
- A `#` karakterrel kezdődő sor megjegyzés.
- A `%APPDATA%` és a fájlnevek maradjanak változatlanok.

### 5. Próbáld ki
Lépj ki a WheelLabból (Beállítások → Kilépés), indítsd újra, és válaszd ki a nyelvet a
Beállítások lapon. Nézd végig mind az öt lapot, a tálcaikon menüjét és a gombbeállítást.
Javítás után indítsd újra a programot.

## Kulcscsoportok
| Előtag | Hol látszik | Hossz |
|---|---|---|
| `nav.` | bal oldali menü és lapcímek | rövid, 1 szó |
| `status.` | állapotjelzők a menü alatt | kb. 22 karakter |
| `card.` | kártyák címei | egy sor |
| `axis.`, `slider.`, `label.` | feliratok | kb. 20 karakter |
| `btn.`, `test.` | gombfeliratok | rövid |
| `toggle.`, `theme.`, `tray.` | kapcsolók, lista, tálcamenü | egy sor |
| `btn.0.` - `btn.5.` | a kormány gombjai: `name` (jelölés), `where` (hely), `action` (szerep) | `name` 2-4 karakter, `action` kb. 12 |
| `wizard.` | gombbeállítás | két sorig |
| `msg.`, `err.`, `log.` | napló és hibaüzenetek | szabad |
| `tip.` | rámutatáskor megjelenő magyarázat | egy mondat |
| `help.N.title`, `help.N.text` | súgó | szabad |

A súgó fejezetei 1-től folyamatosan számozottak; kihagyott szám után a többi nem látszik.

## Hiányzó és hibás sorok
A hiányzó kulcs angolul jelenik meg. Ha egy `{0}` jelölő elromlik, a program az angol
szöveget használja. Egy meglévő fájl (pl. `hu.lang`) egyes sorai is felülírhatók: elég
csak azokat a sorokat beletenni.

## Ossza meg a fordítást
Tedd a fájlt a repó `lang/` mappájába, és nyiss pull requestet, vagy csatold egy
issue-hoz. A `lang/` mappában lévő fájlok építéskor bekerülnek a programba, így a
következő kiadásban mindenkinek elérhetők. A beküldött fordítás a projekt MIT licence
alá kerül.
