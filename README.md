<div align="center">

# ⚔️ Fuanoh

**A small action MMORPG in the spirit of the classic 2000s Korean online RPGs, made in Unity 6 as a school project.**

[![Download on itch.io](https://img.shields.io/badge/download-itch.io-fa5c5c?logo=itchdotio&logoColor=white)](https://rejsek19.itch.io/fuanoh)
![Version](https://img.shields.io/badge/version-0.29.1-c0392b)
![Unity](https://img.shields.io/badge/Unity-6000.6.8f1-222c37?logo=unity)
![Render pipeline](https://img.shields.io/badge/render-URP-4a90d9)
![Platforms](https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-555)
![Multiplayer](https://img.shields.io/badge/multiplayer-LAN%20%2B%20room%20code-2e8b57)
![Language](https://img.shields.io/badge/lang-čeština%20%7C%20English-e6a23c)

![The four classes in front of the Reeka village gate](docs/hero.jpg)

</div>

---

## 📖 About

Fuanoh is a third‑person action RPG about falling **Fuanoh stones**, a broken seal and the clans that rise around it.
You pick one of four classes, level up to 75, upgrade gear at the blacksmith, clear dungeons and fight bosses alone,
with friends on your LAN, or over the internet with a six‑letter room code.

Everything you see in the game is made in code: the 3D models are Blender Python scripts (in the companion repo
[Fuanoh-Tools](https://github.com/VoLdik19/Fuanoh-Tools)), the animations are procedural, and the music and sound effects are generated.

## ✨ Features

| | |
|---|---|
| 🧙 **4 classes, male and female** | Warrior, Shaman, Ninja and Cromer. Each has two skill paths chosen at level 5, with skill tiers 1–10, S1–S10, G1–G6 and P1–P3 |
| 🗺️ **9 maps** | The villages Reeka and Soden, the Puertono orc valley, the Nevreth crypt, the Black Ore mines (a timed party dungeon), the three‑floor Sealed Temple with traps and levers the desert harbour city Kaleth (Lv 40+), the Forest of Whispers where sleeping trees wake up as you pass (Lv 60+) and the Soul Tree, a dungeon along the branches of a giant tree (Lv 70+) |
| 🎣 **Life skills** | Fishing (cast, strike, reel minigame) and mining with their own levels, a PvP arena and the sand colossus world boss in Kaleth |
| 👹 **64 monsters, 7 bosses** | Animals with species‑specific attacks (bite, charge, pounce, rear‑up), faction soldiers, golems and apes, Fuanoh stones that summon waves |
| 📜 **Story and quests** | 42 story quests in 6 chapters, 15 side quests and a daily board quest |
| 🔨 **Gear and upgrades** | +0 to +9 at the blacksmith, set glow and sparkle, light pillars for rare loot, item lock and junk selling |
| 🐎 **Horse** | Earned from the Stablemaster quest; 70 % faster travel, five looks to choose from and basic attacks from the saddle after riding training |
| 🌐 **Multiplayer** | LAN host or dedicated server, or internet play through a relay with a room code. Party with shared EXP, duels, player trading, friends, whispers and following another player |
| 🎮 **Comfort** | Click‑to‑walk with pathfinding (also from the big map), quest navigation, gamepad, rebindable keys, accessibility options (UI and font size, colour‑blind safe colours) |
| 🌍 **Two languages** | Czech and English, switchable at any time without a restart |

<div align="center">

![The 8 player characters](docs/characters.jpg)
<sub>The eight player characters: Warrior, Shaman, Ninja and Cromer, male and female.</sub>

![Bosses](docs/bosses.jpg)
<sub>Bosses: Gorthak, the Bone Clan chief, Morvak, Hrudar, the Silverback wolf king, the Rock Colossus and Kharzul.</sub>

![Monster animation sheet](docs/monsters.jpg)
<sub>Monster test sheet: idle, walk, normal attack and heavy attack for every monster.</sub>

</div>

## 📸 Screenshots

<div align="center">

![Combat, the sand colossus, riding, Kaleth harbour, Gorthak, Kharzul, a Fuanoh stone and the Nevreth crypt](docs/screens.jpg)
<sub>Combat near Reeka · the sand colossus · riding · Kaleth harbour · Gorthak · Kharzul · a Fuanoh stone · the Nevreth crypt</sub>

</div>

## 🚀 Getting started

### Play a build
**[Download Fuanoh on itch.io](https://rejsek19.itch.io/fuanoh)** for Windows, Linux or macOS. Unzip and run `Fuanoh.exe`,
`./Fuanoh.x86_64` or `Fuanoh.app`.

> **macOS:** the app is not signed by Apple. Run once in Terminal:
> ```bash
> xattr -cr /path/to/Fuanoh.app
> codesign --force --deep -s - /path/to/Fuanoh.app
> ```

### Open in Unity
1. Install **Unity 6000.6.8f1** and clone the repo (it uses **Git LFS** for models, textures and audio):
   ```bash
   git lfs install
   git clone https://github.com/VoLdik19/Fuanoh.git
   ```
2. Open the project, open `Assets/Scenes/Game.unity` and press **Play**. The game also boots from any other scene.
3. Menu **Fuanoh → Build Windows / Linux / macOS** builds into `Build/`, `Build_Linux/` or `Build_Mac/`.
   From the command line:
   ```bash
   Unity -batchmode -quit -projectPath "<path>" -executeMethod M2.EditorTools.ProjectSetup.BuildAllBatch
   ```

## 🕹️ Controls

| Action | Key |
|---|---|
| Move | `W A S D` or click / hold the left mouse button |
| Attack | `Space` (hold for a 4‑hit combo) or click a monster |
| Camera | right mouse button + mouse, wheel to zoom, `Q` `E` rotate |
| Pick up | `Z` or click the item |
| Skill slots | `1`–`4`, `F1`–`F4` |
| Windows | `I` inventory, `C` character, `V` skills, `N` / `L` quests, `M` big map, `H` help, `Esc` menu |
| Horse | `Ctrl + G` |
| Chat | `Enter` (`/help`, `/w <name>` whisper) |

All keys can be changed in **Settings → Controls**. A gamepad works too.

## 🌐 Multiplayer

- **LAN:** *Host a local server* in the menu (port 7777); others join with the host's IP.
- **Dedicated server:** `Fuanoh.exe -batchmode -nographics -server 7777`
- **Internet:** *Host* under *Over the internet* gives a six‑letter room code; friends type it in and join.
  The relay server (FastAPI + Caddy, Docker ready) lives in [Fuanoh-Tools/relay](https://github.com/VoLdik19/Fuanoh-Tools/tree/master/relay).
- The host is the authority for monsters, loot and EXP and checks movement, hit range and damage. After a disconnect the
  player rejoins as the same character within 60 s.
- Windows, Linux and macOS can play together, but everyone needs the **same version**.

## 🧩 Project structure

```
Assets/_Project/
├── Scripts/
│   ├── Core/       game data and rules without a scene: items, monsters, skills, character stats, inventory, saves, localization
│   ├── Gameplay/   world, monsters and AI, player, camera, maps, villages, dungeons, procedural rigs (Rigs.cs, RigJobs.cs), FX, audio, quests, tests
│   ├── UI/         HUD and windows (IMGUI), menus, settings, quests, social
│   ├── Net/        TCP host/client, relay client, remote players, party, duels, trading
│   └── Editor/     project setup, builds, import rules, localization import
├── Resources/      models (FBX from Blender), icons, music, sound effects
└── Localization/   strings.txt (Czech ||| English) → Unity Localization table
```

- All balance numbers live in `Core/GameData.cs`.
- Models are split into parts (torso, head, arms, legs…) and animated in code, so one model serves every colour variant of a monster.
- Monster animation runs in Burst jobs (`RigJobs.cs`); far‑away monsters sleep and other maps are not drawn.

## 🧪 Tests

The game has built‑in test modes that play the game by themselves, take screenshots and write a log:

```powershell
powershell -ExecutionPolicy Bypass -File Tools\run_tests.ps1 -quick       # features + Czech quests (~4 min)
powershell -ExecutionPolicy Bypass -File Tools\run_tests.ps1 -full        # everything incl. multiplayer and PvP (~15 min)
powershell -File Tools\run_tests.ps1 -Only @("mob") -Mobs "boss_temple,player:1:1"   # monster / character animation sheet
```

Tests cover gameplay features, all quests in both languages, maps, looks, gear, skill animations (hand and weapon clipping),
monster animations, performance, LAN and internet multiplayer, PvP and trading.

## 📚 More

- Full changelog and design notes are kept with the project files (`changelog/`, `decisions.md`, `questlines.md`, `ROADMAP.md`).
- Tools, Blender model scripts, the relay server, music and sound generators: **[Fuanoh-Tools](https://github.com/VoLdik19/Fuanoh-Tools)**.

<div align="center">
<sub>Fuanoh is a non‑commercial school project. It is not affiliated with any existing game or publisher.</sub>
</div>
