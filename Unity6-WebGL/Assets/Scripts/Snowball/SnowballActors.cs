using System.Collections.Generic;
using UnityEngine;

public enum SnowEnemy { Lobber, Rusher, Volley }

/// A thrown snowball: pooled Rigidbody under gravity with a short trail. Resolves on its first contact.
public class SnowballShot : MonoBehaviour
{
    static readonly Stack<SnowballShot> pool = new Stack<SnowballShot>();
    static readonly List<SnowballShot> live = new List<SnowballShot>();
    bool fromPlayer, spent;
    int damage;
    float life;
    Collider owner;
    Rigidbody rb;
    SphereCollider col;
    TrailRenderer trail;

    public static void Spawn(Vector3 pos, Vector3 vel, bool fromPlayer, Collider owner, int damage = 0)
    {
        var b = pool.Count > 0 ? pool.Pop() : Create();
        b.transform.position = pos;
        b.fromPlayer = fromPlayer; b.damage = damage; b.owner = owner;
        b.spent = false; b.life = 6f;
        if (owner) Physics.IgnoreCollision(b.col, owner, true);
        b.gameObject.SetActive(true);
        b.rb.linearVelocity = vel;
        b.trail.Clear();
        live.Add(b);
    }

    public static void ClearAll()
    {
        for (int i = live.Count - 1; i >= 0; i--) live[i].Despawn();
    }

    static SnowballShot Create()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "SnowballShot";
        go.transform.localScale = Vector3.one * .3f;
        go.GetComponent<Renderer>().sharedMaterial = G.Mat(Color.white);
        var b = go.AddComponent<SnowballShot>();
        b.col = go.GetComponent<SphereCollider>();
        b.rb = go.AddComponent<Rigidbody>();
        b.rb.mass = .2f;
        b.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        b.trail = go.AddComponent<TrailRenderer>();
        b.trail.time = .12f; b.trail.startWidth = .2f; b.trail.endWidth = .02f;
        b.trail.sharedMaterial = G.LineMat();
        b.trail.startColor = new Color(1, 1, 1, .6f); b.trail.endColor = new Color(1, 1, 1, 0);
        b.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return b;
    }

    void Update()
    {
        if ((life -= Time.deltaTime) <= 0) Despawn();
    }

    void Despawn()
    {
        if (owner) Physics.IgnoreCollision(col, owner, false);
        owner = null;
        live.Remove(this);
        gameObject.SetActive(false);
        pool.Push(this);
    }

    void OnCollisionEnter(Collision c)
    {
        if (spent) return;
        spent = true;
        Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
        var enemy = c.collider.GetComponentInParent<SnowballEnemy>();
        var wall = c.collider.GetComponentInParent<SnowballWall>();
        if (fromPlayer)
        {
            if (enemy) enemy.Hit(rb.linearVelocity, p);
            else if (wall) wall.Chip(p);
            else SnowballFx.Puff(p, 8, .8f);
        }
        else if (c.collider is CharacterController)
        {
            SnowballGame.I.HitPlayer(damage, p);
        }
        else if (wall) wall.Chip(p);
        else SnowballFx.Puff(p, 6, .6f);
        Despawn();
    }
}

/// Snowman enemy. Three throw patterns: Lobber (arcing lob), Rusher (close, fast flat shots, fragile),
/// Volley (slow, big, fires a three-ball fan). Enemies pop in with a staggered ease and back off when the
/// player gets close, so each one circles the player at its own range.
public class SnowballEnemy : MonoBehaviour
{
    public SnowEnemy type;
    public float size = 1f;
    int hp;
    float cool, flash, squash, pop, deathT;
    bool dead, tinted;
    Vector3 target, knock;
    CapsuleCollider col;
    Renderer[] parts;
    Color[] baseCol;
    MaterialPropertyBlock mpb;
    static readonly Color HitTint = new Color(1f, .56f, .64f);
    static readonly Collider[] probe = new Collider[16];

    public int Bonus => type == SnowEnemy.Volley ? 40 : type == SnowEnemy.Rusher ? 20 : 0;

    public static SnowballEnemy Create(Vector3 pos, SnowEnemy type, float delay)
    {
        var root = new GameObject("Snowman " + type);
        var t = root.transform;
        t.position = pos;
        var snow = G.Hex("f7fbff");
        Color hat, scarf;
        float size; int hp;
        switch (type)
        {
            case SnowEnemy.Rusher: hat = G.Hex("1565c0"); scarf = G.Hex("00897b"); size = .85f; hp = 1; break;
            case SnowEnemy.Volley: hat = G.Hex("6a1b9a"); scarf = G.Hex("ffd166"); size = 1.15f; hp = 3; break;
            default: hat = G.Hex("c62828"); scarf = G.Hex("2e7d32"); size = 1f; hp = 2; break;
        }
        // body: Sketchfab snowman, or three snow balls if the model is missing
        if (!SnowballModels.SnowmanBody(t))
        {
            G.Prim(PrimitiveType.Sphere, new Vector3(0, .6f, 0), Vector3.one * 1.2f, snow, t, false);
            G.Prim(PrimitiveType.Sphere, new Vector3(0, 1.4f, 0), Vector3.one * .84f, snow, t, false);
            G.Prim(PrimitiveType.Sphere, new Vector3(0, 1.95f, 0), Vector3.one * .6f, snow, t, false);
        }
        G.Prim(PrimitiveType.Cylinder, new Vector3(0, 1.6f, 0), new Vector3(.78f, .06f, .78f), scarf, t, false);
        var nose = Meshes.ConeObj(new Vector3(0, 1.95f, .25f), .06f, .35f, G.Hex("ff8a00"), t);
        nose.transform.localRotation = Quaternion.Euler(90, 0, 0);
        G.Prim(PrimitiveType.Sphere, new Vector3(-.1f, 2.05f, .27f), Vector3.one * .08f, Color.black, t, false);
        G.Prim(PrimitiveType.Sphere, new Vector3(.1f, 2.05f, .27f), Vector3.one * .08f, Color.black, t, false);
        G.Prim(PrimitiveType.Cylinder, new Vector3(0, 2.38f, 0), new Vector3(.42f, .18f, .42f), hat, t, false);

        var s = root.AddComponent<SnowballEnemy>();
        s.type = type; s.size = size; s.hp = hp;
        s.pop = -delay;
        s.cool = 1.2f + Random.value * 1.5f + delay;
        s.target = pos;
        s.col = root.AddComponent<CapsuleCollider>();
        s.col.center = new Vector3(0, 1.15f, 0); s.col.height = 2.3f; s.col.radius = .55f;
        s.parts = root.GetComponentsInChildren<Renderer>();
        s.baseCol = new Color[s.parts.Length];
        for (int i = 0; i < s.parts.Length; i++) s.baseCol[i] = s.parts[i].sharedMaterial.color;
        s.mpb = new MaterialPropertyBlock();
        t.localScale = Vector3.zero;
        return s;
    }

    /// Called by a shot. Knockback follows the shot's direction, the body squashes and flashes.
    public void Hit(Vector3 shotVel, Vector3 at)
    {
        if (dead) return;
        hp--; flash = .16f; squash = 1f;
        Vector3 k = new Vector3(shotVel.x, 0, shotVel.z);
        knock = (k.sqrMagnitude > .01f ? k.normalized : -transform.forward) * 4.5f;
        bool killed = hp <= 0;
        SnowballFx.Puff(at, killed ? 22 : 9, killed ? 1.5f : .8f);
        SnowballAudio.Play(killed ? SnowSfx.Kill : SnowSfx.Splat, killed ? .9f : .6f);
        SnowballGame.I.SnowmanHit(this, killed, at);
        if (killed) { dead = true; deathT = 0; col.enabled = false; }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dead)
        {
            deathT += dt;
            float k = Mathf.Clamp01(deathT / .4f);
            transform.localScale = Vector3.one * size * (1 - k * k);
            transform.Rotate(0, 900 * dt, 0);
            if (deathT >= .4f) Destroy(gameObject);
            return;
        }
        if (pop < 1) pop = Mathf.Min(1, pop + dt / .45f);
        squash = Mathf.MoveTowards(squash, 0, dt * 5f);
        flash -= dt;
        knock *= Mathf.Exp(-dt * 9f);

        var game = SnowballGame.I;
        if (game.Live && pop >= 1) Think(dt, game);
        ApplyVisual();
    }

    void Think(float dt, SnowballGame game)
    {
        var p = transform.position;
        var player = game.PlayerChest;
        var flatP = new Vector3(player.x, 0, player.z);
        var here = new Vector3(p.x, 0, p.z);
        float speed = type == SnowEnemy.Rusher ? 2.4f : type == SnowEnemy.Volley ? .8f : 1.3f;

        if (Vector3.Distance(here, target) < .3f) PickTarget(here, flatP);
        Vector3 step = Vector3.MoveTowards(here, target, speed * dt) + knock * dt;
        step.y = 0;
        if (CanStand(step)) transform.position = step;
        else target = here;

        var look = flatP - here;
        if (look.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(look);

        cool -= dt;
        if (cool <= 0)
        {
            cool = Cooldown(game.Wave) + Random.value * 1.2f;
            Fire(player);
        }
    }

    /// Pick a spot on a ring around the player at this enemy's preferred range, with a random angle.
    void PickTarget(Vector3 here, Vector3 flatP)
    {
        float lo = type == SnowEnemy.Rusher ? 4f : type == SnowEnemy.Volley ? 10f : 9f;
        float hi = type == SnowEnemy.Rusher ? 6f : type == SnowEnemy.Volley ? 13f : 14f;
        Vector3 dir = here - flatP;
        if (dir.sqrMagnitude < .01f) dir = Vector3.back;
        dir = Quaternion.Euler(0, Random.Range(-60f, 60f), 0) * dir.normalized;
        target = flatP + dir * Random.Range(lo, hi);
        if (target.magnitude > 26f) target = target.normalized * 26f;
    }

    float Cooldown(int wave)
    {
        switch (type)
        {
            case SnowEnemy.Rusher: return Mathf.Max(1f, 2f - wave * .1f);
            case SnowEnemy.Volley: return Mathf.Max(2.2f, 4f - wave * .2f);
            default: return Mathf.Max(1.3f, 3.2f - wave * .2f);
        }
    }

    void Fire(Vector3 player)
    {
        var p = transform.position;
        var from = p + Vector3.up * 1.9f + transform.forward * .7f;
        var to = player + Vector3.down * .2f;
        // usually hold fire when a wall blocks the line of sight
        if (Physics.Linecast(from, to, out var hit, ~0, QueryTriggerInteraction.Ignore)
            && !(hit.collider is CharacterController) && Random.value < .6f) return;

        float flat = new Vector2(to.x - from.x, to.z - from.z).magnitude;
        float T = type == SnowEnemy.Rusher ? .55f : Mathf.Max(.6f, flat / 14f);
        float g = -Physics.gravity.y;
        Vector3 d = to - from;
        Vector3 v = new Vector3(d.x / T, (d.y + .5f * g * T * T) / T, d.z / T);

        if (type == SnowEnemy.Volley)
        {
            for (int i = -1; i <= 1; i++)
                SnowballShot.Spawn(from, Quaternion.AngleAxis(i * 12f, Vector3.up) * v, false, col, 4);
        }
        else
        {
            float inacc = type == SnowEnemy.Rusher ? .5f : 2.2f;
            v.x += (Random.value - .5f) * inacc; v.z += (Random.value - .5f) * inacc;
            SnowballShot.Spawn(from, v, false, col, type == SnowEnemy.Rusher ? 7 : 8);
        }
        SnowballAudio.Play(SnowSfx.Lob, .35f);
    }

    /// True when nothing solid (walls, other snowmen) overlaps this spot. Ignores itself and the ground.
    bool CanStand(Vector3 at)
    {
        int n = Physics.OverlapSphereNonAlloc(at + Vector3.up * .7f, .55f, probe, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = probe[i];
            if (c != col && c.name != "Ground") return false;
        }
        return true;
    }

    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float u = x - 1f;
        return 1f + c3 * u * u * u + c1 * u * u;
    }

    void ApplyVisual()
    {
        float s = pop <= 0 ? 0 : EaseOutBack(Mathf.Min(1f, pop));
        var sc = Vector3.one * (size * s);
        sc.x *= 1f + squash * .3f; sc.y *= 1f - squash * .3f;
        transform.localScale = sc;

        float f = Mathf.Clamp01(flash / .16f);
        if (f > 0 || tinted)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                mpb.SetColor("_Color", Color.Lerp(baseCol[i], HitTint, f));
                parts[i].SetPropertyBlock(mpb);
            }
            tinted = f > 0;
        }
    }
}

/// A snow fort wall with a few hits in it. Snowballs from either side chip it; at zero it crumbles and stops
/// blocking. SnowballWall.RepairAll regrows every fort during the break between waves.
public class SnowballWall : MonoBehaviour
{
    public static readonly List<SnowballWall> All = new List<SnowballWall>();
    const int MaxHp = 4;
    int hp;
    bool broken;
    float shake;
    Vector3 home, size;

    public static SnowballWall Create(Vector3 pos, Vector3 size)
    {
        var root = new GameObject("SnowWall");
        root.transform.position = pos;
        var w = root.AddComponent<SnowballWall>();
        var box = root.AddComponent<BoxCollider>();
        box.size = size;
        G.Prim(PrimitiveType.Cube, Vector3.zero, size, G.Hex("f7fbff"), root.transform, false).name = "Block";
        // lumpy snow along the top edge
        bool alongX = size.x >= size.z;
        float length = alongX ? size.x : size.z;
        int bumps = Mathf.Max(1, Mathf.RoundToInt(length / 1.6f));
        for (int i = 0; i < bumps; i++)
        {
            float along = (i + .5f) / bumps - .5f;
            Vector3 p = alongX ? new Vector3(along * size.x, size.y * .5f + .12f, 0)
                               : new Vector3(0, size.y * .5f + .12f, along * size.z);
            G.Prim(PrimitiveType.Sphere, p, Vector3.one * .5f, G.Hex("ffffff"), root.transform, false);
        }
        w.hp = MaxHp; w.home = pos; w.size = size;
        All.Add(w);
        return w;
    }

    public void Chip(Vector3 at)
    {
        if (broken) return;
        hp--; shake = .2f;
        SnowballFx.Puff(at, 8, .8f);
        if (hp > 0) { SnowballAudio.Play(SnowSfx.Splat, .3f); return; }
        broken = true;
        SnowballFx.Puff(home + Vector3.up * (size.y * .5f), 28, 2f);
        SnowballAudio.Play(SnowSfx.Crumble, .8f);
        gameObject.SetActive(false);
    }

    void Update()
    {
        if (shake <= 0) return;
        shake -= Time.deltaTime;
        transform.position = shake > 0 ? home + Random.insideUnitSphere * .06f : home;
    }

    public static void RepairAll()
    {
        foreach (var w in All)
        {
            if (w.broken)
            {
                w.broken = false;
                w.gameObject.SetActive(true);
                SnowballFx.Puff(w.home + Vector3.up * (w.size.y * .5f), 20, 1.6f);
            }
            w.hp = MaxHp; w.shake = 0;
            w.transform.position = w.home;
        }
    }
}
