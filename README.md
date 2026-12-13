# Sailaway Revival

Brings Sailaway (Steam app 552920) back to life for single-player sailing after
the official servers were shut down.

![A Nordic Folkboat sailing toward Sydney Heads](docs/screenshots/sailing.jpg)

*Sailing toward Sydney Heads in that afternoon's real wind and sea state, past a
coastline built from public elevation data.*

Nothing in this repository contains the developer's code or assets. It holds:

- **mod/**: gameplay changes, built against your own game files and hooked in
  by the patcher
- **patcher/**: patches *your own* `Assembly-CSharp.dll` in place, keeping a
  `.orig` backup. It always re-patches from the backup, so it can be re-run safely.
  - points the game at the stand-in server (`127.0.0.1:<port>/sw`; the port is
    chosen by install.sh and kept in `~/.config/sailaway-revival/config.toml`)
  - marks the clock as synced (that used to come from the dead multiplayer server)
  - opens the gates that waited for the multiplayer server before letting you
    control your own boat (`UserBoat.hasMastership`, `MultiuserCtrl.LockControl`)
  - stops the game overwriting the wavelength, which `mod/Waves.cs` sets from
    real wave data (`Weather.set_waveLength`)
  - hooks in the mod: every frame (line grab, autosave, waves, boat switcher
    key), and in place of the main menu's Boat and Options screens
- **server/**: a stand-in for the game's web server
  - login / user / boat state (saved in `~/.local/share/sailaway-revival/state.json`)
  - live weather, waves (height and period) and currents from
    [Open-Meteo](https://open-meteo.com)
  - heightmap tiles generated on demand from public elevation data
  - stubs for the menus' online-only requests (featured boats, invitations), so
    the main menu doesn't crash on a missing reply

## Map data

| Source | Use | Licence |
|---|---|---|
| NOAA NCEI ETOPO 2022 (15") | global land and bathymetry | public domain |
| Copernicus GLO-30 DEM | land detail, tile levels 1-3 | free with attribution (© DLR e.V. 2010-2014 and © Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA) |
| NOAA NCEI CUDEM 1/9" | US coastal topobathy, tile levels 1-2 | public domain |

## Usage

```sh
# close Sailaway, then build the mod, patch the game, set up the server's
# Python environment and a systemd user socket for it. Needs the .NET 8 SDK
# and Python 3.11+; install.sh installs those itself (no root) if they're
# missing. Finds the game in the usual Steam folders, or pass the Sailaway folder.
./install.sh

# then start Sailaway from Steam - the server starts itself when the game connects
```

By default the server stops itself after 30 idle minutes, and systemd starts it
again on the next connect. `./install.sh --persistent` keeps it running in the
background instead: no cold-start delay, and the in-memory weather cache and
elevation-data reads stay warm between sessions. `./install.sh --no-persistent`
switches back. You can also switch it without closing the game, under
Options > Server. The choice is saved in `~/.config/sailaway-revival/config.toml`,
and re-runs without a flag keep it.

**GUI installer:** instead of `install.sh`, download
`sailaway-revival-installer-linux-x64.tar.gz` from the
[releases](https://github.com/i-machine-things/sailaway-revival/releases), extract
it somewhere you'll keep (the server runs from that folder afterwards, so don't
delete it) and run `SailawayRevival.Installer`. It does the same steps with a
progress window, and installs the .NET 8 SDK and uv itself if they're missing,
which on Linux needs `curl` and `bash`. A Windows build
(`sailaway-revival-installer-win-x64.zip`) is attached too, but it has not been
tested on Windows yet.

Server logs: `journalctl --user -u sailaway-revival`. Without systemd, start the
server yourself before playing: `.venv/bin/python server/sailaway_server.py`.

Steam's "verify integrity of game files" restores the original DLL; re-run
`./install.sh` afterwards.

## Boats

Each boat type has a file in `server/boats/` (TOML): which real boat it is and
how sure we are, specs and sail areas with sources, the polar used, and curated
sailing notes. Fix a boat with a small PR to its file.

## Runtime log

The server keeps a local SQLite log (`~/.local/share/sailaway-revival/runlog.sqlite`,
never committed): your boat's track from every save, and test notes per boat type.

```sh
.venv/bin/python server/runlog.py note 6 "points higher than expected upwind"
.venv/bin/python server/runlog.py notes [type]
.venv/bin/python server/runlog.py track [boat] [n]
```

Findings worth keeping get promoted into the boat's TOML file.

## Gameplay changes

- **Lines:** click a line to grab it, scroll to ease or pull, click again (or
  press Esc / right-click) to let go. Press-and-drag still works. (`mod/LineGrab.cs`)
- **Autosave:** the boat is saved every minute; the game only did this through
  the multiplayer server, so a crash lost the session. (`mod/AutoSave.cs`)
- **Boat switcher:** press `B` while sailing, or use the main menu's Boat
  button, for a grid of all 10 boats. The thumbnails are rendered live from the
  game's own boat models, so nothing is redistributed. Replaces the stock boat
  screen, which was broken in this build. (`mod/BoatSwitcher.cs`,
  `mod/BoatThumbnails.cs`)

  ![Boat switcher](docs/screenshots/boat-switcher.jpg)
- **Live wave physics:** wave height and period come from
  [Open-Meteo Marine](https://open-meteo.com) for the nearest point on a
  quarter-degree grid (within about 20 km of the boat),
  and the wavelength follows from the period (deep-water dispersion). The stock
  game tied wavelength to the local seafloor depth, which has nothing to do with
  the real sea state, so most real seas rendered at the maximum steepness. The waves refresh
  every 30 minutes (the server's weather cache time) and straight after a
  teleport, and they drive both what you see and how the boat moves. (`mod/Waves.cs`)
- **Options menu:** main menu > Options opens a rebuilt, tabbed Options screen.
  The stock screen has no automatic layout, so nothing could be added to it
  safely: a new control landed on top of an existing one, invisible. Every
  setting still uses the game's own option lists, current values and save
  logic; only the layout is new. (`mod/OptionsPanel.cs`)

  ![Options, Gameplay tab](docs/screenshots/options-gameplay.jpg)

  <details><summary>The other tabs: Audio, Video, Mouse, Account</summary>

  ![Options, Audio tab](docs/screenshots/options-audio.jpg)
  ![Options, Video tab](docs/screenshots/options-video.jpg)
  ![Options, Mouse tab](docs/screenshots/options-mouse.jpg)
  ![Options, Account tab](docs/screenshots/options-account.jpg)

  </details>
- **Keep the server running:** Options > Server switches the stand-in server
  between stopping after 30 idle minutes and running in the background, while
  the game is open, with no restart. Same setting as `./install.sh --persistent`.
  (`mod/PersistentToggle.cs`)

  ![Options, Server tab](docs/screenshots/options-server.jpg)

## Polars

Every boat ships with a polar from a similar real boat under an open licence
(GPL-3.0 weather-routing polars, and ORC certificate data for the Folkboats); see
`server/polars/README.md`. No proprietary data is included.

Optionally, players can use the developer's own Sailaway III polars instead: log in
at sailaway.world, download a boat's "Export polar as CSV" and save it as
`~/.local/share/sailaway-revival/polars/<type>.csv`, which overrides the bundled one.

| Type | Boat | Sailaway III export (needs login) |
|---|---|---|
| 1 | Sailaway Cruiser 38 | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=1 |
| 3 | Caribbean Rose | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=387 |
| 6 | Nordic Folkboat | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=361 |
| 8 | Figaro 3 | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=363 |
| 9 | Sailaway Ketch | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=382 |
| 10 | Sailaway Imoca 60 | https://sailaway.world/cgi-bin/sailaway3/polarexport.pl?bdsnr=389 |

The server cleans the raw export: it uses wind up to 30 kn (stronger wind is
held flat), drops impossible pointing angles and smooths out dips.

## Status

Working: login, all 10 boats (each with its own saved position), sailing, live
weather and waves, detailed terrain/bathymetry.
Approximate: boat specs, sails and polars come from the official Sailaway boat
pages and similar real boats; see `server/boats/`.
Not working: missions, multiplayer, chat, sea marks.
