using System.Collections.Generic;
using UnityEngine;

/// Loads the low-poly Sketchfab models in Resources/Models (CC BY, see CREDITS.md) and fits them to the sizes
/// the procedural primitives used. Every helper returns null when a model is missing, so callers keep their
/// primitives as a fallback and the game never breaks. Materials are replaced with palette Lit materials, so
/// the cosy palette holds and no shader is needed beyond Resources/Lit.mat.
public static class SnowballModels
{
    static readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

    static GameObject Load(string name)
    {
        if (!prefabs.TryGetValue(name, out var p))
        {
            p = Resources.Load<GameObject>("Models/" + name);
            prefabs[name] = p;
        }
        return p;
    }

    /// Instantiates a model under a new root at `pos` (yaw in degrees). The model is measured at the world origin
    /// first, then parented, so the parent's own transform never skews the fit.
    static GameObject Place(string name, float height, bool fitMax, Transform parent, Vector3 pos, float yaw)
    {
        var prefab = Load(name);
        if (!prefab) return null;
        var model = Object.Instantiate(prefab);
        foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);

        var b = Measure(model);
        float extent = fitMax ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : b.size.y;
        if (extent > 0.0001f)
        {
            float s = height / extent;
            model.transform.localScale = Vector3.one * s;
            b = Measure(model);
            model.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);
        }

        var root = new GameObject(name).transform;
        root.SetParent(parent, false);
        root.localPosition = pos;
        root.localRotation = Quaternion.Euler(0, yaw, 0);
        model.transform.SetParent(root, false);
        return root.gameObject;
    }

    static Bounds Measure(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    /// Replaces each material with a palette colour. A material whose name contains a key in `byName` takes that
    /// colour, everything else takes `fallback`. Materials are cached by G.Mat, so this allocates nothing per frame.
    static void Paint(GameObject go, Color fallback, Dictionary<string, Color> byName = null)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Color c = fallback;
                if (byName != null && mats[i])
                    foreach (var kv in byName)
                        if (mats[i].name.Contains(kv.Key)) { c = kv.Value; break; }
                mats[i] = G.Mat(c);
            }
            r.sharedMaterials = mats;
        }
    }

    /// Snowman body: the model's own silhouette, snow white. The caller keeps the procedural hat, scarf and face,
    /// which carry each enemy type's identity. Model height is 2.3 m to match the old three-ball body.
    public static GameObject SnowmanBody(Transform parent)
    {
        var go = Place("Snowman", 2.3f, false, parent, Vector3.zero, 0);
        if (go) Paint(go, G.Hex("f7fbff"));
        return go;
    }

    public static GameObject Pine(Vector3 pos, float scale, Transform parent)
    {
        var go = Place("PineTree", 4.4f, false, parent, pos, 0);
        if (!go) return null;
        go.transform.localScale = Vector3.one * scale;
        Paint(go, G.Hex("2f6b4a"));
        return go;
    }

    public static GameObject Lantern(Vector3 pos, Transform parent)
    {
        var go = Place("Lantern", 1.9f, false, parent, pos, 0);
        if (go) Paint(go, G.Hex("ffb35a"));
        return go;
    }

    /// Log cabin for the far edge of the field. Colours are set per imported material name.
    public static GameObject Cabin(Vector3 pos, float yaw, Transform parent)
    {
        var go = Place("LogCabin", 3.4f, false, parent, pos, yaw);
        if (!go) return null;
        Paint(go, G.Hex("7a4e2d"), new Dictionary<string, Color>
        {
            { "Glass", G.Hex("ffe3a3") },
            { "Roof", G.Hex("f7fbff") },
            { "Knob", G.Hex("ffd166") },
            { "Door", G.Hex("4a2e1a") },
        });
        return go;
    }

    /// A present sized to `size` metres on its longest side. Body takes `body`, the ribbon takes gold.
    public static GameObject Present(Vector3 pos, float size, Color body, Color ribbon, Transform parent)
    {
        var go = Place("Present", size, true, parent, pos, 0);
        if (go) Paint(go, body, new Dictionary<string, Color> { { "Gift_Pink", ribbon } });
        return go;
    }
}
