using UnityEngine;

/// Pooled impact effects. One looping particle system is shared by every puff, so bursts never allocate
/// GameObjects or materials; particles are emitted directly at a world position with EmitParams.
public static class SnowballFx
{
    static ParticleSystem burst;
    static readonly Color Snow = new Color(.97f, .99f, 1f), Tint = new Color(.74f, .84f, 1f);

    public static void Init(Transform root)
    {
        if (burst) return;
        var go = new GameObject("SnowFx");
        go.transform.SetParent(root, false);
        burst = go.AddComponent<ParticleSystem>();
        var main = burst.main;
        main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = .5f; main.startSpeed = 2f; main.startSize = .2f;
        main.gravityModifier = .6f; main.maxParticles = 600;
        var em = burst.emission; em.enabled = false;
        var sh = burst.shape; sh.enabled = false;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = G.LineMat();
        burst.Play();
    }

    /// Spawns n snow flecks at pos. scale 1 is a small puff; 2+ is a wall crumble.
    public static void Puff(Vector3 pos, int n = 10, float scale = 1f)
    {
        if (!burst) return;
        var ep = new ParticleSystem.EmitParams { position = pos };
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) + .35f;
            ep.velocity = d.normalized * Random.Range(1.5f, 4f) * Mathf.Sqrt(scale);
            ep.startSize = Random.Range(.12f, .26f) * scale;
            ep.startLifetime = Random.Range(.35f, .65f);
            ep.startColor = (Color32)Color.Lerp(Snow, Tint, Random.value);
            burst.Emit(ep, 1);
        }
    }
}
