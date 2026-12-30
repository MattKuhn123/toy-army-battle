# Toy army battle

A turn-based hex battle game in Unity 6000.7.1f1. The rules, numbers and stages are in the
[spec](https://claude.ai/artifact/M2zpaHjBsQSxGWMWAkRcc8). A rule changes there first, then in its test, then in the code.

## Try it
Open this folder in Unity, open `Assets/Battles/First battle` (or choose Toy Army > Open first battle) and press Play.
Two people share the computer. Click a unit, then a pale hex to move it or a red ring to attack.

## Change it in Unity
You see the map and units without pressing Play.

| To change | Do this |
| --- | --- |
| Where a unit starts | Drag it in the Scene view. It settles on the nearest hex |
| Its side, formation or facing | Select it and use the Inspector. The buttons there play its animations |
| Which units fight | Drag a prefab from `Assets/Units` into the scene, or delete one |
| Flags | Drag `Assets/Battles/Flag` in. Its name in the Hierarchy is the name players see |
| Terrain, roads and hills | Select Map, turn on Paint in the Inspector, and drag over hexes |
| A unit type's numbers | Open its asset in `Assets/Units`, such as `Assault infantry` |
| Combat, morale and scoring numbers, terrain cover, map colors | `Assets/Numbers/Battle numbers` |
| Number of turns | Select Battle |
| Panels and buttons | Open `Assets/UI/BattleScreen` in the UI Builder |

Toy Army > Check this battle tells you if two units share a hex or something is missing.
For a new battle, duplicate the scene and the map in `Assets/Battles`, and point the scene's Map at the new map.

## Web version
Play it at https://mattkuhn123.github.io/toy-army-battle/, which serves the `gh-pages` branch.
In Unity choose Toy Army > Build web version. It needs the Web Build Support module and writes to `Builds/Web`.

## Where things are
| Folder | What |
| --- | --- |
| `Assets/Rules` | The rules, in plain C# without Unity |
| `Assets/Game` | Draws the map and units and passes on clicks |
| `Assets/Units` | A prefab and an asset with the numbers for each unit type |
| `Assets/Battles` | Scenes and maps |
| `Assets/Numbers` | Combat numbers |
| `Assets/UI` | The panels and buttons |
| `Assets/Editor` | Map brush, animation buttons, art import settings, and the Toy Army menu |
| `Assets/Resources/toy_army` | The art pack (half size), only the units in the first battle |
| `Assets/Other soldiers` | The soldier look not in use, with its vehicles. Change looks with **Toy Army > Soldiers**. Add new units to both looks |
| `Tests` | Tests that run without Unity |

## Tests
`dotnet test Tests/Rules.Tests` checks the rules, using the same assets and scene you edit in Unity. Test names start with the spec's rule codes.
`dotnet build Tests/UnityCompileCheck` compiles the game code without Unity.

## Done so far
Stage 1, the art check, and stage 2, the first playable battle: 7 units a side, 12 turns, with damage, morale, flags and a winner.

## Adding art
The web version's texture format needs sheets whose width and height divide by 4. Pad a sheet with empty pixels on the right and
bottom if they don't; the frame positions count from the top left, so they stay right.
