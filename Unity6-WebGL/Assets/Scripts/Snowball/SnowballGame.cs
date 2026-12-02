using System.Collections.Generic;
using UnityEngine;

/// Merry Snowball Showdown (web build of the VR game): first-person snowball fight.
/// Hold the mouse to charge a throw (a trajectory arc shows where it lands), hide behind snow walls,
/// and knock out every wave of snowmen before they bury you.
public class SnowballGame : MonoBehaviour
{
    public static SnowballGame I;
    /// Headless browsers can't grant pointer lock; '?autotest' in the page URL lets automated tests play.
    static readonly bool AutoTest = Application.absoluteURL.Contains("autotest");

    CharacterController cc;
    Transform head;
    Camera cam;
    LineRenderer arc;
    float yaw, pitch, charge, hp = 100, crouch;
    bool charging, gameOver, started;
    int wave, score;
    readonly List<Snowman> snowmen = new List<Snowman>();
    ParticleSystem snow;
    readonly TouchUI ui = new TouchUI { joystick = true, look = true }
        .Button("throw", "THROW", .86f, .70f, .12f).Button("crouch", "DUCK", .70f, .86f, .07f);

    static readonly Color SNOW = new Color(.97f, .98f, 1f);

    void Start()
    {
        I = this;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = G.Hex("bcd7ee"); RenderSettings.fogStartDistance = 30; RenderSettings.fogEndDistance = 90;
        Meshes.Sun(new Vector3(50, -30, 0), 1.15f);

        var ground = G.Prim(PrimitiveType.Plane, Vector3.zero, Vector3.one * 20, G.Hex("eef3fb"));
        ground.name = "Ground";

        // Snow walls = cover
        void Wall(float x, float z, float w, float d) =>
            G.Prim(PrimitiveType.Cube, new Vector3(x, .7f, z), new Vector3(w, 1.4f, d), SNOW).name = "SnowWall";
        Wall(0, -6, 6, 1); Wall(-8, -12, 1, 6); Wall(8, -12, 1, 6); Wall(0, -20, 8, 1);
        Wall(-14, -4, 5, 1); Wall(14, -4, 5, 1); Wall(-6, 4, 4, 1); Wall(6, 4, 4, 1);

        var forest = new GameObject("Forest").transform;
        for (int i = 0; i < 60; i++)
        {
            float a = Random.value * Mathf.PI * 2, r = 32 + Random.value * 25;
            Meshes.Pine(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), .8f + Random.value * .6f, forest);
        }
        StaticBatchingUtility.Combine(forest.gameObject);

        // Player
        var p = new GameObject("Player");
        cc = p.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .4f; cc.center = new Vector3(0, .9f, 0);
        head = new GameObject("Head").transform; head.SetParent(p.transform, false); head.localPosition = new Vector3(0, 1.6f, 0);
        cam = head.gameObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = G.Hex("bcd7ee");
        cam.fieldOfView = 70; cam.nearClipPlane = .05f;

        arc = G.Line(transform, new Color(.2f, .4f, 1f, .8f), .04f, 30);
        arc.enabled = false;

        snow = MakeSnow(p.transform);
        Restart();
    }

    ParticleSystem MakeSnow(Transform follow)
    {
        var go = new GameObject("Snowfall");
        go.transform.SetParent(follow, false);
        go.transform.localPosition = new Vector3(0, 15, 0);
        go.transform.localRotation = Quaternion.Euler(90, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 10; main.startSpeed = 1.5f; main.startSize = .08f; main.maxParticles = 2000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 180;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(60, 60, 1);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = G.LineMat();
        return ps;
    }

    void Restart()
    {
        foreach (var s in snowmen) if (s) Destroy(s.gameObject);
        snowmen.Clear();
        foreach (var b in FindObjectsByType<Snowball>(FindObjectsSortMode.None)) Destroy(b.gameObject);
        cc.enabled = false; cc.transform.position = new Vector3(0, 0, 10); cc.enabled = true;
        yaw = 180; pitch = 0; hp = 100; wave = 0; score = 0; gameOver = false;
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0); head.localRotation = Quaternion.identity;
        NextWave();
    }

    void NextWave()
    {
        wave++;
        int n = 2 + wave * 2;
        for (int i = 0; i < n; i++)
        {
            float a = -Mathf.PI / 2 + (Random.value - .5f) * 2.2f, r = 18 + Random.value * 10;
            snowmen.Add(Snowman.Create(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r)));
        }
    }

    public Vector3 PlayerChest => cc.transform.position + Vector3.up * (1.2f - crouch * .6f);
    public int Wave => wave;
    public bool Live => (started || AutoTest) && !gameOver;

    public void HitPlayer()
    {
        if (gameOver) return;
        hp -= 8;
        if (hp <= 0) { gameOver = true; Cursor.lockState = CursorLockMode.None; }
    }

    public void SnowmanHit(Snowman s, bool killed)
    {
        score += killed ? 60 : 10;
        if (killed) snowmen.Remove(s);
        if (snowmen.Count == 0) { score += 100; NextWave(); }
    }

    Vector3 ThrowDir => Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
    Vector3 ThrowOrigin => head.position + ThrowDir * .6f + Vector3.down * .15f;
    Vector3 ThrowVel => ThrowDir * (12 + charge * 18) + Vector3.up * 2;

    void Update()
    {
        float dt = Time.deltaTime;
        ui.Update();
        bool touch = TouchUI.Enabled;
        bool locked = Cursor.lockState == CursorLockMode.Locked || AutoTest || (touch && started);
        if ((!locked || gameOver) && (Input.GetMouseButtonDown(0) || ui.AnyTap || ui.Down("throw")))
        {
            if (gameOver) Restart();
            if (!touch) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
            started = true;
            return;
        }
        if (!locked || gameOver) { charging = false; arc.enabled = false; return; }

        yaw += Input.GetAxisRaw("Mouse X") * 2.2f + ui.Look.x;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 2.2f - ui.Look.y, -75, 75);
        cc.transform.rotation = Quaternion.Euler(0, yaw, 0);
        head.localRotation = Quaternion.Euler(pitch, 0, 0);

        var move = new Vector3(Input.GetAxisRaw("Horizontal") + ui.Move.x, 0, Input.GetAxisRaw("Vertical") + ui.Move.y);
        move = cc.transform.TransformDirection(Vector3.ClampMagnitude(move, 1)) * (Input.GetKey(KeyCode.LeftShift) ? 7 : 4.5f);
        cc.Move((move + Vector3.down * 5) * dt);
        // keep inside the arena
        var pos = cc.transform.position; var flat = new Vector2(pos.x, pos.z);
        if (flat.magnitude > 30) { flat = flat.normalized * 30; cc.enabled = false; cc.transform.position = new Vector3(flat.x, pos.y, flat.y); cc.enabled = true; }

        crouch = Mathf.MoveTowards(crouch, Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl) || ui.Held("crouch") ? 1 : 0, dt * 6);
        head.localPosition = new Vector3(0, 1.6f - crouch * .7f, 0);
        cc.height = 1.8f - crouch * .7f; cc.center = new Vector3(0, cc.height / 2, 0);

        if (Input.GetMouseButtonDown(0) || ui.Down("throw")) { charging = true; charge = 0; }
        if (charging) charge = Mathf.Min(1, charge + dt * .9f);
        if (charging && (Input.GetMouseButtonUp(0) || ui.Up("throw")))
        {
            charging = false;
            Snowball.Spawn(ThrowOrigin, ThrowVel, true, cc);
            charge = 0;
        }

        arc.enabled = charging;
        if (charging)
        {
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

    void OnGUI()
    {
        float w = Screen.width, h = Screen.height;
        G.Text(new Rect(16, 10, 400, 40), $"SCORE {score}    WAVE {wave}", .032f);
        G.Bar(new Rect(16, 12 + h * .045f, w * .18f, h * .016f), hp / 100f, G.Hex("ff4d6d"));
        if (charging) G.Bar(new Rect(w / 2 - w * .1f, h * .9f, w * .2f, h * .014f), charge, Color.white);
        if (Live) { var old = GUI.color; GUI.color = Color.white; GUI.DrawTexture(new Rect(w / 2 - 3, h / 2 - 3, 6, 6), Texture2D.whiteTexture); GUI.color = old; }

        if (Live) ui.Draw();
        if ((Cursor.lockState != CursorLockMode.Locked && !AutoTest && !(TouchUI.Enabled && started)) || gameOver)
        {
            G.Dim(.55f);
            G.Text(new Rect(0, h * .28f, w, h * .1f), gameOver ? $"Buried in snow!  Score {score}" : "MERRY SNOWBALL SHOWDOWN", .065f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .42f, w, 40), TouchUI.Enabled ? "Left stick move · drag right side to look · HOLD THROW to charge, release to throw · DUCK" : "WASD move · mouse look · HOLD left click to charge, release to throw · C crouch · Shift sprint", .028f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .48f, w, 40), "Hit the snowmen before they bury you. Hide behind the snow walls.", .028f, TextAnchor.MiddleCenter);
            G.Text(new Rect(0, h * .58f, w, 50), (TouchUI.Enabled ? "Tap" : "Click") + (gameOver ? " to play again" : " to play"), .04f, TextAnchor.MiddleCenter);
        }
    }
}

/// A thrown snowball: real Rigidbody under gravity, resolved through collision callbacks.
public class Snowball : MonoBehaviour
{
    bool fromPlayer;
    float life = 6;

    public static void Spawn(Vector3 pos, Vector3 vel, bool fromPlayer, Collider ignore)
    {
        var go = G.Prim(PrimitiveType.Sphere, pos, Vector3.one * .3f, Color.white);
        go.name = "Snowball";
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = .2f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.linearVelocity = vel;
        if (ignore) Physics.IgnoreCollision(go.GetComponent<Collider>(), ignore);
        go.AddComponent<Snowball>().fromPlayer = fromPlayer;
    }

    void Update() { if ((life -= Time.deltaTime) < 0) Destroy(gameObject); }

    void OnCollisionEnter(Collision c)
    {
        if (fromPlayer)
        {
            var s = c.collider.GetComponentInParent<Snowman>();
            if (s) s.Hit();
        }
        else if (c.collider is CharacterController) SnowballGame.I.HitPlayer();
        Destroy(gameObject);
    }
}

/// Snowman enemy: wanders between spots, faces the player and lobs snowballs on a ballistic arc.
public class Snowman : MonoBehaviour
{
    int hp = 2;
    float cool, flash;
    Vector3 target;
    CapsuleCollider col;
    static readonly Color[] HATS = { G.Hex("c62828"), G.Hex("1565c0"), G.Hex("2e7d32"), G.Hex("6a1b9a") };

    public static Snowman Create(Vector3 pos)
    {
        var root = new GameObject("Snowman");
        root.transform.position = pos;
        var t = root.transform;
        var snow = new Color(.97f, .98f, 1f);
        G.Prim(PrimitiveType.Sphere, new Vector3(0, .6f, 0), Vector3.one * 1.2f, snow, t, false);
        G.Prim(PrimitiveType.Sphere, new Vector3(0, 1.4f, 0), Vector3.one * .84f, snow, t, false);
        G.Prim(PrimitiveType.Sphere, new Vector3(0, 1.95f, 0), Vector3.one * .6f, snow, t, false);
        var nose = Meshes.ConeObj(new Vector3(0, 1.95f, .25f), .06f, .35f, G.Hex("ff8a00"), t);
        nose.transform.localRotation = Quaternion.Euler(90, 0, 0);
        G.Prim(PrimitiveType.Sphere, new Vector3(-.1f, 2.05f, .27f), Vector3.one * .08f, Color.black, t, false);
        G.Prim(PrimitiveType.Sphere, new Vector3(.1f, 2.05f, .27f), Vector3.one * .08f, Color.black, t, false);
        G.Prim(PrimitiveType.Cylinder, new Vector3(0, 2.38f, 0), new Vector3(.42f, .18f, .42f), HATS[Random.Range(0, 4)], t, false);
        var s = root.AddComponent<Snowman>();
        s.col = root.AddComponent<CapsuleCollider>();
        s.col.center = new Vector3(0, 1.15f, 0); s.col.height = 2.3f; s.col.radius = .6f;
        s.cool = 1.5f + Random.value * 2;
        s.target = pos;
        return s;
    }

    public void Hit()
    {
        if (hp <= 0) return;
        hp--; flash = .15f;
        bool killed = hp <= 0;
        SnowballGame.I.SnowmanHit(this, killed);
        if (killed) Destroy(gameObject);
    }

    void Update()
    {
        var game = SnowballGame.I;
        if (!game.Live) return;
        float dt = Time.deltaTime;
        var p = transform.position;
        var player = game.PlayerChest;

        if (Vector3.Distance(p, target) < .3f)
        {
            target = new Vector3(p.x + (Random.value - .5f) * 8, 0, p.z + (Random.value - .5f) * 8);
            if (new Vector2(target.x, target.z).magnitude > 28) target *= .8f;
            if (Vector3.Distance(target, new Vector3(player.x, 0, player.z)) < 8) target = new Vector3(p.x, 0, p.z - 3);
        }
        var step = Vector3.MoveTowards(p, target, 1.2f * dt);
        // don't walk into walls or other snowmen
        if (!Physics.CheckSphere(step + Vector3.up * .7f, .6f, ~0, QueryTriggerInteraction.Ignore) || OnlySelf(step)) transform.position = step;
        else target = p;

        var look = new Vector3(player.x, 0, player.z) - new Vector3(p.x, 0, p.z);
        if (look.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(look);
        transform.localScale = Vector3.one * (flash > 0 ? .9f : 1); flash -= dt;

        cool -= dt;
        if (cool <= 0)
        {
            cool = Mathf.Max(1.2f, 3.5f - game.Wave * .25f) + Random.value * 1.5f;
            var from = p + Vector3.up * 1.9f + transform.forward * .7f;
            var to = player + Vector3.down * .2f;
            // usually hold fire when a wall blocks the line of sight
            if (Physics.Linecast(from, to, out var hit) && !(hit.collider is CharacterController) && Random.value < .6f) return;
            float flat = new Vector2(to.x - from.x, to.z - from.z).magnitude, T = Mathf.Max(.6f, flat / 14f);
            float g = -Physics.gravity.y;
            var v = new Vector3((to.x - from.x) / T, (to.y - from.y + .5f * g * T * T) / T, (to.z - from.z) / T);
            v.x += (Random.value - .5f) * 2.5f; v.z += (Random.value - .5f) * 2.5f;   // inaccuracy
            Snowball.Spawn(from, v, false, col);
        }
    }

    bool OnlySelf(Vector3 at)
    {
        foreach (var c in Physics.OverlapSphere(at + Vector3.up * .7f, .6f))
            if (c != col && c.name != "Ground") return false;
        return true;
    }
}
