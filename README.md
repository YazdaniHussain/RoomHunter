<div align="center">

# 🚪 Room Hunter

**Find the key. Reach the exit. Don't let it into your room.**

A top-down horror chase game in Unity. Every level is a new 4×4 maze of rooms, and a hunter uses breadth-first search to chase you through the doors.

[![Play in browser](https://img.shields.io/badge/▶_Play_in_browser-GitHub_Pages-b91c1c?style=for-the-badge)](https://yazdanihussain.github.io/RoomHunter/)
[![Source](https://img.shields.io/badge/Source-GitHub-181717?style=for-the-badge&logo=github)](https://github.com/YazdaniHussain/RoomHunter)

![Unity](https://img.shields.io/badge/Unity_6-000000?style=flat-square&logo=unity&logoColor=white)
![C#](https://img.shields.io/badge/C%23-512BD4?style=flat-square&logo=csharp&logoColor=white)
![URP](https://img.shields.io/badge/URP-222222?style=flat-square)
![WebGL](https://img.shields.io/badge/WebGL-990000?style=flat-square&logo=webgl&logoColor=white)
![Mixamo](https://img.shields.io/badge/Mixamo-FF0000?style=flat-square)

<img src="docs/screenshots/hero.png" alt="Room Hunter" width="900">

</div>

---

## 🔗 Links

| | |
|---|---|
| ▶️ **Play in your browser** | **https://yazdanihussain.github.io/RoomHunter/** |
| 💻 **Source** | https://github.com/YazdaniHussain/RoomHunter |

**How to try it:** open the link on a laptop, wait for the loading bar (the first load downloads the whole game, about 20 MB), click **PLAY**, and move with **WASD** or the **arrow keys**. On a phone, an on-screen joystick appears in the bottom-left corner. On a laptop, the button at the bottom-right of the game frame switches to fullscreen.

There is nothing to install and no account to make.

---

## 💡 Why

I wanted to make a small game where the "enemy AI" is a real algorithm you can see working, not a scripted path. Mazes and graph search are usually taught on paper. In Room Hunter they *are* the game:

- the level is a graph generated with **depth-first search**, and
- the hunter finds you with **breadth-first search** on that same graph.

Because the layout changes every level and the hunter re-plans as you move, you can't memorise a route. You have to read the map and use loops, the safe room and timing to stay away from it.

---

## 📸 Screenshots

### Desktop

| | | | |
|:-:|:-:|:-:|:-:|
| <img src="docs/screenshots/01-title.png" width="200"><br>Title screen | <img src="docs/screenshots/02-level-overview.png" width="200"><br>A full level: key, exit, traps, safe room | <img src="docs/screenshots/03-trap.png" width="200"><br>Trap: slowed for 3 seconds | <img src="docs/screenshots/04-hunter-closing-in.png" width="200"><br>The hunter closing in |
| <img src="docs/screenshots/05-safe-room.png" width="200"><br>The green safe room | <img src="docs/screenshots/06-near-the-key.png" width="200"><br>Running for the key | <img src="docs/screenshots/07-caught.png" width="200"><br>Caught | |

### Phone

| | | |
|:-:|:-:|:-:|
| <img src="docs/screenshots/m1-title-phone.png" width="200"><br>Title on a phone | <img src="docs/screenshots/m2-joystick-phone.png" width="200"><br>On-screen joystick | <img src="docs/screenshots/m3-safe-room-phone.png" width="200"><br>Heading for the safe room |

All screenshots are from the real WebGL build, played in a desktop browser (Unity's 960×600 game frame) and an emulated phone (390×844). Each level is random, so your layout will look different.

---

## ✨ Features

### Gameplay
- **One floor, 16 rooms**, seen from above like a dollhouse with the roof off.
- **Yellow room:** the **key**, a spinning key you pick up by walking in.
- **Blue room:** the **exit**. It stays locked (and its light stays dim) until you have the key. Then the light brightens.
- **Green room:** the **safe room**. The hunter can never enter it, so it waits at the door instead.
- **Red rooms (2 per level):** **traps** with spikes on the floor that slow you to 40% speed for 3 seconds.
- **Caught = game over:** if the hunter gets into your room (and it isn't the safe room), it lunges and attacks, and you restart from level 1.
- **Endless levels:** each escape loads a new layout and a **faster hunter that re-plans more often**:
  - speed: 2.6 → +0.4 per level, capped at 6
  - think interval: 2 s → −0.15 s per level, down to 0.9 s
- **Head start:** the hunter waits 2.5 s at the start of each level.

### Fair random levels
- You start in a **random corner**.
- The key, exit, safe room and traps go in **random rooms** (never your start room).
- Your start room and the safe room always have **at least 2 doors**, so the hunter can't trap you in a dead end.
- The hunter spawns **far away on the grid and many doors away** (scored with BFS distance), never right behind a wall.

### Look and feel
- Dark "moonlight" ambience, with a coloured point light in every room. Normal rooms, the start room and traps **flicker like old bulbs**.
- A warm lantern above the player and a red glow around the hunter, so both stay readable in the dark.
- **Mixamo characters** with idle, run and attack animations, driven by a `Speed` parameter and an `Attack` trigger.
- A **camera that zooms by itself**: it follows the player, leans toward the hunter, and pulls back just enough to keep the hunter on screen.

### Controls
- **Keyboard:** WASD or arrow keys. Enter or Space presses the menu button.
- **Phone / touch:** an on-screen joystick drawn in code. It switches on for mobile browsers, or the first time a touchscreen laptop is touched.

---

## 🛠️ What I built, and why

1. **DFS recursive backtracker for the maze** (`MazeGenerator.cs`)
   *Problem:* random walls can leave rooms you can't reach.
   *Fix:* carving with DFS visits every room exactly once, so the doors form a **spanning tree** and every room is reachable.

2. **Extra doors to make loops**
   *Problem:* a tree has exactly one path between two rooms, so the hunter always wins a straight chase.
   *Fix:* after carving, 2–4 extra walls are opened at random. Loops let you run in circles around the hunter.

3. **Fairness pass on the start and safe rooms** (`EnsureMinDoors`)
   *Problem:* spawning in a one-door room, or hiding in a one-door safe room, could be an instant loss.
   *Fix:* both rooms are forced to have at least 2 doors.

4. **BFS hunter on the room graph** (`HunterAI.cs`)
   *Problem:* the chase needs to feel smart and still be fair.
   *Fix:* rooms are nodes and open doors are edges. BFS explores rooms in rings (1 door away, then 2…), so the first path found is the shortest. A `cameFrom[]` array traces it back. The hunter walks **one room per decision** and then re-plans, so it reacts to where you go instead of following a stale route.

5. **The safe room as a blocked node**
   *Problem:* the hunter needs a rule for the safe room that the player can understand.
   *Fix:* BFS never walks *through* the safe room. If the next step is the safe room, the hunter stops at its door and stares in.

6. **Spawn scoring with the same BFS**
   *Problem:* a far-away room on the grid can still be only one door away.
   *Fix:* score = doors away × 2 + grid distance, and rooms too close on the grid are skipped.

7. **Everything built from code**
   *Problem:* keeping scenes, prefabs and UI in sync by hand is slow and breaks easily.
   *Fix:* `GridGenerator` builds the floors, walls with centred door gaps, pillars, lights, props and a **procedural wood-plank texture**. `UIManager` builds the whole HUD and menus. The scene only needs one GameObject with `GameManager` on it. If no character models are assigned, it falls back to coloured capsules, so the game still runs.

8. **Materials that survive a build**
   *Problem:* materials copied from `CreatePrimitive` look right in the editor but render **magenta** in a URP player build, because a build gives primitives the Built-in pipeline's default material.
   *Fix:* two URP Lit materials live in `Assets/Resources` (so they are always included), and `MaterialFactory` clones those, with the old method kept as a fallback.

9. **Built for WebGL**
   *Problem:* a browser build must run on ordinary laptops and phones.
   *Fix:* room lights cast no shadows, materials are shared, and input works with both the new Input System and the old Input Manager.

### Timeline

| Date | Milestone |
|---|---|
| Oct 2026 | Project created from the Unity 6 URP template |
| 27 Nov 2026 | Maze generation (DFS + extra doors), BFS hunter, grid builder, HUD and menus, room types and flickering lights |
| 27–28 Nov 2026 | Mixamo player and hunter with idle / run / attack animator controllers, auto-zooming camera |
| 28 Nov 2026 | Fairness rules (no dead-end start or safe room), better hunter spawn, phone joystick, Web build profile |
| Dec 2026 | WebGL build published on GitHub Pages |

---

## 🏗️ Architecture

### System overview

```mermaid
flowchart LR
    GM["GameManager<br/>level flow, rules, difficulty"]
    MG["MazeGenerator<br/>DFS + extra doors"]
    GG["GridGenerator<br/>walls, lights, props"]
    HA["HunterAI<br/>BFS + movement"]
    PC["PlayerController<br/>keyboard / joystick"]
    UI["UIManager<br/>HUD + panels"]
    CR["CameraRig<br/>follow + auto-zoom"]
    GM --> MG --> GG
    GM --> GG
    GM --> HA
    GM --> PC
    GM --> UI
    GM --> CR
    HA -- "reads maze + room positions" --> GG
    PC -. "TouchJoystick.Value" .- UI
```

### Game loop

```mermaid
stateDiagram-v2
    [*] --> Ready: LoadLevel(1)
    Ready --> Playing: PLAY
    Playing --> Playing: enter key / trap / safe room
    Playing --> Won: enter exit with key
    Playing --> Lost: hunter in your room (not safe room)
    Won --> Playing: NEXT LEVEL (new maze, faster hunter)
    Lost --> Playing: RESTART (back to level 1)
```

### Hunter decision (every think interval)

```mermaid
flowchart TD
    A["Timer up and standing in a room centre?"] -->|no| Z["Keep walking / wait"]
    A -->|yes| B["Find player's room"]
    B --> C{"Same room?"}
    C -->|yes| Z
    C -->|no| D["BFS from hunter room to player room<br/>(safe room is blocked)"]
    D --> E{"Path found?"}
    E -->|no| Z
    E -->|yes| F{"Next room is the safe room?"}
    F -->|yes| G["Face the door and wait"]
    F -->|no| H["Walk one room along the path"]
    H --> A
```

### Build and deploy

```mermaid
flowchart LR
    S["Unity project<br/>(this repo)"] --> B["Unity 6 WebGL build<br/>(gzip + decompression fallback)"]
    B --> P["gh-pages branch"]
    P --> L["GitHub Pages<br/>yazdanihussain.github.io/RoomHunter"]
```

### Data and state

| What | Where | Notes |
|---|---|---|
| Maze | `Maze` class in memory | Two `bool[,]` grids: east-west doors and north-south doors |
| Room types | `RoomType[]` per level | Start, Key, Exit, Safe, Trap, Normal |
| Level, key, game state | `GameManager` fields | Nothing is saved between sessions |
| Random seed | `GameManager.seed` | 0 = new layout every run; any other number repeats layouts |

### Project structure

| Path | What's inside |
|---|---|
| `Assets/Scripts/` | All game code (see the table below) |
| `Assets/Characters/` | Mixamo models, textures, animations and the two animator controllers |
| `Assets/Scenes/SampleScene.unity` | The single scene: a camera, a light and the `GameManager` object |
| `Assets/Settings/` | URP pipeline assets and the Web build profile |
| `ProjectSettings/`, `Packages/` | Unity project and package settings |

| Script | Job |
|---|---|
| `GameManager` | Level flow, spawning, room events, win/lose, difficulty scaling |
| `MazeGenerator` | `Maze` room graph, DFS generation, extra doors, fairness pass |
| `GridGenerator` | Builds the 3D level from the maze; room ↔ world position helpers; wood texture |
| `HunterAI` | BFS pathfinding and smooth room-to-room movement |
| `PlayerController` | CharacterController movement, rotation, trap slow, animator `Speed` |
| `TouchJoystick` | On-screen joystick for phones |
| `RoomType` | Room type enum, light colours and brightness |
| `UIManager` | HUD, messages, title / win / game-over panels |
| `CameraRig` | Angled cutaway camera that follows and auto-zooms |
| `LightFlicker`, `Spinner` | Flickering bulbs, spinning key |

---

## 🧰 Tech stack

| Area | Tools |
|---|---|
| Engine | Unity 6 (6000.6.11f1), Universal Render Pipeline 17.6 |
| Language | C# |
| Input | Unity Input System 1.20 (with Input Manager fallback) |
| UI | uGUI, built entirely from code |
| Characters | Mixamo models and animations |
| Platform | WebGL (desktop and mobile browsers) |
| Hosting | GitHub Pages |

---

## 🚀 Run it locally

**You need:** Unity Hub and **Unity 6000.6.11f1** with the **Web Build Support** module. There are no environment variables or API keys.

```bash
git clone https://github.com/YazdaniHussain/RoomHunter.git
```

1. In Unity Hub, click **Add → Add project from disk** and choose the `RoomHunter` folder.
2. Open `Assets/Scenes/SampleScene.unity` and press **Play**.
3. To test the phone joystick in the editor, select the `GameManager` object and tick **Touch Controls In Editor**.

**Build for the web:** **File → Build Profiles → Web → Build**. To host on GitHub Pages (which doesn't send `Content-Encoding` headers), set **Player Settings → Publishing Settings → Compression Format** to **Gzip** and tick **Decompression Fallback**, then push the build folder to a `gh-pages` branch.

---

## ⚖️ Honest limits

- **No sound yet.** There is no music or sound effects.
- **No saved progress or high score.** Closing the tab resets you to level 1.
- **Fixed 4×4 grid.** The grid size is a setting, but the game has only been tuned and tested at 4×4.
- **Catching is room-based.** The hunter catches you as soon as its centre enters your room, even if it is still far across the room.
- **Trap spikes use Unity's global random**, not the level seed, so a fixed seed repeats the maze but not the exact spike positions.
- **Small game frame on desktop.** The page uses Unity's default web template, so the game sits in a 960×600 frame unless you go fullscreen.
- **The first load is heavy** because the character models and textures are high resolution.
- Some Unity template files (`Assets/TutorialInfo`, `Readme.asset`) are still in the project. They are editor-only and don't affect the game.

## 🗺️ Roadmap

- Footsteps, heartbeat and hunter sounds that get louder as it gets closer
- Best-level record saved in the browser
- Bigger grids and more room types in later levels
- Hiding spots inside rooms and a short stun item
- Smaller character textures for a faster first load

---

## 👤 Author

**Yazdani Hussain**

- GitHub: [@YazdaniHussain](https://github.com/YazdaniHussain)
- Portfolio: [yazdanihussain.github.io](https://yazdanihussain.github.io/)

Character models and animations are from [Mixamo](https://www.mixamo.com/).
