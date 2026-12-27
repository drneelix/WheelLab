# Translation guide

[Magyar](translating.hu.md)

All texts of the control program are in language files. No programming is needed to add a
language. The installer (`setup/`) messages are not included; they are in Hungarian.

## The process

### 1. Get the English template
Download [`lang/en.lang`](../lang/en.lang). It is the reference file.

### 2. Name it with the language code
The file name is the two-letter ISO 639-1 code: `de.lang`, `fr.lang`, `pl.lang`. If it
matches the Windows display language, the program picks it on first start.

### 3. Put it in place
Press Win+R, enter `%APPDATA%\WheelLab`, create a folder named `lang` there and copy the
file into it. (A `lang` folder next to the program also works, but under Program Files it
needs administrator rights.)

### 4. Translate
Save as UTF-8 (the Notepad default). A line looks like this:

    nav.wheel = Wheel

Translate only the part **after** `=`, never the key.

- First set `language.name` to the language's own name (e.g. `Deutsch`); it is shown in
  the list.
- `{0}`, `{1}`, `{2}` are replaced with values. Keep all of them; their order within the
  sentence may change.
- `\n` is a line break.
- Lines starting with `#` are comments.
- Leave `%APPDATA%` and file names unchanged.

### 5. Test
Exit WheelLab (Settings → Exit), start it again and select the language on the Settings
page. Check all five pages, the tray icon menu and the button assignment. Restart the
program after each correction.

## Key groups
| Prefix | Where it appears | Length |
|---|---|---|
| `nav.` | left menu and page titles | short, 1 word |
| `status.` | status indicators below the menu | about 22 characters |
| `card.` | card titles | one line |
| `axis.`, `slider.`, `label.` | labels | about 20 characters |
| `btn.`, `test.` | button captions | short |
| `toggle.`, `theme.`, `tray.` | switches, list, tray menu | one line |
| `btn.0.` - `btn.5.` | wheel buttons: `name` (label), `where` (position), `action` (role) | `name` 2-4 characters, `action` about 12 |
| `wizard.` | button assignment | up to two lines |
| `msg.`, `err.`, `log.` | log and error messages | free |
| `tip.` | tooltips | one sentence |
| `help.N.title`, `help.N.text` | help page | free |

Help sections are numbered consecutively from 1; sections after a gap are not shown.

## Missing or broken lines
A missing key is shown in English. If a `{0}` placeholder is broken, the English text is
used. You can also override single lines of an existing language (e.g. `hu.lang`) with a
file that contains only those lines.

## Share your translation
Put the file into the repository `lang/` folder and open a pull request, or attach it to
an issue. Files in `lang/` are embedded at build time, so the next release includes them.
Contributed translations are under the project's MIT license.
