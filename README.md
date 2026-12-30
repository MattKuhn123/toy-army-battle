# Toy army battle

A turn-based hex battle game in Unity 6000.7.1f1. The rules, numbers and stages are in the
[spec](https://claude.ai/artifact/M2zpaHjBsQSxGWMWAkRcc8). A rule changes there first, then in its test, then in the code.

## Try it
Open this folder in Unity and press Play in any scene, even an empty one. Click a unit, then a pale hex to move it or a red ring to fire.

## Web version
Play it at https://mattkuhn123.github.io/toy-army-battle/, which serves the `gh-pages` branch.
In Unity choose Toy Army > Build web version. It needs the Web Build Support module and writes to `Builds/Web`.

## Where things are
| Folder | What |
| --- | --- |
| `Assets/Rules` | The rules, in plain C# without Unity |
| `Assets/Game` | Draws the map and units and passes on clicks |
| `Assets/Editor` | Import settings for the art, and menu items that take pictures and build the web version |
| `Assets/Resources/data` | Numbers and battles |
| `Assets/Resources/toy_army` | The art pack (half size). Only the Assault soldier and Siege Gun so far |
| `Tests` | Tests that run without Unity |

## Tests
`dotnet test Tests/Rules.Tests` checks the rules; test names start with the spec's rule codes.
`dotnet build Tests/UnityCompileCheck` compiles the game code without Unity.

## Done so far
Stage 1, the art check: turns, undo, movement, roads, hills, zones of control and formations. Firing only plays the art.

## Adding art
The web version's texture format needs sheets whose width and height divide by 4. Pad a sheet with empty pixels on the right and
bottom if they don't; the frame positions count from the top left, so they stay right.
