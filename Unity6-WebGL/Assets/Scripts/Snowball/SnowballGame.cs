using System.Collections.Generic;
using UnityEngine;

/// Merry Snowball Showdown (web build of the VR game): first-person snowball fight.
/// Hold the mouse to charge a throw (the arc shows where it lands), hide behind snow forts that break, and knock
/// out every wave of snowmen before they bury you. A short break between waves repairs the forts.
public class SnowballGame : MonoBehaviour
{
    public static SnowballGame I;
    /// Headless browsers can't grant pointer lock; '?autotest' in the page URL lets automated tests play.
    static bool AutoTest;
    // Pointer lock is off: requesting Cursor.lockState on the title click froze the WebGL main thread on the first
    // key press during play (reproduced in Chrome). Mouse look still reads the mouse delta with the cursor visible.
    const bool LockCursor = false;

    public enum Phase { Title, Break, Playing, Paused, Over }
    public Phase phase { get; private set; } = Phase.Title;
    Phase resumeTo;

    public bool Live => phase == Phase.Playing;
    public int Wave => wave;
    public Vector3 PlayerChest => cc.transform.position + Vector3.up * (1.2f - crouch * .6f);

    const float ArenaR = 30f;
    static readonly Color Warm = G.Hex("fff8ec"), Gold = G.Hex("ffd166"), Amber = G.Hex("ffb35a"), Blue = G.Hex("8ec5ff");

    CharacterController cc;
    Transform head;
    Camera cam;
    LineRenderer arc;
    ParticleSystem snow;
    float yaw, pitch, charge, hp = 100, crouch;
    float trauma, hurt, fade, phaseT, breakLen, hitStopUntil, hintT, hintA;
    bool charging, firstThrow, repaired, newBest, lockArmed;
    int wave, score, best;
    string banner, bannerSub;
    readonly List<SnowballEnemy> enemies = new List<SnowballEnemy>();
    readonly List<Popup> popups = new List<Popup>();
    struct Popup { public Vector3 pos; public string text; public float t; public Color c; }

    readonly TouchUI ui = new TouchUI { joystick = true, look = true }
        .Button("throw", "THROW", .86f, .70f, .12f).Button("crouch", "DUCK", .70f, .86f, .07f)
        .Button("pause", "II", .93f, .07f, .05f).Button("mute", "MUTE", .93f, .18f, .045f);

    void Awake()
    {
        AutoTest = Application.absoluteURL.Contains("autotest");
    }

    void Start()
    {
        I = this;
        best = PlayerPrefs.GetInt("snowball_best", 0);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = G.Hex("bcd7ee"); RenderSettings.fogStartDistance = 22; RenderSettings.fogEndDistance = 85;
        Meshes.Sun(new Vector3(50, -30, 0), 1.1f).color = G.Hex("ffe9c9");
        // Snow bounces light: brighten the horizon/ground ambient so shadowed faces (walls, forts) read as snow, not grey slabs.
        RenderSettings.ambientEquatorColor = new Color(.84f, .88f, .95f);
        RenderSettings.ambientGroundColor = new Color(.80f, .84f, .92f);

        var ground = G.Prim(PrimitiveType.Plane, Vector3.zero, Vector3.one * 20, G.Hex("e9f1fb"));
        ground.name = "Ground";

        // Snow forts: destructible cover
        void Wall(float x, float z, float w, float d) => SnowballWall.Create(new Vector3(x, .7f, z), new Vector3(w, 1.4f, d));
        Wall(0, -6, 6, 1); Wall(-8, -12, 1, 6); Wall(8, -12, 1, 6); Wall(0, -20, 8, 1);
        Wall(-14, -4, 5, 1); Wall(14, -4, 5, 1); Wall(-6, 4, 4, 1); Wall(6, 4, 4, 1);
        Wall(-19, -14, 1, 5); Wall(19, -14, 1, 5);

        var forest = new GameObject("Forest").transform;
        for (int i = 0; i < 60; i++)
        {
            float a = Random.value * Mathf.PI * 2, r = 32 + Random.value * 25;
            var pos = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            float sc = .8f + Random.value * .6f;
            if (!SnowballModels.Pine(pos, sc, forest)) Meshes.Pine(pos, sc, forest);
        }
        StaticBatchingUtility.Combine(forest.gameObject);

        // Log cabin on the far edge of the forest, behind the player's start (the fight is to the north)
        var cabinPos = new Vector3(-30, 0, 20);
        SnowballModels.Cabin(cabinPos, Mathf.Atan2(-cabinPos.x, -cabinPos.z) * Mathf.Rad2Deg, null);

        // Warm lanterns in the middle of the field
        foreach (var lp in new[] { new Vector3(-3.5f, 0, -9f), new Vector3(3.5f, 0, -9f) })
        {
            if (!SnowballModels.Lantern(lp, null))
            {
                G.Prim(PrimitiveType.Cylinder, lp + Vector3.up * .8f, new Vector3(.08f, .8f, .08f), G.Hex("3b2a1e"), null, false);
                G.Prim(PrimitiveType.Sphere, lp + Vector3.up * 1.7f, Vector3.one * .4f, Amber, null, false);
            }
            var l = new GameObject("LanternLight").AddComponent<Light>();
            l.type = LightType.Point; l.color = Amber; l.range = 9; l.intensity = 1.4f; l.shadows = LightShadows.None;
            l.transform.position = lp + Vector3.up * 1.8f;
        }
        // Presents by the start point
        Present(new Vector3(-6, 0, 8), .6f, G.Hex("c62828"));
        Present(new Vector3(-4.8f, 0, 8.8f), .4f, Gold);
        Present(new Vector3(6.5f, 0, 7.5f), .5f, G.Hex("2e7d32"));

        // Player
        var p = new GameObject("Player");
        cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .4f; cc.center = new Vector3(0, .9f, 0);
        head = new GameObject("Head").transform; head.SetParent(p.transform, false); head.localPosition = new Vector3(0, 1.6f, 0);
        var eye = new GameObject("Eye").transform; eye.SetParent(head, false);
        cam = eye.gameObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = G.Hex("bcd7ee");
        cam.fieldOfView = 70; cam.nearClipPlane = .05f;

        arc = G.Line(transform, Blue, .04f, 30);
        arc.enabled = false;

        snow = MakeSnow(p.transform);
        SnowballFx.Init(transform);
        SnowballAudio.Init(transform);
        if (AutoTest) Begin();
    }

    static void Present(Vector3 p, float s, Color c)
    {
        if (SnowballModels.Present(p, s, c, Gold, null)) return;
        G.Prim(PrimitiveType.Cube, p + Vector3.up * s * .5f, Vector3.one * s, c, null, false);
        G.Prim(PrimitiveType.Cube, p + Vector3.up * s * .5f, new Vector3(s * 1.04f, s * 1.04f, s * .14f), Gold, null, false);
        G.Prim(PrimitiveType.Cube, p + Vector3.up * s * .5f, new Vector3(s * .14f, s * 1.04f, s * 1.04f), Gold, null, false);
    }

    ParticleSystem MakeSnow(Transform follow)
    {
        var go = new GameObject("Snowfall");
        go.transform.SetParent(follow, false);
        go.transform.localPosition = new Vector3(0, 15, 0);
        go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 10; main.startSpeed = 1.2f; main.startSize = .09f; main.maxParticles = 1500;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 160;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60, 60, 1);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = G.LineMat();
        return ps;
    }

    // ---------- flow ----------

    /// Starts a new run from the title or the game-over screen.
    void Begin()
    {
        lockArmed = false;
        if (LockCursor && !TouchUI.Enabled && !AutoTest) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        SnowballAudio.StartMusic();
        SnowballAudio.Play(SnowSfx.Click, .6f);
        Restart();
    }

    void Restart()
    {
        foreach (var e in enemies) if (e) Destroy(e.gameObject);
        enemies.Clear();
        popups.Clear();
        SnowballShot.ClearAll();
        SnowballWall.RepairAll();
        cc.enabled = false; cc.transform.position = new Vector3(0, 0, 10); cc.enabled = true;
        yaw = 180; pitch = 0; hp = 100; wave = 0; score = 0; newBest = false; crouch = 0;
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0); head.localRotation = Quaternion.identity;
        charging = false; charge = 0; hurt = 0; trauma = 0; firstThrow = false; hintT = 0; hintA = 0;
        Time.timeScale = 1; hitStopUntil = 0;
        SnowballAudio.SetPaused(false);
        fade = 1;
        GoBreak(wave == 0);
    }

    /// Short pause between waves (or the get-ready lead-in). Walls are repaired early in the break.
    void GoBreak(bool prep)
    {
        phase = Phase.Break; phaseT = 0; repaired = false;
        if (prep)
        {
            banner = "GET READY"; bannerSub = "The snowmen are coming";
            breakLen = 2.4f;
        }
        else
        {
            int bonus = 100 + wave * 25;
            score += bonus;
            banner = "WAVE " + wave + " CLEARED"; bannerSub = "+" + bonus + " bonus  ·  the fort is repairing";
            breakLen = 3.4f;
            SnowballAudio.Play(SnowSfx.Bell, .7f);
        }
    }

    void SpawnWave()
    {
        wave++;
        int total = Mathf.Min(2 + wave * 2, 18);
        for (int i = 0; i < total; i++)
        {
            var type = SnowEnemy.Lobber;
            if (wave >= 2 && i % 3 == 1) type = SnowEnemy.Rusher;
            if (wave >= 3 && i % 4 == 3) type = SnowEnemy.Volley;
            float a = -Mathf.PI / 2 + (i / (total - 1f) - .5f) * 1.9f + (Random.value - .5f) * .25f;
            float r = 19 + Random.value * 7;
            var pos = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            enemies.Add(SnowballEnemy.Create(pos, type, i * .12f));
        }
    }

    void Pause()
    {
        if (phase != Phase.Playing && phase != Phase.Break) return;
        resumeTo = phase; phase = Phase.Paused;
        Time.timeScale = 0; hitStopUntil = 0;
        charging = false; charge = 0;
        SnowballAudio.SetPaused(true);
        if (!TouchUI.Enabled && !AutoTest) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    void Resume()
    {
        phase = resumeTo; Time.timeScale = 1; lockArmed = false;
        SnowballAudio.SetPaused(false);
        if (LockCursor && !TouchUI.Enabled && !AutoTest) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
    }

    void Die()
    {
        phase = Phase.Over; phaseT = 0; charging = false; charge = 0;
        newBest = score > best;
        if (newBest) { best = score; PlayerPrefs.SetInt("snowball_best", best); PlayerPrefs.Save(); }
        HitStop(.7f, .3f);   // slow-motion death beat
        SnowballAudio.Play(SnowSfx.Hurt, 1f);
        if (!TouchUI.Enabled && !AutoTest) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
    }

    // ---------- called by actors ----------

    public void HitPlayer(int dmg, Vector3 at)
    {
        if (phase != Phase.Playing && phase != Phase.Break) return;
        hp -= dmg; hurt = 1f;
        AddTrauma(.5f);
        SnowballAudio.Play(SnowSfx.Hurt, .8f);
        SnowballFx.Puff(at, 8, .7f);
        if (hp <= 0) { hp = 0; Die(); }
    }

    public void SnowmanHit(SnowballEnemy s, bool killed, Vector3 at)
    {
        int gain = killed ? 60 + s.Bonus : 10;
        score += gain;
        if (killed) enemies.Remove(s);
        AddTrauma(killed ? .35f : .12f);
        HitStop(killed ? .09f : .03f, killed ? .05f : .15f);
        AddPopup(at, "+" + gain, killed ? Gold : Warm);
    }

    void HitStop(float seconds, float scale)
    {
        Time.timeScale = scale;
        hitStopUntil = Time.unscaledTime + seconds;
    }

    void AddTrauma(float amount) => trauma = Mathf.Min(1f, trauma + amount);

    void AddPopup(Vector3 at, string text, Color c)
    {
        if (popups.Count >= 12) popups.RemoveAt(0);
        popups.Add(new Popup { pos = at, text = text, t = 0, c = c });
    }

    // ---------- input and simulation ----------

    Vector3 ThrowDir => Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
    Vector3 ThrowOrigin => head.position + ThrowDir * .6f + Vector3.down * .15f;
    Vector3 ThrowVel => ThrowDir * (12 + charge * 18) + Vector3.up * 2;

    void Update()
    {
        float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
        ui.Update();
        bool touch = TouchUI.Enabled;
        bool pressed = Input.GetMouseButtonDown(0) || ui.AnyTap || ui.Down("throw");
        if (Input.GetKeyDown(KeyCode.M) || ui.Down("mute")) SnowballAudio.ToggleMute();

        // timers that keep running while paused
        fade = Mathf.MoveTowards(fade, 0, udt * 1.6f);
        hurt = Mathf.Max(0, hurt - udt * 1.8f);
        trauma = Mathf.Max(0, trauma - udt * 1.4f);
        for (int i = popups.Count - 1; i >= 0; i--)
        {
            var pu = popups[i]; pu.t += udt;
            if (pu.t > .9f) popups.RemoveAt(i); else popups[i] = pu;
        }
        if (hitStopUntil > 0 && Time.unscaledTime >= hitStopUntil)
        {
            hitStopUntil = 0;
            if (phase != Phase.Paused) Time.timeScale = 1;
        }
        float s = trauma * trauma;
        cam.transform.localPosition = s > 0 ? new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0) * (s * .12f) : Vector3.zero;

        switch (phase)
        {
            case Phase.Title:
                if (pressed) Begin();
                break;
            case Phase.Over:
                phaseT += udt;
                if (phaseT > .9f && pressed) Begin();
                break;
            case Phase.Paused:
                if (pressed || ui.Down("pause") || Input.GetKeyDown(KeyCode.P)) Resume();
                break;
            default: // Playing and Break
                // Esc releases the mouse: pause once a lock has been seen and then lost (browsers grant it a frame late)
                if (!touch && !AutoTest)
                {
                    if (Cursor.lockState == CursorLockMode.Locked) lockArmed = true;
                    else if (lockArmed) { Pause(); break; }
                }
                if (ui.Down("pause") || Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) { Pause(); break; }
                Controls(dt, touch);
                if (phase == Phase.Playing)
                {
                    hintT += dt;
                    if (enemies.Count == 0) GoBreak(false);
                }
                else
                {
                    phaseT += dt;
                    if (!repaired && phaseT > .6f) { SnowballWall.RepairAll(); repaired = true; }
                    if (phaseT >= breakLen) { SpawnWave(); phase = Phase.Playing; }
                }
                break;
        }
    }

    void Controls(float dt, bool touch)
    {
        yaw += Input.GetAxisRaw("Mouse X") * 2.2f + ui.Look.x;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.2f - ui.Look.y, -75, 75);
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        head.localRotation = Quaternion.Euler(pitch, 0, 0);

        var move = new Vector3(Input.GetAxisRaw("Horizontal") + ui.Move.x, 0, Input.GetAxisRaw("Vertical") + ui.Move.y);
        move = cc.transform.TransformDirection(Vector3.ClampMagnitude(move, 1)) * (Input.GetKey(KeyCode.LeftShift) ? 7 : 4.5f);
        cc.Move((move + Vector3.down * 5) * dt);
        // keep inside the arena
        var pos = cc.transform.position; var flat = new Vector2(pos.x, pos.z);
        if (flat.magnitude > ArenaR)
        {
            flat = flat.normalized * ArenaR;
            cc.enabled = false; cc.transform.position = new Vector3(flat.x, pos.y, flat.y); cc.enabled = true;
        }

        crouch = Mathf.MoveTowards(crouch, Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) || ui.Held("crouch") ? 1 : 0, dt * 6);
        head.localPosition = new Vector3(0, 1.6f - crouch * .7f, 0);
        cc.height = 1.8f - crouch * .7f; cc.center = new Vector3(0, cc.height / 2, 0);

        if (Input.GetMouseButtonDown(0) || ui.Down("throw")) { charging = true; charge = 0; }
        if (charging) charge = Mathf.Min(1, charge + dt * .9f);
        if (charging && (Input.GetMouseButtonUp(0) || ui.Up("throw")))
        {
            charging = false;
            SnowballShot.Spawn(ThrowOrigin, ThrowVel, true, cc);
            SnowballAudio.Play(SnowSfx.Throw, .55f + charge * .3f);
            firstThrow = true;
            charge = 0;
        }

        arc.enabled = charging;
        if (charging)
        {
            Color c = Color.Lerp(Blue, Amber, charge);
            arc.startColor = arc.endColor = new Color(c.r, c.g, c.b, .85f);
            Vector3 o = ThrowOrigin, v = ThrowVel;
            for (int i = 0; i < arc.positionCount; i++)
            {
                float t = i * .05f;
                var pt = o + v * t + .5f * Physics.gravity * t * t;
                pt.y = Mathf.Max(0, pt.y);
                arc.SetPosition(i, pt);
            }
        }
    }

    // ---------- HUD ----------

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        bool touch = TouchUI.Enabled;
        if (phase == Phase.Title) DrawTitle(w, h);
        else DrawPlay(w, h, touch);
        if (fade > 0) G.Dim(fade);
        if (touch && (phase == Phase.Playing || phase == Phase.Break || phase == Phase.Paused)) ui.Draw();
    }

    static void Panel(Rect r, float alpha)
    {
        var old = GUI.color;
        GUI.color = new Color(.04f, .10f, .20f, alpha);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void DrawTitle(float w, float h)
    {
        G.Dim(.45f);
        float pulse = .65f + .35f * Mathf.Sin(Time.realtimeSinceStartup * 3f);
        SnowballText.Draw(new Rect(0, h * .22f, w, h * .1f), "MERRY SNOWBALL SHOWDOWN", .065f, TextAnchor.MiddleCenter, Warm);
        SnowballText.Draw(new Rect(0, h * .33f, w, 40), "Knock out every wave of snowmen before they bury you", .028f, TextAnchor.MiddleCenter, Warm);
        SnowballText.Draw(new Rect(0, h * .45f, w, 40),
            TouchUI.Enabled ? "Left stick move · drag right side to look · hold THROW, release to throw"
                            : "WASD move · mouse look · hold click to charge, release to throw · C duck · Shift sprint",
            .024f, TextAnchor.MiddleCenter, Warm);
        SnowballText.Draw(new Rect(0, h * .6f, w, 50), (TouchUI.Enabled ? "Tap" : "Click") + " to play", .04f, TextAnchor.MiddleCenter,
            new Color(Gold.r, Gold.g, Gold.b, pulse));
        if (best > 0) SnowballText.Draw(new Rect(0, h * .68f, w, 40), "Best " + best, .028f, TextAnchor.MiddleCenter, Gold);
        SnowballText.Draw(new Rect(0, h * .92f, w, 30), "Models: smo3jo3, keatura, fafi622, Ekaterina, Emma-Lie Kamping via Sketchfab (CC BY)",
            .02f, TextAnchor.MiddleCenter, new Color(Warm.r, Warm.g, Warm.b, .7f));
    }

    void DrawPlay(float w, float h, bool touch)
    {
        // red vignette when hit
        if (hurt > 0)
        {
            var old = GUI.color;
            GUI.color = new Color(.85f, .1f, .3f, hurt * .4f);
            GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
            GUI.color = old;
        }

        // score and health (top left)
        Panel(new Rect(12, 12, w * .24f, h * .12f), .35f);
        SnowballText.Draw(new Rect(26, 14, w, h * .06f), "SCORE " + score, .038f, TextAnchor.UpperLeft, Warm);
        G.Bar(new Rect(28, h * .085f, w * .2f, h * .014f), hp / 100f, G.Hex("ff6b8a"));

        // wave and enemies (top centre)
        Panel(new Rect(w * .5f - w * .11f, 12, w * .22f, h * .075f), .35f);
        SnowballText.Draw(new Rect(0, 14, w, h * .05f), "WAVE " + wave + "   ·   " + enemies.Count + " left", .032f, TextAnchor.UpperCenter, Warm);
        SnowballText.Draw(new Rect(0, 14, w * .86f, h * .05f), "BEST " + Mathf.Max(best, score), .026f, TextAnchor.UpperRight, Gold);

        // crosshair
        var old2 = GUI.color;
        GUI.color = new Color(1, 1, 1, .85f);
        GUI.DrawTexture(new Rect(w / 2 - 3, h / 2 - 3, 6, 6), Texture2D.whiteTexture);
        GUI.color = old2;

        // throw power
        if (charging)
        {
            SnowballText.Draw(new Rect(0, h * .85f, w, 30), "POWER", .024f, TextAnchor.MiddleCenter, Warm);
            G.Bar(new Rect(w / 2 - w * .1f, h * .9f, w * .2f, h * .014f), charge, Color.Lerp(Blue, Amber, charge));
        }

        // wave banners during the break
        if (phase == Phase.Break)
        {
            float a = Mathf.Clamp01(phaseT / .3f) * Mathf.Clamp01((breakLen - phaseT) / .4f);
            SnowballText.Draw(new Rect(0, h * .2f, w, h * .1f), banner, .06f, TextAnchor.MiddleCenter, new Color(Warm.r, Warm.g, Warm.b, a));
            SnowballText.Draw(new Rect(0, h * .3f, w, 40), bannerSub, .028f, TextAnchor.MiddleCenter, new Color(Gold.r, Gold.g, Gold.b, a));
            if (phaseT > breakLen - 1f)
                SnowballText.Draw(new Rect(0, h * .4f, w, 40), "WAVE " + (wave + 1) + " INCOMING", .04f, TextAnchor.MiddleCenter,
                    new Color(Amber.r, Amber.g, Amber.b, a));
        }

        // control hints: fade after the first throw or after 20 seconds
        float target = phase == Phase.Playing && !firstThrow && hintT < 20 ? 1 : 0;
        hintA = Mathf.MoveTowards(hintA, target, Time.unscaledDeltaTime * .8f);
        if (hintA > 0)
            SnowballText.Draw(new Rect(0, h * .9f, w, 40), touch ? "Hold THROW to charge  ·  release to throw"
                                                     : "Hold click to charge  ·  release to throw  ·  WASD move",
                .026f, TextAnchor.MiddleCenter, new Color(Warm.r, Warm.g, Warm.b, hintA));
        if (!touch && (phase == Phase.Playing || phase == Phase.Break))
            SnowballText.Draw(new Rect(12, h - 36, w, 30), "P pause  ·  M mute", .022f, TextAnchor.UpperLeft, new Color(1, 1, 1, .6f));

        // score pops
        for (int i = 0; i < popups.Count; i++)
        {
            var pu = popups[i];
            Vector3 sp = cam.WorldToScreenPoint(pu.pos + Vector3.up * (pu.t * 1.2f));
            if (sp.z < 0) continue;
            float a = 1 - pu.t / .9f;
            SnowballText.Draw(new Rect(sp.x - 80, h - sp.y - 20, 160, 40), pu.text, .03f, TextAnchor.MiddleCenter, new Color(pu.c.r, pu.c.g, pu.c.b, a));
        }

        if (phase == Phase.Paused)
        {
            G.Dim(.5f);
            SnowballText.Draw(new Rect(0, h * .34f, w, h * .1f), "PAUSED", .06f, TextAnchor.MiddleCenter, Warm);
            SnowballText.Draw(new Rect(0, h * .46f, w, 40), touch ? "Tap to resume" : "Click or press P to resume", .032f, TextAnchor.MiddleCenter, Warm);
            SnowballText.Draw(new Rect(0, h * .53f, w, 40), SnowballAudio.Muted ? "Sound off (M)" : "Sound on (M)", .026f, TextAnchor.MiddleCenter, Warm);
        }

        if (phase == Phase.Over)
        {
            float a = Mathf.Clamp01((phaseT - .3f) / .4f);
            G.Dim(.55f * a);
            SnowballText.Draw(new Rect(0, h * .26f, w, h * .1f), "Buried in snow!", .065f, TextAnchor.MiddleCenter, new Color(Warm.r, Warm.g, Warm.b, a));
            SnowballText.Draw(new Rect(0, h * .38f, w, 40), "Score " + score + "   ·   Wave " + wave, .036f, TextAnchor.MiddleCenter, new Color(Warm.r, Warm.g, Warm.b, a));
            SnowballText.Draw(new Rect(0, h * .46f, w, 40), newBest ? "New best!" : "Best " + best, .032f, TextAnchor.MiddleCenter,
                new Color(Gold.r, Gold.g, Gold.b, a));
            if (phaseT > .9f)
                SnowballText.Draw(new Rect(0, h * .6f, w, 50), (touch ? "Tap" : "Click") + " to play again", .04f, TextAnchor.MiddleCenter,
                    new Color(Gold.r, Gold.g, Gold.b, .65f + .35f * Mathf.Sin(Time.realtimeSinceStartup * 3f)));
        }
    }
}
