# Felhasznált források / Third-party material

## ArduinoJoystickWithFFBLibrary (LGPL-3.0)
https://github.com/YukMingLaw/ArduinoJoystickWithFFBLibrary

`driver/reportdesc.h` HID PID része a könyvtár `src/FFBDescriptor.h` fájljából készült,
egyetlen force feedback tengelyre módosítva. Ez a fájl LGPL-3.0 alatt áll
(`LICENSES/LGPL-3.0.txt`, `LICENSES/GPL-3.0.txt`).
A PID report-felépítés dokumentálásában segítettek a könyvtár `PIDReportType.h` fájlja
(Tero Loimuneva, Jaka Simonic, Hoan Tran, Yo Law) és szerzői.

## vJoy (MIT)
https://github.com/shauleiz/vJoy - Copyright (c) 2017 Shaul Eizikovich

Az `ffb_registry.ps1` DirectInput force feedback effekt-bejegyzéseinek értékei a vJoy
`install/AddvJoyFFB.reg` fájljából származnak.

> Permission is hereby granted, free of charge, to any person obtaining a copy of this
> software and associated documentation files (the "Software"), to deal in the Software
> without restriction, including without limitation the rights to use, copy, modify, merge,
> publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons
> to whom the Software is furnished to do so, subject to the following conditions:
> The above copyright notice and this permission notice shall be included in all copies or
> substantial portions of the Software.
> THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED,
> INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR
> PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE
> FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR
> OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
> DEALINGS IN THE SOFTWARE.

## Linux iforce driver (GPL-2.0-or-later) - csak referencia / reference only
`drivers/input/joystick/iforce/` - Vojtech Pavlik, Johann Deneux.
Az I-Force protokoll megértéséhez használtuk; kódot nem vettünk át belőle.

## Márkanevek
A Logitech és a WingMan a tulajdonosaik védjegyei. A projekt független, a Logitech nem
támogatja. Eredeti Logitech szoftvert nem tartalmaz.
