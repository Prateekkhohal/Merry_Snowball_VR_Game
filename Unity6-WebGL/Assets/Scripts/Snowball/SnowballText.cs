using System.Collections.Generic;
using UnityEngine;

/// OnGUI text for Merry Snowball Showdown. Same look as G.Text (bold, drop shadow, size relative to screen
/// height), but the label rect is always at least 1.4x the font size tall, so descenders (y, g, p, comma)
/// are not clipped by a short rect. Middle-anchored text keeps its centre.
public static class SnowballText
{
    static readonly Dictionary<int, GUIStyle> styles = new Dictionary<int, GUIStyle>();

    static GUIStyle StyleFor(int size, TextAnchor anchor)
    {
        int key = size * 16 + (int)anchor;
        if (styles.TryGetValue(key, out var s)) return s;
        s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = FontStyle.Bold, wordWrap = false };
        s.normal.textColor = Color.white;
        styles[key] = s;
        return s;
    }

    public static void Draw(Rect r, string text, float relSize, TextAnchor anchor = TextAnchor.UpperLeft, Color? color = null)
    {
        int px = Mathf.Max(10, Mathf.RoundToInt(Screen.height * relSize));
        float need = px * 1.4f;
        if (r.height < need)
        {
            // grow the rect evenly around its original centre (middle anchors) or downwards (top anchors)
            float grow = need - r.height;
            bool middle = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.MiddleLeft || anchor == TextAnchor.MiddleRight;
            r.y -= middle ? grow * .5f : 0;
            r.height = need;
        }
        var st = StyleFor(px, anchor);
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0, 0, 0, .7f);
        GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, st);
        st.normal.textColor = color ?? Color.white;
        GUI.Label(r, text, st);
        st.normal.textColor = old;
    }
}
