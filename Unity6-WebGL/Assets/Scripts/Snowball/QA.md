# QA: Merry Snowball Showdown

## Build
- Build 1: "Succeeded", but one runtime error: `Application.absoluteURL` was read in a static field initializer.
  Fixed by reading it in `Awake`.
- Build 2: `[WebGLBuilder] Succeeded → Builds/WebGL (11 MB, 0 errors)`, 0 `error CS`.
- Builds used: 2 of 3.

## Checked by reading the code (not played in a browser)
- Null refs: `SnowballGame.I` is set in Start before any actor calls it. Actors only exist after Start.
- Pooled shots: `ClearAll` on restart, `Physics.IgnoreCollision` is undone on despawn, `spent` guards double hits.
- Walls: broken walls are deactivated, not destroyed, and `RepairAll` re-enables them. Restart calls RepairAll.
- Enemies: `CanStand` uses `OverlapSphereNonAlloc` with a static buffer (no per-frame allocation).
  Material tint uses a MaterialPropertyBlock (no new materials).
- State flow: Title > Break (get ready) > Playing <-> Break > Paused > Over > Break (restart). Restart resets
  timeScale, hit-stop and the audio pause.
- Esc / focus loss: auto-pause only after a pointer lock has been observed and then lost (browsers grant the lock a
  frame late).
- Time: game timers use Time.deltaTime. Fades, popups, the red hurt flash and the break/pause UI use unscaled time.
- Best score: PlayerPrefs `snowball_best`, saved on game over only when beaten.
- Audio: all clips are synthesised at start-up. Music starts on the first click or tap (WebGL gesture rule).
  Mute uses AudioListener.volume, pause uses AudioListener.pause.
- Touch: the throw, duck, pause and mute buttons are registered on the shared TouchUI. Keyboard and mouse are unchanged.

## Known issues / not verified
- No in-browser playtest was run, so frame rate on a laptop and the feel of the tuning are not measured.
- Touch layout (joystick, button positions) was not checked on a real phone.
- Hit-stop and the slow-motion death beat use timeScale, so physics tunnelling at 0.05x is not tested.
- The page template (`Assets/WebGLTemplates/FullWindow`) was not changed.
- Sketchfab models are used for the snowman body, pines, log cabin, presents and lanterns (see CREDITS.md).
  Each has a procedural fallback, so a missing model cannot break the game. Model forward is assumed to be +Z and
  not checked in a browser: the procedural nose and eyes on the snowman could sit off-centre if a model faces another way.
- The procedural hat, scarf, nose and eyes stay on top of the model, so each enemy type keeps its colours.
- Model textures are dropped in favour of palette colours (materials are replaced), so models use flat colour.

## Pass 2 build
- `[WebGLBuilder] Succeeded → Builds/WebGL (12 MB, 0 errors)`, 0 `error CS`, no shader errors in build-polish.log.
- Builds used this pass: 1 of 3.
