# CastMaker

Make your own mods for **Skylanders Battlecast**, without writing code. CastMaker is a Windows program for [BattleREcast](https://github.com/Gopooo/BattleREcast), the project that brings the game back. It makes a `.zip` that you add in the game's **MODS** screen.

**No game file is included.** CastMaker reads the frames, the font, the models and the sounds from your own copy of the game, once. They stay on your PC.

*Version française plus bas.*

<img src="images/cards.jpg" width="100%" alt="The page of the cards">

## What you can make

| Page | What it does |
|---|---|
| **CARDS** | New cards: spells, gears and relics, with their effects, picture and text. **TEST IN 3D** plays the card between two Skylanders |
| **TEXTURES** | Repaint the Skylanders: save a texture, change it in any drawing program, bring it back |
| **STATS** | Change the health and the power of each Skylander at each rank |
| **SOUNDS** | Hear, save and replace the voices and the sounds |
| **MUSIC** | Add your own music to Free Play: one or many `.mp3`, `.ogg` or `.wav` in the same mod |
| **REALMS** | New islands on the story map, with their missions, enemies and texts. The missions of the game can be changed too |
| **CHARACTERS** | New Skylanders from a model made in Blender, with their own voice and cards. A step by step guide is inside |

<img src="images/textures.jpg" width="49%" alt="The page of the textures"> <img src="images/realms.jpg" width="49%" alt="The page of the realms">
<img src="images/sounds.jpg" width="49%" alt="The page of the sounds">

## Install

You need a Windows PC and the `Battlecast.apk` that you made with **BattlecastBuilder.exe**, from [BattleREcast](https://github.com/Gopooo/BattleREcast) **1.18.1 or newer**.

1. Download `CastMaker.exe` from the **Releases** page of this project and open it. There is nothing to install. Windows may warn that it does not know the program: choose **More info**, then **Run anyway**.
2. Choose your `Battlecast.apk` and press **START**. If it was built without the OBB file, choose the OBB too.
3. Make your mod, then press **MAKE THE ZIP...**

To play it: in the game, open **MODS**, then **Add a mod**. Mods with code are added turned off: turn them on there.

Please do not ask for the game here.

**Good to know**

- If you also have the iPad version of the game (`.ipa`), choose it in **SETTINGS** to work with its larger textures.
- To play online with new cards, stats or characters, both players need the same mod.
- What CastMaker reads is kept in `%LOCALAPPDATA%\CastMaker`. Delete this folder to remove everything.

## What has been tested

CastMaker itself is used on Windows. Not every kind of mod has been tried in the real game yet: custom 3D characters, their voice and their cards, replaced sounds, relics and changed story missions still need reports. If something does not work, open an issue and say which page you used.

## Files

| Folder | Content |
|---|---|
| `src/` | Source code of `CastMaker.exe` (C#). `src/build.sh` makes it, on Linux with Mono |
| `game-side/` | Source code of the small libraries that CastMaker puts in some mods, compiled in `src/*.dll`. To build them, see [Make a mod with code](https://github.com/Gopooo/BattleREcast#make-a-mod-with-code) |
| `images/` | Screenshots of this page |

`strings.txt`, `events.txt` and `spell.txt` only hold names used by Unity and by the game's files.

---

## En français

**CastMaker** sert à créer tes propres mods pour **Skylanders Battlecast**, sans écrire de code : cartes, textures, stats, sons, musiques, royaumes de l'histoire et Skylanders faits dans Blender. Il marche avec [BattleREcast](https://github.com/Gopooo/BattleREcast) **1.18.1 ou plus récent**.

Aucun fichier du jeu n'est fourni : CastMaker lit ce qu'il lui faut dans ta propre copie, une seule fois, et tout reste sur ton PC.

1. Télécharge `CastMaker.exe` dans la page Releases et ouvre-le. Il n'y a rien à installer.
2. Choisis le `Battlecast.apk` que tu as fait avec **BattlecastBuilder.exe**, puis appuie sur **START**.
3. Crée ton mod, puis appuie sur **MAKE THE ZIP...**
4. Dans le jeu : **MODS**, puis **Add a mod**.

Tous les types de mods n'ont pas encore été essayés dans le vrai jeu (personnages 3D, sons remplacés, reliques, missions modifiées) : si quelque chose ne marche pas, ouvre une issue.

---

## Licence

The code of this project is under the [MIT licence](LICENSE). This does not cover the game, its names and its pictures (screenshots included), nor the libraries below, which keep their own licences, in [`src/licenses.txt`](src/licenses.txt): [NLayer](https://github.com/naudio/NLayer), [NVorbis](https://github.com/NVorbis/NVorbis), [.NET Ogg Vorbis Encoder](https://github.com/SteveLillis/.NET-Ogg-Vorbis-Encoder) (changed, see [`CHANGES.txt`](src/decoders/OggVorbisEncoder/CHANGES.txt)) and the codebooks of [ww2ogg](https://github.com/hcs64/ww2ogg).

Unofficial fan project, not affiliated with or endorsed by Activision. Skylanders and Skylanders Battlecast are trademarks of Activision Publishing, Inc.

<sub>AI was used to write this program. / Une IA a été utilisée pour écrire ce programme.</sub>
