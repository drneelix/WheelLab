# WingMan Formula Force (046D:C291) - USB / I-Force jegyzetek

Saját mérések a kormányon, kiegészítve a Linux `iforce` driver tanulmányozásával.

- USB: VID 046D, PID C291, gyártói osztály FF/FF/FF. Tápegység: 20 V 1,5 A.

## Parancsok (bulk/interrupt OUT: opkód + adat)
| Parancs | Jelentés |
|---|---|
| `42 01` | minden effekt leállítása |
| `42 04` | engedélyezés |
| `43 gg` | teljes erő (0..80h) |
| `40 03 ss` | központosító rugó erőssége |
| `40 04 01/00` | központosító rugó be/ki |
| `01 ...` | effekt: csatorna, hullámforma, tengely, időtartam (lo, hi), 5A, interval, addr1, addr2 (FFFF: nincs), delay |
| `41 ch 01 01` / `41 ch 00 00` | indítás / leállítás |
| `03 addr level` | állandó erő nagysága (előjeles) |
| `04 ...` | periodikus paraméterek |
| `05 addr kpos kneg center deadband sat+ sat-` | rugó / csillapítás paraméterek |

Hullámformák: `00` állandó, `22` szinusz, `40` rugó, `41` csillapítás.
Paramétercímek: csatorna * 10h (állandó 0000, periodikus 0010, rugó 0020, csillapítás 0030).
Pozitív erő balra, negatív jobbra húz.

## Beérkező adatok
- Tengelyek: `03 XL XH gáz fék 00 gombok F0` (X előjeles; a pedálok alaphelyzetben FF).
  Mért tartomány: X -1976..2044, gáz vége 67.
- Állapot: `02 07|03 [bit7: játszik | effekt id] érték [paramétercím]`.

## Gombok (bit -> név)
0: BFU (kormány alatti bal), 1: JFU (kormány alatti jobb), 2: BF (bal felső),
3: JF (jobb felső), 4: BA (bal alsó), 5: JA (jobb alsó).
