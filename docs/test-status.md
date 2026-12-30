# Test status

Version 0.5.0, 28 December 2026. "Passed" means it was tried inside the game by pressing a virtual controller's buttons, and the result was measured. **Nothing** has been tested with real controllers, several real people or Remote Play Together.

## What player 2 can do, for players 3 and 4

| Ability | P3 | P4 | Note |
|---|---|---|---|
| Spawning, choosing a character in turn | passed | passed | |
| Walking, aiming, shooting, dodge roll | passed | passed | Same buttons as player 2 |
| Reloading, reload bar | passed | passed | Active reload not tested |
| Reload warning | passed | passed | |
| Picking up a gun | passed | passed | |
| Switching guns, gun menu | passed | passed | |
| Dropping guns and items | passed | passed | |
| Switching and using active items | passed | passed | P3 Potion of Lead Skin, P4 Bomb |
| Blanks | passed | passed | |
| Gun and item name labels | passed | passed | |
| Taking damage, shown on the HUD | passed | passed | |
| Damage credited to the right player | passed | passed | |
| Holding the map open | passed | passed | Teleporting from the map not tested |
| Pausing, moving in the menu | passed | passed | |
| Others join when a room seals | passed | passed | P3 entered, P4 was pulled in |
| Teleporting together | passed | passed | P3 teleported |
| Falling into a pit and returning | passed | passed | |
| Becoming a ghost and moving as one | passed | passed | |
| Reviving from a chest | passed | passed | One chest revives everyone |
| Run goes on when P1 and P2 are dead | passed | passed | Tested with both alive; alone not tested |
| Reviving from a boss reward | not tested | not tested | Passed for P1 and P2 |
| Keeping guns on the next floor | passed | passed | Floor loaded directly, no elevator |
| Together in the boss room | passed | passed | |
| Skipping the boss intro | passed | not tested | |
| Buying from the shop | passed | not tested | Shared money |

## Three players from the start (virtual controllers, passed)

Three players chose and spawned in the Foyer, walked through the door into the dungeon, cleared a sealed room and moved to the second floor. Player 4's HUD, name and gun box never appeared; enemy health was x1.8. The floor was loaded directly, without the elevator. A boss with three players was not tested. Run it with `tools/self-test.ps1 -Section three`.

## Enemy strength (measured in the game, same floor)

| Players | Health multiplier | Bullet Kin health | Gatling Gull (boss) health | Boss damage cap per second | Enemy bullet speed |
|---|---|---|---|---|---|
| 1 | 1 | 15 | 700 | 30 | 1 |
| 2 (the game's own) | 1.4 | 21 | 980 | 51 | 0.95 |
| 3 | 1.8 | 27 | 1260 | 57 | 0.95 |
| 4 | 2.2 | 33 | 1540 | 63 | 0.95 |

- With 2 players the game multiplies health by 1.4, raises the boss's damage cap by (1.4 + 2) / 2 and slows bullets. It doesn't add enemies. The health rule extends to 3 and 4 players; bullets are not slowed further, because that would make the game easier.
- If someone joins or leaves mid-floor, the enemies already there adjust to the new number.
- Loot stays the same as with 2 players.

## Endings (virtual controllers, sped up, bosses given test damage)

| Past | 4 players, who was shot | 3 players, who was shot | Deaths |
|---|---|---|---|
| Marine | P1 | not tested | helper (P4) died: passed |
| Pilot | P1, P2 | P2 | hero, helper and everyone died: passed |
| Hunter | P3 | P1 | helper (P2) died: passed |
| Convict | P1, P4 | not tested | hero died: passed |
| Robot | P2 | P1 | everyone died: passed |
| Bullet | P1, P3, P4 | not tested | hero died: passed |
| Cultist duel | P2; P1, P2, P3 and P4 each won once | P2; P1, P2 and P3 each won once | two deaths at once: passed |

- Every run in the table reached the ending page. In won pasts the "past finished" flag went to the character who was shot.
- 1 player: Hunter. 2 players (P2 Cultist): Marine, Pilot and the game's own duel. They played as in the original game.
- Ending without the bullet: passed with 4 players. Quick Restart: passed with 4 players, P2 kept their character.
- Not tested: beating the bosses with real hits, playing at normal speed, building the bullet during the run, walking through the Bullet's curtain.

## Handled in the code, not tested in the game

- Picking up hearts, armor, keys, money and passive items; opening chests with keys; flipping tables
- Revive items, the clone and the Dark Souls item
- Synergies from two players' items
- Dropping passive items from the map
- Changing floors through a pit or the elevator
- Taking turns with NPCs, two-player shop prices
- The camera during a teleporting roll
- Leaving and rejoining

## Known differences

- In a saved run that is continued, P3 and P4 join without items; the game only stores two players' items.
- The gun lists of P3 and P4 don't appear on the pause screen or the map.
- The Cog of Battle effect and the passive item row on the map are shared by P2, P3 and P4.
- Punch-Out is not supported with three or four players.
- The Bullet's small icon is blank on the ending page.
- The Robot's ending picture is plain black in the game's own files too; it was left as is.
