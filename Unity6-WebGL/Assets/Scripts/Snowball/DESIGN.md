# Merry Snowball Showdown: design

## Pillars
1. **Cosy first.** Blue winter haze, warm lantern light, falling snow, pines, presents. Nothing harsh.
2. **Readable throws.** The arc shows where the ball lands; power is shown as colour (cool blue to warm amber).
3. **Juice on every hit.** Impact puffs, hit flash, knockback, squash, hit-stop, camera shake, score pops.
4. **Waves with a rhythm.** Fight, a short break where the fort regrows, then the next wave.

## Core loop
Aim (mouse / stick) > hold to charge > release to throw > snowmen react > clear the wave > break (walls
repaired, bonus) > next wave. The run ends when the player is buried (HP 0). Best score is saved.

## Prototype weaknesses (before)
- One enemy type, random hat colours, no feedback on hit beyond a score number.
- Snow walls are indestructible, so cover never changes.
- No waves beyond "more snowmen", no break, no pause, no sound.
- No title flow, no fades, no best score, no hint fade.
- Snowballs are created and destroyed per throw (GC churn).
- Enemies chase in an unreadable way: they walk around randomly and fire at the same rhythm.

## Changes made
- **Enemies (3 throw patterns):**
  - Lobber (red scarf/hat): arcing lob, 2 HP, the classic.
  - Rusher (blue hat, teal scarf): small, fast, keeps close, fires flat fast shots, 1 HP.
  - Volley (purple hat, gold scarf): big, slow, fires a 3-ball fan, 3 HP.
- **Waves:** total enemies = 2 + 2 x wave (cap 18). Rushers join from wave 2 (every 3rd), Volleys from wave 3
  (every 4th). Enemies pop in with a staggered back-out ease.
- **Cover that breaks:** every snow wall has 4 HP. Snowballs from either side chip it (shake + puff). At 0 it
  crumbles into a snow burst and stops blocking. All walls regrow in the break.
- **Break:** 3.4 s between waves: "WAVE n CLEARED", +100 + 25 x wave bonus, walls repaired at 0.6 s, then
  "WAVE n+1 INCOMING" in the last second. The first break is a "GET READY" lead-in.
- **Snowball arcs:** the trajectory preview turns from blue to amber with charge. Impacts spawn a puff at the
  contact point; balls are pooled and carry a short trail.
- **Hit feedback:** flash tint on the snowman (MaterialPropertyBlock, no new materials), knockback along the
  ball's path, squash, hit-stop (about 0.03 s real time on a hit, 0.09 s on a kill), camera trauma shake, score pop text.
- **Player damage:** red screen vignette, shake, hurt sound.
- **States:** Title > (Get ready) > Playing <-> Break > Paused (Esc / P / touch button, auto when the mouse
  is unlocked) > Over (slow-mo, then "click to play again" after 0.9 s). Fades between states.
- **HUD:** score (top left), HP bar, wave and enemies-left (top centre), best (top right), charge bar,
  control hints that fade out after the first throw or after 20 s.
- **Audio:** procedural SFX (throw, lob, splat, kill, crumble, hurt, wave bell, click, pop) and a 4-bar
  looping chord and arpeggio bed. M or the touch button mutes everything.
- **Persistence:** best score in PlayerPrefs (`snowball_best`).

## Art direction and models (pass 2)
- Models come from Sketchfab (CC BY, see `CREDITS.md` at the project root). Each is loaded from `Resources/Models`
  by `SnowballModels.cs`, fitted to the size of the old primitive, and recoloured to the palette below. Every
  call falls back to the procedural primitive if a model is missing.
- Snowman enemies: the Sketchfab snowman is the body (snow white). The procedural scarf, carrot nose, eyes and
  hat stay, and they carry each enemy type's colours. One model serves all three types.
- Forest: the Sketchfab snowy pine (foliage `2f6b4a`), 60 trees, static-batched.
- Cabin: a Sketchfab log cabin (logs `7a4e2d`, snow roof `f7fbff`, warm window `ffe3a3`) far behind the start
  point, outside the fight, in the fog.
- Presents: the Sketchfab gift, body in the old red / green, ribbon gold.
- Lanterns: the Sketchfab lantern on the posts, amber `ffb35a`, with the point light unchanged.
- Materials: every model material is replaced with a cached palette `Lit` material (no per-frame allocation),
  so the models match the palette and need no special shader.

## Palette (hex)
| Role | Hex |
|---|---|
| Sky / fog (blue haze) | `bcd7ee` (fog far `9fc2e0`) |
| Ground snow | `e9f1fb` |
| Snow walls | `f7fbff` (shade `dbe7f5`) |
| Pine foliage / trunk | `2f6b4a` / `6b4a2b` |
| Sun (warm key light) | `ffe9c9` |
| Lantern glow | `ffb35a` |
| Lobber hat / scarf | `c62828` / `2e7d32` |
| Rusher hat / scarf | `1565c0` / `00897b` |
| Volley hat / scarf | `6a1b9a` / `ffd166` |
| Carrot | `ff8a00` |
| Present red / gold | `c62828` / `ffd166` |
| HUD text (warm white) | `fff8ec` |
| HUD accent (gold) | `ffd166` |
| HP bar | `ff6b8a` |
| Hit tint on snowmen | `ff8fa3` |
| Charge low / high | `8ec5ff` / `ffb35a` |
| Panels | navy `0b1d33` at 35 to 55 % alpha |

## Level layout
Ten destructible snow walls in three forts and two side walls, a ring of 60 pines beyond r = 32 (fogged),
two lanterns (point lights) in the middle, and a few presents by the player's start. The arena is a radius of
30 m. Enemies spawn in a 110-degree arc 18 to 28 m out, in front of the player.

## Difficulty curve (informal)
- Wave 1: 4 lobbers. Learn charge and arc.
- Wave 2: lobbers plus a rusher. Walls matter.
- Wave 3+: volleys join. Cooldowns drop about 0.2 s per wave, floored per type.
- Player HP 100, no regeneration. Enemy hits: lobber 8, rusher 7, volley ball 4.
