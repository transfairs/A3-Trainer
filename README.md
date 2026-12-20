<div align="center">

<img src="help/img/logo.png" width="96" height="96" alt="A3-Trainer logo">

# A3-Trainer

[![⬇️ Download](https://img.shields.io/badge/⬇️_Download-latest_version-73CB39?style=for-the-badge)](https://github.com/transfairs/A3-Trainer/releases/latest/download/A3-Trainer-Latest.zip)
[![📖 Online help](https://img.shields.io/badge/📖_Online_help-A3--Trainer-4A9A21?style=for-the-badge)](https://transfairs.github.io/A3-Trainer/)

</div>

Trainer for **Anstoss 3**. Edits players, club and manager.

## Requirements

- **Anstoss 3 version 1.40**. The exes on the CD (1.0 and the official patch 1.10) are separate
  builds with a different memory layout; the trainer reports them as unsupported.
- A loaded save game (career). In the game's main menu the trainer waits.
- Windows, or Linux with Wine/Proton (start the trainer in the same Wine prefix as the game).
  `A3-Trainer.exe` needs .NET Framework 4.0 (Windows XP SP3 and later). On **Windows 2000**
  (Service Pack 4), **98 SE** and **ME** use `A3-Trainer-Win98-2000.exe` (in every release and in
  `A3-Trainer-Latest.zip`) with .NET Framework 2.0, on 98 SE and ME without a service pack; it has the
  same features.

To get the game running on Windows 10/11 at all:

- `gl.cfg` in the game folder (normally written by the 3D setup `SGLSetup.exe`; without it the
  game quits silently), e.g. Direct3D in a window:
  ```
  DLL = d3d_dll.dll
  ColorDepth = 16
  FullScreen = FALSE

  BEGIN D3D
  forcewindow = TRUE
  TextureCacheSize = 8000000
  Driver = ""
  MipMapMode = 1
  TexelCenter = 0
  END
  ```
- Compatibility mode **"Reduced color mode: 16-bit"** („Mit 16-Bit-Farbe ausführen“) for
  `anstoss3.exe` (otherwise the window stays white).

## Features

**Players** of any club (own squad, next opponent, or any club picked by country and name above the
list), laid out in the tabs of the game's data editor:
date of birth, strength, talent, strong foot, shirt number, nationality and second nationality,
homegrown status (Fußballinländer), national player, retired from the national team or as captain,
skin colour, hair colour and type (including the fifth type only the game assigns), beard, main and secondary positions, skills ("+" and "−", outfield players and goalkeepers
separately), traits, character, health type (robust, injury-prone, knee problems, …), fitness,
freshness, form, heal injury, salary, appearance bonus, goal bonus, release clause, contract end,
leagues the contract is valid in, club and player extension options, guaranteed place in the
starting line-up, relationship and hobby, crowd standing (favourite/hate figure: lasting reputation and current
flag), first and last name and artist name (a new name is added to the game's name table the way the
game itself adds one, so it is kept in the save game), partner, children with names and birthdays.
Age and motivation are shown read-only. Season statistics as on the player info's season page: goals, assists,
cup and European goals, penalties and free kicks, substitute goals and appearances, own goals, appearances,
team of the day, caps, yellow, yellow-red and red cards per competition, a ban in weeks and the European ban.
For the whole team, condition and freshness can be set at once or frozen: the trainer then writes
them back every second for the club it was switched on for.
National teams: each country's club choice starts with `Nationalmannschaft`, which lists the national squad; its
players are edited like any other, and condition and freshness can be set or frozen for the whole national team.
Youth players are part of their club's squad and are edited like any player; the list shows them in green and
`Daten 1` names their team (A-, B- or C-Jugend). `Spieler → Amateure` opens the own club's amateur team, a club of its
own in the game. A player can be put on the transfer list or taken off it (tab `Wechsel`, saved with the player); the
game then offers him for sale as with its own listings.
**Transfers** (tab `Wechsel`): move a player to any club for a fee (in million DM), right away or at the season end.
The game makes the move at the next daily processing with its own transfer function (squads, line-up, money, contract
at the new club, news); up to 8 moves can wait for it. Loans aren't supported yet.
**New players** (tab `Neu`): create a player for any club, modelled on the selected one (position, strength, skills,
appearance, nationality, contract) with a new name and age and without statistics, injury or family. For the own club
and the next opponent, whose squads the game manages itself, the player is created at another club of the same country
and joins with a free transfer at the next daily processing. New players are saved with the game.

**Club** (`Verein → Eigener Verein` for the selected manager's club, `Verein → Anderer Verein` or the country and club
choice above the tabs for any other club; all tabs follow the club picked): name, short name and city, wealth at the start of the season (determines the bank balance), season income from the advertising boards and the outfitter, club image,
trouble with the association (standing from "ausgezeichnet" to "verzockt"), a points deduction of 3, 6 or 9 points for
the current season and withdrawing the licence (last place at once, relegated at the season end, from the first division straight to the Regionalliga; for German clubs the game's licence procedure in spring can lift a withdrawal set before it).
**Stadium** (`Verein → Eigener Verein`, tab `Stadion`): name and city, VIP places, seats and standing places, heaters, roof, running track
and condition per tribune, scoreboard and comfort (undersoil heating, heated seats, retractable pitch, seat cushions,
luxury boxes, floodlight); the capacity follows the places. While the game's stadium page is open, its copy is
changed as well, since the page writes it back when it is left.
**Club finances** (tab `Finanzen`): the overdraft (shown in brackets on the game's balance page) and the running
loans, which can be forgiven: they end and their sum moves to the wealth at the start of the season, so the bank
balance stays and only the debt is gone. The interest rates every club pays or gets: beyond the overdraft, within it,
on credit, the base rate of new loans (shorter for longer terms in the game; a loan keeps the rates it was taken with)
and the overnight deposit rate of the investments. The game sets new rates every season.
The tab also shows the club's legal form and floats a club on the stock market ("Zur AG machen") with the given
shares and issue price, as the game's own flotation does (without booking its proceeds); the game moves the price
from the next week on.
**Club investments** (tab `Anlagen`): the running investments with amount paid in, value and gain. A value can be
set (the game books the gain when the investment is sold), a new investment made like in the game's investment
dialog, and the index of every investment partner set (it moves the value of every club's investments with that
partner).
**Club board** (tab `Präsidium`): president and opposition leader (first and last name, birthday; the game swaps
both when the opposition takes over), founding date and the eternal table of the first division (games, points, goals,
goals conceded).
**Club identity** (`Verein → Eigener Verein`, tab `Identität`): fan name, number and kind of fans, the maximum
fan crowd, hooligans, board, financial power, region (north/south), media city, fan friendship (kept mutual) and arch
rival among the clubs of the same country.
**Club jerseys** (tab `Trikots`): both jersey sets like the club editor's: pattern (plain, stripes, halves, shoulders,
chest band, striped sleeves, centre stripe, checks, diagonal stripes), the two shirt colours, shorts, socks and ringed
socks, with a preview of each set.
**Season end** (`Verein → Saisonende`), for the next season end only: which clubs below the lowest played league
rise first in the main and side countries (the game draws the rest; in Germany up to four per Regionalliga, and none in
a German career's first season, when the Regionalligen are merged; England, France and Italy as main country and Spain
use their own rules and are left out), and the final order of the eight-club tables of the other countries, which
decides their champion and European places.
**Manager**: name, private wealth, board trust, popularity with the media, the public and the fans;
contract: salary, bonuses per point, cup round and title/promotion, the bonus for reaching the season goal, years left, the
exit clause on offers and the club's option to extend (written to the manager object and the data the game writes it back to).
**Manager person** (`Trainer → Manager`, tab `Person`): birthday (the age follows), nerves, manager level and the seven
competencies of the level in force (the game keeps a row per level and adds bonuses to the stored level). The tab also switches dismissals on or off for every manager (the new game's option "mit Entlassungen"; without
it the board never dismisses a manager).
**Career** (`Trainer → Manager`, tab `Karriere`): what the game's "Trainererfolge" page shows: titles and honours
(championships, cups, European cups, finals, European and world titles, trainer of the month, manager of the year),
manager years, dismissals and resignations, and games and wins as trainer per competition; the number of stations is
shown.
**Stocks** (`Trainer → Manager`, tab `Aktien`): the manager's depot as the game's "Persönliche Erfolge" lists it
(stock, shares, purchase price, value). Positions can be changed, added for any stock on the market (clubs that are an
AG and the companies) and removed, and the current price of a stock can be set. Holding more than half of the own
club's shares gives the board's full trust in the game.
**Club change** (`Trainer → Manager`, tab `Wechsel`): the manager moves to any league club of a country whose leagues
are played (no amateur teams, no club of another human manager) at the next daily processing, as when he accepts an
offer to start right away: he resigns, the old club gets a computer coach, and he takes over with the contract and
season goal the new club offers, with news and a career entry. The contract runs for at least two seasons, so it
doesn't end at the coming season end.
**Several human managers** (hot seat, up to 4): the squad, club and manager pages follow the manager
whose turn it is; with two or more, the `Trainer` menu lists them to look at another one.

**Game mechanics** (`Spielmechaniken`, only while trainer and game run; nothing of it goes into a save game):
`Interviews: Wirkung der Antworten zeigen` appends each interview answer's effects to its text in the game, e.g.
" [Fans -5, Vorstand -2]" (public, media, fans, board, reporter, team, a player).
`Spielgeschwindigkeit` runs the game from 0.1 to 4 times its normal speed, for the menus, the match ticker and the
3D match alike (the trainer redirects the game's clock `timeGetTime` in anstoss3.exe and activesim.dll; videos and
sound keep the real clock). A speed picked before the game runs is set once it is attached. While the game is in
front, Ctrl + Plus / Ctrl + Minus step to the next faster / slower speed and Ctrl + 0 goes back to normal (main
keyboard or numpad; the trainer has to be running).
`Überheblichkeit der Favoriten`: before each match the game may let a clearly stronger team play at 98, 90 or 70 %
of its strength ("overconfidence", more likely the lower its will to win). The trainer makes that two thirds or one
third as likely, or switches it off, by changing the factor in the game's formula (FUN_006F6FC7, four `imul` immediates);
it applies to all teams and to computed and 3D matches.

**Navigation**: the arrows at the left of the menu (or Alt+← / Alt+→) go back and forward through the pages shown.

**Help** (`? → Hilfe`): the online help, built into the trainer from the same page, so both say the same;
`? → Über` shows version, links and the log folder.

**Cheat Engine table** `A3-Trainer.ct` (included in every release): manager, wealth at the start
of the season, the own club's points deduction and licence, and base year as fixed entries. The script „Kader (eigener Verein und nächster
Gegner)“ reads both squads when activated and creates the trainer's fields for every player
(positions, talent, foot, nationalities and skin colour as drop-downs, skills "+"/"−", traits and
character as single bits). For loaded players the entries point to the working copy the game
writes back when saving. While the script is active it checks every two seconds whether the save
game, squad or opponent has changed and rebuilds the entries; expanded groups stay open. A fixed
squad list as in A2G (entries without a script) hasn't been found for A3 yet.

The squad entry is empty at first; it is filled by the script. Step by step:

1. Start Anstoss 3 and load a save game (the main menu has no squads yet).
2. Start [Cheat Engine](https://www.cheatengine.org/) and open the table: `File → Open` (or drag
   `A3-Trainer.ct` onto the window). If Cheat Engine asks whether to run the Lua script contained
   in the table, confirm.
3. Click the flashing computer icon at the top left („Select a process to open“). Pick
   `anstoss3.exe` in the list and click `Open`. The game's name now shows above the address list.
4. In the address list, click the empty box at the left of the entry „Kader (eigener Verein und
   nächster Gegner)“ so that an `X` appears (the box is in the „Active“ column). If Cheat Engine
   asks about the script, confirm.
5. After a moment the entry gets an arrow. Double-click the entry's name or click the arrow to
   expand it: it contains the players of your squad and of the next opponent, each with the
   trainer's fields. Edit a value by double-clicking it.

Leave the `X` in place: removing it deletes the player entries again.

## How it works (short)

- Player records `CDatenSpieler` are at a fixed address from `0x00C02550` (0x354 bytes per player).
- For the players of the loaded teams (own squad, next opponent) the game works on **working
  copies** („CSpieler“ cache, tree at `0x00A3D3C4`) and writes them back to the records when
  saving. The trainer therefore writes to the copy **and** the record.
- Players of other clubs have no working copy; the trainer writes only their record. The club list
  comes from the club keys in the player records (`+0x220`/`+0x221`), since the club index table
  can't tell a country without clubs from one whose clubs start at 0.
- Loaded clubs (own club, next opponent) have working copies too (6 slots from `0x00A6AB10`); club
  values are written to both as well.
- Transfers: `Controller/TransferInjector.cs` places a small stub in the game process and redirects the two
  calls of the daily transfer market to it. For each of up to 8 pending requests, the stub fetches both clubs and
  the player, lets the game build the new contract and calls its transfer function, then continues with the market. The
  redirects live in the running process only.
- New players: the game never creates players during a career, and the save game keeps all player records.
  A new player is a copy of the template in a free record (`+0x20` = 0) with the personal data reset, appended to
  a club's squad list (club record `+0x112` count, `+0x1F2` player numbers). A loaded club writes its working copy
  back over that list, so for one of those the player is placed at another club and moved with a transfer request.
- Club change: `Controller/ManagerMove.cs` redirects the two calls of the day's job offers (FUN_006695C8) to a
  stub that repeats that function's branch for an offer accepted to start right away, with the club chosen in the
  trainer: build the offer, resign, take over, copy the contract (raised to at least two seasons, as the game's offer may
  hold one and there is no negotiation) and season goal.
- Season end: `Controller/LeagueWishes.cs` redirects the three calls of the promotion shuffle (FUN_00675630) to
  thunks that call it and then move the wished candidates to the front of the drawn order, and the call of the final
  tables (FUN_006B2E88) to a thunk that gives the eight-club tables points in the wished order and clears all wishes.
- All addresses and field meanings are in `Controller/A3Addresses.cs`.

## Project layout

- `A3-Trainer/` (trainer), `A3-Trainer.Tests/` (xUnit), `help/` (online help, German).
- `Shared/` is a **git submodule** pointing to
  [Anstoss-Trainer-Shared](https://github.com/transfairs/Anstoss-Trainer-Shared): memory access,
  logger, window and view base, game observer, scaling, manifest, help CSS/JS and the changelog
  scripts, shared with the A2G-Trainer. Clone with
  `git clone --recursive https://github.com/transfairs/A3-Trainer.git`.
- Changes to Shared arrive automatically: the Shared repo's CI tests them with both trainers, then
  `.github/workflows/shared-update.yml` pulls in the new state (straight to main when the tests
  pass, otherwise as a pull request). Without a trigger the update runs daily.

## Build and test

As with the A2G-Trainer, use the full Visual Studio MSBuild (plain `dotnet build` doesn't work):
```bash
msbuild A3-Trainer.Tests/A3-Trainer.Tests.csproj /t:Restore,Build /p:Configuration=Debug
dotnet test A3-Trainer.Tests/A3-Trainer.Tests.csproj --no-build --no-restore
```

Windows 2000 build: the same sources against .NET Framework 2.0, into `A3-Trainer/bin/Win2000/Release/`.
`Shared/Compat/` supplies what .NET 2.0 lacks (LINQ, `Func`/`Action`, `HashSet`, `Tuple` and a few
.NET 4.0 methods) and is only compiled into this build. Code that uses further .NET 3.5/4.0 APIs breaks
it; the Shared CI, the Shared update workflow and the release workflow build it too.
```bash
msbuild A3-Trainer/A3-Trainer.csproj /restore /t:Rebuild /p:Configuration=Release /p:Platform=x86 /p:Win2000=true
```

## Help, release

- Online help: [help/](help/index.html), published at
  <https://transfairs.github.io/A3-Trainer/> (in the trainer: `? → Onlinehilfe`).
  On deploy, `pages.yml` copies `style.css` and `script.js` from `Shared/help/` next to it.
- Release: push a `vX.Y.Z` tag; `.github/workflows/release.yml` builds, tests and publishes
  `A3-Trainer-<tag>.exe`, `A3-Trainer-<tag>-Win98-2000.exe`, `A3-Trainer-<tag>.ct` and
  `A3-Trainer-Latest.zip` (both trainers, table, changelog). Run the pre-release check first.
- `A3-Trainer.Tests/CheatTableTests.cs` checks the addresses in `A3-Trainer.ct` (Lua tables `A`,
  `R`, `C`, name lists, fixed entries) against `A3Addresses.cs` and `Tables.cs`. Save the file
  without a BOM, otherwise Cheat Engine won't load it.
- Permanent download link for the latest version:
  <https://github.com/transfairs/A3-Trainer/releases/latest/download/A3-Trainer-Latest.zip>
- Analysis material (Ghidra project, dumps, structure notes `re/anstoss3/STRUKTUREN.md`) is kept
  locally in `re/` and not versioned (derived from the game code).

## Disclaimer

This tool accesses the game's memory directly. Use at your own risk. The project is not affiliated
with Ascaron or the developers of *Anstoss 3*.

## Known limitations

- **Motivation** is recalculated by the game from seven factors every time it is shown
  (`FUN_0070147E`); a written value doesn't stick. Hence read-only.
- A **player info window open in the game** writes its own copy back when it is closed. Close the
  player's info window in the game before saving in the trainer.
- Fitness: for goalkeepers the game shows a lower value than the stored one (display formula not
  decoded yet).
- **Beard** is stored but not shown: version 1.40 passes the skin colour to the 3D match in its place
  (the beard getter `FUN_007077AB` is a copy of the skin colour getter).
- Hot seat: which manager has the turn is taken from the club the game has loaded as its own; not yet checked with a hot-seat career.
- The **season end** choices (`Verein → Saisonende`) live in the running game, not in its save game; after a restart
  of the game they have to be set again.
- Suspensions, detailed skill values, clubs from countries other than Germany: not checked yet.
- The UI is built in code (no designer).
