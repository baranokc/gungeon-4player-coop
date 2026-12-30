# Gungeon 4-Player Local Co-op

A BepInEx mod that lets **3 or 4 people** play *Enter the Gungeon* together on one PC. Friends can join from their own homes through Steam Remote Play Together; only the host installs the mod.

## What it does

- Players 3 and 4 pick their own character, with a portrait and starting-gear card on the selection screen.
- Everyone gets their own hearts, blanks, gun box, active item and reload bar.
- Shops, chests, revives, ghosts, sealed rooms, teleporters and pits work for all four players.
- Enemy and boss health scales past two players (x1.8 for three, x2.2 for four). Both numbers are in the config file.
- The endings work too: whoever is shot by the Bullet That Can Kill The Past plays their own past while the others help. The Cultist ending becomes a free-for-all duel.
- Everyone, including player 1, can use a controller. No keyboard needed.

Games with one or two players keep the original balance.

## Install

1. Back up your saves: copy `SlotA.*` from `%USERPROFILE%\AppData\LocalLow\Dodge Roll\Enter the Gungeon`.
2. Extract [BepInEx 5.4.23 (win x64)](https://github.com/BepInEx/BepInEx/releases) into the folder that contains `EtG.exe`.
3. Extract the zip from [Releases](../../releases) into the same folder.
4. Start the game from Steam.

Upgrading from 0.5.2? Delete `BepInEx/plugins/DortluYerel` first. More detailed steps are in [docs/INSTALL.txt](docs/INSTALL.txt).

To remove the mod, delete `BepInEx/plugins/GungeonFourPlayer`.

## Play

1. Player 1 picks a character on the game's own screen.
2. Talk to the Cultist or press `F7`. Player 2 joins and picks.
3. Players 3 and 4 press `START` on a free controller, then pick when it is their turn.

| Input | Action |
|---|---|
| D-pad, `A`, `B` | Change, confirm, cancel |
| `BACK` / `SELECT` | Player 1 switches from keyboard to that controller |
| `F7` | Add a player |
| `F8` | Remove the last player |
| `F9` | Shift the controllers by one |

Settings are in `BepInEx/config/gungeon.fourplayer.coop.cfg`.

## Status

Tested on Windows with the Steam version of the game, using **virtual controllers**. Not tested yet:

- several real people with real controllers
- Remote Play Together
- version 0.5.3 in the game (it compiles; the in-game tests were run on 0.5.0, and 0.5.1 added controller support for player 1)
- other BepInEx mods or Mod the Gungeon alongside this one

A save that is quit mid-run and continued brings players 3 and 4 back without their items, because the game only stores two players. Punch-Out is not supported with three or four players.

The full test list is in [docs/test-status.md](docs/test-status.md). If something breaks, open an issue and attach `BepInEx/LogOutput.log`.

## Build

You need the .NET SDK, the game, and BepInEx installed in the game folder.

```
dotnet build -c Release -p:GungeonDir="C:\Program Files (x86)\Steam\steamapps\common\Enter the Gungeon"
```

The game's own files are referenced from your installation and are not part of this repository. Class and variable names in the code are Turkish; comments are in English.

| File | Contents |
|---|---|
| `Oyuncular.cs`, `Cihazlar.cs` | Spawning players, matching controllers |
| `Secim.cs`, `SecimEkrani.cs` | Character selection |
| `Hud.cs` | Hearts, guns, items and bars for players 3 and 4 |
| `Esitlik.cs`, `Yamalar.cs` | Places where the game assumes two players |
| `OyunSonu.cs`, `Gemiler.cs` | Pasts, duel, ship colours |
| `Zorluk.cs` | Enemy scaling |
| `Sinama*.cs`, `SanalKontrolcu.cs` | In-game self-test with virtual controllers |

## Credits

- [BepInEx](https://github.com/BepInEx/BepInEx) and [Harmony](https://github.com/pardeike/Harmony)
- [GungeonTogether-3Player](https://github.com/AhmetRec/GungeonTogether-3Player) by AhmetRec (MIT), consulted while working out how to add players

This is an unofficial fan project. *Enter the Gungeon* belongs to Dodge Roll and Devolver Digital; you need your own copy of the game.

## License

The mod's code is under the [MIT License](LICENSE). It does not cover the game or its files.
