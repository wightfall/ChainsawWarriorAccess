# Chainsaw Warrior Access

A screen reader and keyboard accessibility mod for **Chainsaw Warrior** (Auroch Digital, Steam app 251710).
Every part of the game can be played without sight: menus, options, saving and loading, the intro comic,
character creation, the equipment shop, every house card, combat, dice rolls, tutorials, pop-up questions, the
end screen and achievements, plus a settings panel, sound cues and an English and Thai interface.

The mod speaks through **NVDA** directly, through **JAWS** when it runs, and through **Windows SAPI** voices otherwise
(JAWS and SAPI through the mod's own helper program, `CWAccess.SpeechHost.exe`). Braille displays get the same text
through NVDA whenever NVDA runs, also while the helper speaks. Both can be changed with **F2**: **Speech output** can use
the helper even while NVDA runs, and the braille setting switches the braille display off.
After starting or closing NVDA or JAWS, the mod switches voices by itself within a few seconds; **F12** looks at once and
says which voice speaks ("Speech through NVDA."). When nothing can speak (no NVDA, no JAWS and no Windows voice),
`CWAccess\CWAccess.log` says why.
Speech is sent from a thread of its own, so a screen reader that is busy (for example with Tab or Shift, which
NVDA also handles) never holds up the game.

## Installing

Download from the [Releases](https://github.com/wightfall/ChainsawWarriorAccess/releases) page, either:

- **`CWAccess-Setup-vX.Y.Z.exe`** (easiest): run it. It finds the game, shows what it does in the **Events** box
  (a read-only text box, one line per event, the newest last; each new line is read out as it arrives, and the
  cursor stays where you left it), and installs with **Install or update**. Choose the setup's language in
  the **Setup language** box and press Enter; tick **Use the setup language for the mod in the game** to make the mod
  speak it too, and **Start Chainsaw Warrior after installing** to have the game started, with Play pressed in its
  settings window.
- or **`ChainsawWarriorAccess-vX.Y.Z.zip`**: extract it into the game folder, usually
  `C:\Program Files (x86)\Steam\steamapps\common\ChainsawWarrior`, then run `CWAccess-Setup.exe` there. It keeps a
  copy of itself in the `CWAccess` folder for updates, so the one in the game folder can be deleted afterwards.

When you start the game from Steam, a small window called **Chainsaw Warrior Configuration** appears first
(screen resolution). Press **Enter**: that is its **Play!** button. A few seconds later the game says
"Chainsaw Warrior Access loaded".

### Updates

The setup is copied to `CWAccess\CWAccess-Setup.exe` in the game folder. Run it any time: it checks GitHub, and when a
newer version exists it shows **What's new** (a read-only text box you read line by line with the arrow keys, the cursor starting on its
first line) before the **Yes** and **No** buttons.

**After a Steam update** of the game, or Steam's "Verify integrity of game files", the game starts without the mod:
Steam puts back the game's own `Assembly-CSharp.dll`, and with it goes the one line that starts the mod, so nothing in
the game can tell you. Run the setup again. It says "The game no longer starts the mod" and asks whether to set the mod
up again; Yes adds the line back with the mod's files that are already there (your settings are kept, nothing is
downloaded). `CWAccess-Setup.exe --quiet` does the same without asking (it also reinstalls the setup's own version,
unless a newer one is installed).

### Uninstalling

Run `CWAccess\CWAccess-Setup.exe` and press **Uninstall** (it asks first, then whether to keep your settings).
`CWAccess-Setup.exe --uninstall` opens the setup ready to uninstall and asks the same questions;
`CWAccess-Setup.exe --quiet --uninstall` uninstalls without a window and keeps your settings (`CWAccess.ini` and
`strings.txt`). A file that is in use, such as the setup itself when it runs from the `CWAccess` folder, is left in
place and named in the Events; delete it afterwards. Copies of your saves made with the `backupsaves` command are never
deleted, also when you do not keep your settings: they stay in `CWAccess\saves-backup`.

### How the setup works

Chainsaw Warrior is built with Unity 4, which the usual mod loaders (BepInEx, MelonLoader) do not support.
The setup therefore adds one line to the game's `Assembly-CSharp.dll` on your computer: at the start of
`CUIManager.Initialise` it calls `CWAccess.Boot.dll`, which loads the mod from the `CWAccess` folder.
Your original file is kept as `Assembly-CSharp.dll.cwaccess-original` and is put back by Uninstall.
Nothing else in the game is changed. If the mod fails to start, the reason is in `CWAccess\boot.log`
and the game runs normally without it.

The setup checks before it changes anything: a missing file, a game version it does not know, or a mod file that
another program holds open stops it with the game as it was, so an update never leaves old and new files mixed.
A line of a translation that the setup cannot use (a stray `{`, or placeholders that differ from English) is shown in
English, and named with the reason in the setup log, `%TEMP%\CWAccess-Setup.log`.

An update from GitHub is installed only when it is signed: each release has `SHA256SUMS.txt`, the checksums of the zip
and the setup, and `SHA256SUMS.txt.sig`, a signature of that file made with the maintainer's private key. The setup
checks the signature with the public key built into it, then checks the downloaded files against the checksums, before
anything in the game folder is changed. A release without these files, or a file that does not match, is not installed;
download the setup from the releases page instead. Setups before 0.3.9 do not check this.

#### Command line

`CWAccess-Setup.exe [--quiet] [--force] [--install | --update | --repair | --uninstall] [--game "folder"] [--mod-language code] [--start-game]`

| Option | Also written | What it does |
|--------|--------------|--------------|
| `--install` | `/install`, `-install` | Installs or updates at once, without asking first. |
| `--update` | `/update`, `-update` | As `--install`, but the window looks on GitHub first and installs a newer version from there; when GitHub cannot be reached it installs nothing. The setup uses it when it restarts as administrator during an update. With `--quiet` nothing is looked up. |
| `--repair` | `/repair`, `-repair` | Only adds the mod's loader to the game again, as after a Steam update; the installed version of the mod stays. The setup uses it when it restarts as administrator to do that. |
| `--uninstall` | `/uninstall`, `-uninstall` | Opens the setup ready to uninstall and asks first; with `--quiet`, uninstalls without asking and keeps your settings. |
| `--quiet` | `/quiet`, `-quiet`, `--s`, `/s`, `-s` | No window: installs or updates from the files built into the setup (a setup built without them, such as a developer build, only sets up the loader for the mod files already in the game folder), or uninstalls with `--uninstall`. |
| `--force` | `/force`, `-force` | With `--quiet`: installs the setup's version even when a newer version of the mod is installed (without it quiet mode stops with exit code 6, as the window asks first). |
| `--game "folder"` | `/game`, `-game` | The game folder, the one with `CWSteamPC.exe`. Without it the setup looks in its own folder, the folder above it, then Steam's libraries (Steam itself is found wherever it is installed, through the folder it gives in Windows' registry). A folder that is not the game's is never swapped for another copy: the window says so, quiet mode stops with exit code 2. |
| `--mod-language code` | `/mod-language`, `-mod-language` | The mod's language in the game (`th`, `en`, `auto`), written to `CWAccess.ini`; the window also uses it for itself and ticks the box that gives the mod this language in the game. |
| `--start-game` | `/start-game`, `-start-game` | When the setup finishes, starts the game through Steam and presses Play in its settings window (the window ticks "Start Chainsaw Warrior after installing"). |

Options are not case-sensitive. Do not end the folder with a backslash: in `"D:\Games\ChainsawWarrior\"` Windows reads
the last quote as part of the folder.

Quiet mode prints what it does in English (seen only when redirected, for example
`CWAccess-Setup.exe --quiet > setup.txt`) and writes it to `%TEMP%\CWAccess-Setup.log`. To wait for it and read its
exit code: `start /wait CWAccess-Setup.exe --quiet` then `echo %ERRORLEVEL%` in a command prompt, or
`(Start-Process CWAccess-Setup.exe --quiet -Wait -PassThru).ExitCode` in PowerShell.

| Exit code | Meaning |
|-----------|---------|
| 0 | Done (also when there was nothing to uninstall). |
| 1 | Another error, named in the log: for example a mod file in use, or a `--mod-language` that is not a language code (then nothing is changed). |
| 2 | Chainsaw Warrior was not found, or the `--game` folder has no `CWSteamPC.exe`. |
| 3 | The game is running: close it first. |
| 4 | Nothing to install: the setup has no package built in, and the mod's files are not in the game folder. |
| 5 | Windows did not allow writing to the game folder: run the setup as administrator. |
| 6 | A newer version of the mod is installed than the one in the setup: nothing was changed. `--force` installs the setup's version anyway. (When a Steam update removed the loader, the newer version's loader is put back instead, with exit code 0.) |

## Keys

Press **F1** on any screen to hear the keys that work there. Nothing opens: the mod works out the keys from what is
on the screen (a slider, a checkbox, cards, a Back button...). Press **Shift+F1** for the list of every key of the
mod and the sound cues (Up/Down to go through it, Enter on a cue plays it, Escape or Backspace, or Shift+F1 again, to
close).

While the game fades from one screen to the next, a press would land on the screen that is going away. So until the
new screen is there, the keys that press something (Enter, Space, 1 to 4, F, Escape, Backspace and Shift+E) do
nothing and the mod says "One moment, the screen is changing."; press the key again when the new screen is announced.
The mod's own lists (Shift+F1, F2, the equipment list and the game log) work as usual.

### Everywhere

| Key | Action |
|-----|--------|
| Up / Down arrows, Tab / Shift+Tab | Move through the items of the screen (hold an arrow to keep moving) |
| Home / End | First / last item |
| Page Up / Page Down | Previous / next group of items (the sections of the Shift+F1 list and of the settings, the pages of the game's Help, the parts of the board, the cards and buttons of card screens, the achievements); in a long list without groups such as the game log, 10 items |
| Enter | Press the button, choose the card (discarding an item, and leaving the Remote Camera's cards, take a second Enter on the same card) |
| Space | Press the button; on card pickers only select the card |
| Enter and 1 to 4 on the number pad | The same as Enter and 1 to 4 |
| Left / Right arrows | Change a slider or setting; switch the equipment tab |
| I | Details of the focused item: everything printed on a card, what a choice of the game board does, what a sound cue means; an item without details is said again |
| Escape or Backspace | Back / cancel / close a list; on the game board: pause menu |
| A letter | Jump to the next item starting with that letter, in every list (when the mod speaks Thai, the game's English name on screen counts too); on the game board only the letters that are not board keys |
| F1 / Shift+F1 | Keys of this screen / open or close the list of all keys and sound cues |
| F2 | Open or close the mod settings |
| F5 | Say where you are again |
| F12 | Find the screen reader again (after starting or closing NVDA or JAWS) and say which voice speaks ("Speech through NVDA.") |
| Control | Stop speech |
| Control+Shift+D | Write what is on the screen to `CWAccess\CWAccess.log`, for a bug report |

The mod's lists (your equipment with E, the game log with L, all keys with Shift+F1, the settings with F2) close with
Escape or Backspace, or with the key that opened them pressed again. A list opened from another list goes back to that
list when it closes, and the screen or list underneath keeps the item you were on.

### Game board

| Key | Action |
|-----|--------|
| Up / Down arrows, Tab / Shift+Tab | Move through the message, the choices, the card, the status and the buttons |
| Home / End | First / last item (the message, the pause menu) |
| Page Up / Page Down | Previous / next part of the board: message, choices, card, status, buttons |
| Enter or Space | Use the focused choice or button |
| 1 to 4 | Use choice 1 to 4 (Shoot, Hand-to-hand, Escape, Next card...), also on the number pad |
| F | Turn over the house card |
| A | Say the available choices |
| R | Repeat the last message |
| C | Describe the current card (room, enemy, trap, other enemies present, combat round) |
| S | Full status |
| W | Wounds, endurance, venom and radiation |
| H | Hand-to-hand, marksmanship, reflexes and skill |
| T | Time left (and whether it is night) |
| N | Which deck and card you are on, cards left to escape the building |
| D | Last dice roll |
| P | Equipment points |
| E | List your equipment (Up/Down, I for the whole card; Escape or Backspace, or E again, to close) |
| Shift+E | Open the game's equipment card screen |
| L | Game log: everything that happened, newest last (Escape or Backspace, or L again, to close) |
| I | What the focused choice does; on the card, the whole card |
| Another letter | Jump to the next item starting with it |
| Escape or Backspace | Pause menu |

The choices are said by what they do: where the game shows the same button text for different choices ("Next",
"Use Item", "Roll") or an unclear one ("HtH"), the mod gives each its own name, such as "Next card", "Use item on the
trap", "Roll Reflexes" or "Hand-to-hand"; "Next" on a trap is "Face the trap". I on a choice explains what it does,
what it costs and what can go wrong. Outside a game (while a game is being made or has just ended), the board's keys
say "Not in a game."

### Setup window

`CWAccess-Setup.exe` is a standard Windows window. The focus starts in the **Events** box. Each new event is read out
as it happens while the setup window is in front (events that come together are read together), and your place in the
box stays where you left it, so you can read the events again with the arrow keys at your own pace.

| Key | Action |
|-----|--------|
| Tab / Shift+Tab | Setup language, the two check boxes, Events, then the buttons row by row |
| Up / Down in Setup language | Hear the languages; **Enter** (or leaving the box) switches the setup to the chosen one |
| Alt+L / Alt+E | Go to the Setup language box / the Events box |
| Alt+M / Alt+S | Tick or untick **Use the setup language for the mod in the game** / **Start Chainsaw Warrior after installing** (both act when you install or update) |
| Alt+I, C, F, G, U, R, O | Install or update, Check for updates, Choose game folder, Start the game now, Uninstall, Read me, Close |
| Escape | Close. During an install it first asks whether to stop the download, and while the files are written it waits a few seconds |
| In the update question: Alt+W, Enter, Escape | What's new (the notes, focused first), Yes, No |

In Thai the letters are Thai: ภ, ม, ร, เ for the boxes; ต, ห, ล, ก, ถ, อ, ป for the buttons; ม, ใ, ไ in the update
question.

## What is spoken automatically

- Every message of the game's message box (encounters, rolls needed, results, tutorials).
- The room on each new card, and the card when it is turned over: its name and kind, the hand-to-hand rating it
  prints, whether you can escape from it (Escape is offered from the second round of the fight, and only when the
  card turned over allows it; a wandering zombie keeps the rule of the card it joins) and its text. An enemy that
  joins the fight, such as a wandering zombie, is said the same way. The card the game sets and reshuffles at once
  when you escape the building is not said.
- The warning a carried Sonic Amplifier, Heat Detector or Geiger Counter gives about the face-down card, which the
  game shows only as a picture: "Sonic Amplifier warning: use it before you turn over the card". It is always said.
- Every dice roll the game shows, yours and the enemy's: each die and the total ("Dice: 2 and 5, total 7."), what a
  bonus makes of it ("Dice: 4. Plus 18 makes 22.") and, when the best of several tries counts, each try and the
  best ("Rolls: 2, 6 and 1, best 6. Plus 6 makes 12.").
- The choices available whenever they change.
- Changes of wounds, endurance, venom, radiation, hand-to-hand, marksmanship, reflexes, skill and equipment points,
  including the wound, venom or radiation that ends the game; each stat rolled during character creation (always
  said). The skill is said only once it has been rolled: before that, H and S say it is not rolled yet.
- Equipment gained or lost (also a second copy of a card you already have), uses left and spare clips.
- The time left every 10 minutes of game time (F2 changes how often, or switches it off), and nightfall, which is
  always said, with the time left ("Night has fallen, 30:00 left").
- The tutorial boxes (always written to the game log too, so L reads the last tip again), screen titles, questions
  and the end of game result. The game's question box (quit, overwrite
  a save, reveal the shop's cards) starts on **No**, so an Enter too many changes nothing; Escape or Backspace also
  answers No, and afterwards the focus is back on the button that asked.
- **The end score:** the game shows the score before it adds the time bonus and takes off wounds, venom and
  radiation. When the final score (the one kept as your best) differs, the mod says it and what changed it.
- **Saving and loading:** "Game saved in slot 2" (and whether an old save there was replaced), an empty slot that
  cannot be loaded, and a save that could not be loaded.
- **Options:** the volumes are said exactly as the screen shows them; Left and Right move them to the next multiple
  of 5. The third difficulty is called Classic, as in the game's description ("Classic version!"); its button on
  screen says "hard".
- Buttons that open a web page (Twitter, Facebook, the Lords of the Night store page) say "opens a web page".
- When Steam cannot be reached, the game shows only a message: the mod says what to do and adds a **Close the game**
  button.
- Every achievement as soon as it is unlocked, with its name and description in the mod's language: those the game
  unlocks (winning on a difficulty, Fisto, Chain of Skulls...) at once, and those Steam unlocks from statistics (kill
  counts, damage taken, endings seen) as soon as Steam has stored them. Each is said once. Progress that Steam shows
  in a pop-up ("Zombie Zapper, 50 of 200") is said too, once for each new number (F2 can switch it off). Both are
  also written to the game log (L).
- **The intro comic:** its five scenes are pictures with speech bubbles. The mod describes each scene, with all of
  its captions and dialogue, when it starts (F2: "Describe each intro comic scene when it starts"); the first item of
  the comic screen repeats the description. With the descriptions off, the mod says only how to move through the
  comic. After the fifth scene it says to press Continue to start the game.

Changes of stats and equipment, the time, nightfall and achievements also go into the game log (L). Switching an
announcement off in F2 silences only its speech: its sound cue and its line in the log stay.

### Cards and equipment

The game shows two cards at a time in a carousel. The mod lists **all** cards of the choice instead: move with
Up/Down or Tab/Shift+Tab, Home/End for the first and last item, Page Up/Page Down between the question, the cards, the
tabs and the buttons, or a letter to jump to a card; press **I** for the whole card. F1 says the keys of the card
screen you are on.

- **The equipment shop:** Enter or Space buys a card or puts it back. When the game refuses, the mod plays the
  unavailable sound and says why: not enough points, only one gun, only one heavy weapon, 13 cards at most, or special
  cards, which cannot be bought. Left/Right switch between the tabs (Clothing, Devices, Guns, Hand-to-hand, Heavy
  weapons, Special), and **P** says the points and items left. **Show the cards you selected** lists your picks of
  every kind and says how many there are; a tab goes back to the shop's cards. On Medium and Classic (the "hard"
  button) difficulty the shop cards are face down, and the mod says only what a sighted player can see; on Medium,
  the **Buy Reveal (2 Points)** button turns them face up.
- **A dump:** only the dump's kind of card is offered. Enter or Space takes a card or puts it back, then press
  Continue; Left/Right say that only this kind can be taken, P says the items left.
- **Choosing one card** (a weapon to shoot with, an item to use, an enemy to fight): Enter chooses at once, Space only
  selects. Two choices that cannot be undone take a second Enter on the same card: the first Enter selects the card
  and says what the second will do. They are discarding an item, and going on from the Remote Camera's look at the
  next cards. Where the game has tabs on your own cards (discarding, refilling or reloading an item, using an item
  before moving on), Left/Right switch them; elsewhere P and Left/Right are not used on these screens (P jumps to a
  card like any letter).
- **Your equipment cards screen** (Shift+E on the board) only shows your cards: they are read, nothing is chosen;
  Left/Right switch its tabs.
- The question of a picker is always the current one, also where the game leaves an old one on screen (reloading a
  weapon, attaching a C.A.T.S after choosing it) or shows the C.A.T.S question by mistake (using an item on a cleared
  card).
- On the enemy picker the game's highlight follows the card you are on (when it is one of the two on screen), so
  anyone watching sees it.

Guns list the score needed with 2 dice against each kind of target, already adjusted for your marksmanship
and a CATS sight, as printed on the card.

### Achievements and best scores

The main menu's **Achievements and best scores** screen has your best score on each difficulty and the game's three
achievements. The mod adds a **Steam achievements** group after them (Page Down jumps there): every Steam achievement
of the game with whether you have it and what it asks for, which otherwise only Steam's overlay shows.

## Settings (F2)

Everything the mod does can be changed in the game with **F2** and is saved at once in `CWAccess\CWAccess.ini`. In
the list, Up and Down move, Home and End go to the first and last setting, Page Up and Page Down go from group to
group (Speech, Sound cues, Other), Enter or Space switches a setting on or off or goes to its next value (on a volume it
plays the sound), Left and Right change a number, a volume, the language or the speech output, I says what a sound cue
means, and Escape or Backspace closes the settings.

If `CWAccess.ini` cannot be read when the game starts (another program, such as a virus scanner, still holds it after
a few tries), the mod uses the default settings and leaves the file as it is, so your settings come back the next time
the game starts; changes made with F2 then last until the game closes. Saving writes a new file that then takes the
old one's place, so a game that stops halfway never leaves half a file.

- **Language** of the mod: automatic (the system language when the mod has it, otherwise English), English, Thai, or
  any other language file in `CWAccess\Languages`.
- **Speech output**: automatic (NVDA when it runs, otherwise JAWS or the Windows voice through the mod's helper), or the
  helper even when NVDA runs, so the game has a voice of its own.
- Showing the speech on a **braille display** through NVDA (on by default), also while the mod's helper speaks.
- Saying the kind of control (button, slider) or only names.
- **Saying the position** of the item in the list of the screen ("New Game, button, 1 of 10"; on by default). The
  cards of card screens always say their own place among the cards of their kind ("2 of 7").
- Each kind of announcement, all on by default: choices, dice, stat changes, equipment, the room of each new card, the
  whole card or only its name when turned over, the hint to turn over a new card, tutorial boxes, repeating the last
  message on the board, the description of each comic scene as it starts, and Steam's achievement progress (an
  unlocked achievement is always said). Switching one off silences only its speech: sound cues and the game log (L)
  stay.
- How often the **time left** is said: every 10 minutes by default; F2 goes from off to 60 minutes in steps of 5.
- **Sound cues** on or off, their overall volume (70 by default), and the volume of each of the 25 cues (100 by
  default). Volumes go from 0 to 100 in steps of 10; Left and Right change a volume and play its sound, and I says
  what a cue means.
- Writing the speech to `CWAccess\CWAccess.log`, and **Reset all settings to their defaults** (press Enter twice within
  3 seconds).

In the file, a switch is `True` or `False` (`1` and `0`, `yes` and `no`, `on` and `off` work too), and a number out of
range is brought into range. A value the mod cannot read keeps its default, and a name it does not know is left out
when the file is saved again; `CWAccess.log` lists both. The only setting F2 does not show is `CommandFile`, a
developer switch for testing the mod: see [Building from source](#building-from-source).

## Sound cues

Short generated sounds (no sound files) for: moving, the edge of a list, pressing a button, unavailable or refused,
switched on and off, a new screen, lists opening and closing, new choices, a new face-down card, a card turned over,
an enemy, a trap, a safe room, dice, wounds lost and healed, venom or radiation, items gained and lost, cards selected
and unselected, the clock, and nightfall. Shift+F1 lists them all; Enter on one plays it.

## Languages

Everything is spoken in **English** or **Thai** (ภาษาไทย): the mod, its setup, and the game's own texts (menus,
choices, every card, equipment, traps, messages, tutorials, help, endings), and the names and descriptions of all
23 Steam achievements. Only names stay as they are: the people in the credits, the companies, and a few equipment
names (StunNux, C.A.T.S). Choose the language with **F2**. **Automatic** speaks the Windows display language whenever
the mod has a file for it, whatever language that is: a file named with the language's code (`sv.txt`), else one for a
region of it (`pt-BR.txt` for Portuguese), else one whose `# Language:` header names the language in English
(`# Language: Svenska (Swedish)`); otherwise English. The game's English stays on screen, because its fonts have no other
alphabets; only the speech changes.

The game's instructions for the mouse ("press on the card-back to turn it over", "press and hold any card to expand it",
"see top-left") are spoken with the mod's keys instead ("press F to turn the house card over", "press Enter on a card
to choose it, or I to hear everything printed on it", "T says the time left"), in English, in Thai and in any language
that has no line of its own for them. The screen keeps the game's text.

**Changes take effect at once:** while a language is in use, saving its file (or `strings.txt`) reloads it in the game
within 2 seconds, and the game says "Language file reloaded". No restart is needed to try a translation.

### Translating

Two kinds of files, both plain text (`key = text`, `\n` for a line break, `#` for comments, `# Language: Name` header):

- **The mod and its setup:** `CWAccess\Languages\<code>.txt`. Start from **`Languages\template.txt`** (every English
  text of the mod, and the setup's texts under `[setup]`): copy it to `de.txt`, `es.txt`... (name it with the
  language's code, and give its name with the English one in brackets in the header, `# Language: Deutsch (German)`,
  so that **automatic** finds it), translate the right side, and keep `{0}`, `{1}` as they are (braces are only for
  them: a line with other ones or a stray `{` or `}` is said in English).
- **The game's own texts:** `CWAccess\Languages\game\<code>.txt`, with `[keys]` (the game's text keys) and `[texts]`
  (texts on screen that are not in the game's text table). Start from **`Languages\game\template.txt`**: the mod writes
  it on your computer from the game itself (the game's texts are not shipped with the mod), and adds the texts of each
  screen as you visit it. Keep `%words` such as `%name`: the game fills them in. Filled-in parts that are known texts
  (an enemy's name, the deck number) are translated too. The game's instructions for the mouse are given there in the
  keyboard wording the mod speaks: translate that.

Every language file is divided into groups, each starting with a line `##### Group name`, so you can search for
`#####` (or for the group) to jump to the texts you want:

- the mod: General speech, Screens and menus, Keys and help, Game board, Cards and equipment, Achievements,
  Mod settings, Sound cues, and The setup program;
- the game: Menus and screens, Character creation, Messages, Enemies, Traps, Rooms, Equipment, End of game and
  achievements, Other texts, and Screen texts.

**A translation does not have to be complete.** Every line that is missing or left empty is said in English, and so
is every line that would come out wrong: a `{0}` that differs from the English, a stray `{`, or a `%word` of the game
left out (the enemy's name would be lost). `CWAccess\CWAccess.log` lists the lines that were skipped. A new language
costs no more than English while you play: it loads in a fraction of a second, and texts already translated are
remembered, since the screens are read again several times a second.

A personal `CWAccess\strings.txt` (same format, `key = text`) replaces single texts of the mod, in whichever language is
in use, English too, and is kept by updates (the shipped language files are replaced by updates). It can change:

- any line of `Languages\template.txt` above `[setup]`, for example `hint_turn_card = F turns the card.`;
- the name of a choice of the game board: `action_` and the game's own name of the choice, as in the template's
  `actionhelp_` lines, for example `action_AT_Ranged = Fire` for Shoot (otherwise a choice keeps the name on its button).

It cannot change the game's own texts (cards, messages, tutorials: those are in `Languages\game\<code>.txt`) or the
setup's texts. Its lines follow the same rules, except that a line may leave out a `{0}` it does not want said; a line
with a stray brace, or with a `{0}` the English text does not have, is said in English and listed in the log. Saving
it reloads it in the game, like a language file.

## Building from source

Requirements: Windows, the .NET SDK (6 or newer), and Chainsaw Warrior installed (the mod compiles against the
game's DLLs, which are not part of this repository).

```powershell
.\tools\fetch-deps.ps1      # HarmonyX/MonoMod and the NVDA controller client into lib\
.\tools\package.ps1         # builds, runs the tests, makes dist\ChainsawWarriorAccess-vX.Y.Z.zip, CWAccess-Setup-vX.Y.Z.exe and their signed checksums
dotnet test tests\CWAccess.Tests
```

Releases are signed. Once, on the computer that makes releases, run `.\tools\new-signing-key.ps1`: it writes the
private key to `%APPDATA%\CWAccess\update-signing-key.xml` (back it up, never commit or share it) and the public key to
`src\CWAccess.Installer\update-key.xml` (commit it; it is built into the setup). `package.ps1` refuses to run without
both, then writes `dist\SHA256SUMS.txt` and `dist\SHA256SUMS.txt.sig`. Upload all four files in `dist` to the GitHub
release, or the setup's updater refuses it. `-SigningKey path` or `CWACCESS_SIGNING_KEY` names a key kept elsewhere.

`tools\fetch-deps.ps1` checks the third-party files in `lib\` on every run, also those already there: each Harmony file
against its SHA-256, and the NVDA client's signature by NV Access. A file that fails is never put into, or shipped
from, `lib\`; delete the folder and run the script again.

`.\tools\check-languages.ps1` checks the language files against `Languages\template.txt` without the game (no unknown
key, the same `{0}` placeholders as English), so it can also run where the game is not installed, such as on GitHub.

`package.ps1` also checks that `Entry.Version` in `src\CWAccess\Entry.cs` is the `<Version>` of `Directory.Build.props`,
and every program file of the release for signs of a file-infecting virus before you publish. It never copies anything
into the game.

While developing, `dotnet build src\CWAccess\CWAccess.csproj` copies the mod straight into the game's `CWAccess` folder
(close the game first); `-p:DeployToGame=false` only builds it.

### The game in another folder

The build finds the game's DLLs in the default Steam folder, `C:\Program Files (x86)\Steam\steamapps\common\ChainsawWarrior`.
When the game is somewhere else, give its folder to the build and to the tests:

```powershell
.\tools\package.ps1 -GameDir "D:\Games\ChainsawWarrior"
dotnet build src\CWAccess\CWAccess.csproj -p:GameDir="D:\Games\ChainsawWarrior"
dotnet test tests\CWAccess.Tests -p:GameDir="D:\Games\ChainsawWarrior"
```

The tests read the game's files from the folder their build compiled against (the test project writes it into the
test assembly), so the one setting serves both. `CWACCESS_GAME_DIR`, which older instructions gave the tests, still
works when it names the same folder; when it names another, a test fails and says which folder to build with.

### Debug commands

For testing, `CommandFile = true` in `CWAccess.ini` makes the mod read commands from `CWAccess\commands.txt` (one per
line; it looks five times a second and removes the file once read) and keep running in the background. Each line goes
to `CWAccess\CWAccess.log` after `[cmd]`; a line that cannot be run is followed by a `[Warn]` line that says why (an
unknown command, a key, field, game state or number that does not exist, no game in progress). Commands, keys, fields
and names of the game's states may be written in any case. Besides keys there are commands that set up rare
situations, so every part of the game can be checked without waiting for it to come up. The game runs on the
player's own Steam account, so start each test with `sandbox on`: test games then leave the player's achievements,
statistics, leaderboard scores, saves and best scores as they were.

| Command | Effect |
|---------|--------|
| `key DownArrow`, `key E shift`, `key F1 ctrl shift` | press a key (Unity's KeyCode names: `Return`, `Escape`, `Alpha1`, `F`...), with Shift or Control held |
| `say text` | speak the text |
| `state` | write the screen, the mod's screen and, in a game, its state and choices to the log, on the line after the command |
| `dump` | write the objects of the screen and the mod's items to the log (Ctrl+Shift+D does the same, also without `CommandFile`) |
| `dumpgo HelpGuide_Contents` | write a shown object and everything under it to the log |
| `dumptexts` | write the game's text table to `CWAccess\game-texts.txt` |
| `dumplabels` | write the texts of every label of the scene that are not in the game's text table to `CWAccess\labels-<scene>.txt` |
| `dumpcards` | write every house and equipment card to `CWAccess\cards.txt` |
| `gametemplate` | write `CWAccess\Languages\game\template.txt` again |
| `card Agent09` | put that house card on top of the deck while a card lies face down (`dumpcards` lists them) |
| `give Laser` | add an equipment card (part of its name) |
| `stat mnWounds 3` | set a player value (`mnExitRounds`, `mnBypassRounds`, `mnCurrentTime`, `meSkill ST_Hiding` ...) |
| `skill ST_Climbing` | change the skill |
| `gamestate GS_ResponceLucky` | jump to a game state (lucky shot, losing equipment ...) |
| `screen SteamError` | show a screen of the current scene (a name that is not there lists those that are) |
| `endscreen lose_venom` | show the game-over screen without ending the game (no scores or Steam stats; `lose_time` when no ending is given) |
| `speech host`, `speech auto` | speak through the mod's JAWS/SAPI helper even when NVDA runs / choose the voice automatically again |
| `shot comic/s1_001` | save a screenshot in the `CWAccess` folder (`shot.png` when no name is given) |
| `perf 10` | measure for 10 seconds how long the mod's work takes each frame (written to the log) |
| `achievements` | list the game's achievements, which are unlocked, and what the mod says for each (changes nothing) |
| `keybindings` | list key bindings the game itself has on buttons, which would act on keys besides the mod (there are none; changes nothing) |
| `steamachievements` | list Steam's own achievements of the game with their names and descriptions (changes nothing) |
| `clearachievement ACHIEVEMENT_FISTO` | lock that achievement again in Steam, for one a test unlocked (`achievements` lists which are unlocked) |
| `stats` | write each statistic the game keeps in Steam (kills of each enemy, damage taken, each ending, endings seen) to the log (changes nothing), to compare before and after a test |
| `setstat stat_ending_lose_wounds 0` | set one of those statistics in Steam, for one a test game changed (`stats` names them). Steam keeps the old value when its rules for the statistic do not allow the new one, and the log then says so |
| `achievementsay ACHIEVEMENT_WIN_HARD` | say what the mod says when that achievement is unlocked (Steam is not touched) |
| `achievementprogress ACHIEVEMENT_KILLS_TOTAL 5` | show Steam's progress pop-up for it (5 of 100, or 1 of 100 without a number; changes nothing), to check that the mod hears and says Steam's reports. The mod says each number once, so give a new number to hear it again |
| `sandbox on`, `sandbox off`, `sandbox` | keep the game's own writes to the player's Steam account back while testing, or let them through again (`sandbox` alone says which). Kept back: achievements, statistics, leaderboard scores and the files in Steam Cloud (the saves, and the best scores in `meta.dat`). Saving then does nothing, and a game that ends still shows its end screen. Each write kept back is logged after `sandbox: kept from Steam:`. Off whenever the game starts, and turned on only when every way the game writes to Steam is patched. `deletesave`, `restoresaves`, `bestscore`, `clearachievement` and `setstat` still write, on purpose |
| `backupsaves` | copy the game's save files (the three slots and `meta.dat`) from Steam Cloud, byte for byte, into a new folder in `CWAccess\saves-backup` named by the time, with `complete.txt` naming the save files that were not there (changes nothing; an older backup is never touched). When a save file cannot be read, no backup is made |
| `deletesave 3` | delete save slot 3 with the game's own deletion, from Steam Cloud too (the game has no button for it); "Continue" no longer points at it. For testing saving into an empty slot and loading an empty one |
| `restoresaves` | put the save files of the newest `backupsaves` back into Steam Cloud, checking each, and delete a save that was not in Steam Cloud when that backup was made (as its `complete.txt` says; a backup without it deletes nothing). Run it after a test that saved over or deleted a slot |
| `bestscore easy 0` | set a best score (`easy`, `medium` or `hard`, as the Achievements screen names them) in `meta.dat` in Steam Cloud, for one a test game changed; the rest of the file stays as it was |
| `help` | write every command and what it takes to the log |

Switch `CommandFile` off again afterwards.

### Projects and tests

- `src/CWAccess` - the mod (C#, .NET 3.5 for the game's Unity 4.6 Mono runtime, HarmonyX patches).
- `src/CWAccess.Boot` - the tiny loader the game calls; loads the mod and logs any failure.
- `src/CWAccess.Installer` - `CWAccess-Setup.exe`: installer and updater (Windows Forms, Mono.Cecil).
- `src/CWAccess.SpeechHost` - speech through JAWS or SAPI for players without NVDA.
- `tests/CWAccess.Tests` - unit tests (xUnit), run one at a time because the mod keeps its state in static fields.

The tests run the mod's own code outside the game, where Unity's engine does not exist: the screens, buttons and labels
are stand-ins the tests make, while the game's data (a game in progress, its player, cards, texts and achievements)
are the game's own classes, filled in by the tests. They check the language files (their format, the Thai
translations of the mod, the setup and the game's texts, their groups, the templates, live reloading, a partly
translated language, that every text is used and every Thai line names the same keys), the translation of the
game's texts and the keyboard wording of its mouse instructions, settings and the F2 panel, sound cues, every key
through the mod's key handler (also while the screen fades), that F1, Shift+F1 and this README name the same keys,
moving through lists (groups, positions, letters, the key that opened a list closing it), what the board says (choice
names and explanations, the card, a detector's warning, the combat round), the card, dice and status texts, the
announcements as a game changes (stats, the fatal blow, nightfall, the skill, creation rolls), achievements and their
progress, the patches each starting on their own, the menus (the question box, volumes, saving and loading, the end
score), the speech queue and its thread (NVDA, the speech helper, Braille, F12), the speech helper's messages, the
debug commands' checking of their arguments, the mod's own tools (log, reflection, texts, timing), the installer on a
copy of the game's DLL (install, update, uninstall, quiet mode, the loader, setting the mod up again after a Steam
update, broken translations), the setup's requests to GitHub giving up when nothing answers, the setup window (names,
descriptions, Tab order, the language box, the events box and access keys in every language), that every version
number is the same, and that
the private fields and methods the mod reaches by name, the methods it patches, the loader's hook and the screens it
knows exist in the game's `Assembly-CSharp.dll`.

They do not run the game: Unity drawing and switching screens, the game's own rules, real key presses, NVDA, JAWS or
SAPI speaking, sounds playing and Steam are checked in the running game, with the debug commands above. The names of
the objects on screen and the game's text keys the mod looks up are not checked by the tests either.
`CWACCESS_UPDATE_LANGUAGES=1` rewrites `Languages\template.txt` after adding texts and puts every language file back
into its groups.

This repository contains no code or assets of the game.

## License

MIT, see [LICENSE](LICENSE). Third-party components: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
Chainsaw Warrior is © Games Workshop; this is an unofficial fan-made accessibility mod.
