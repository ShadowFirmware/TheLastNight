using UnityEngine;

namespace TheLastNight
{
    /// <summary>
    /// Co-op: how good a player's connection is, next to their name — four bars like a phone's signal, coloured
    /// (green / yellow / red), and the round trip in ms beside them. Drawn with plain boxes (no glyphs needed).
    /// </summary>
    public static class Signal
    {
        /// <summary>Bars inside <paramref name="bars"/>, then "NN ms" to their right. ms &lt; 0: nothing to show.</summary>
        public static void Draw(Rect bars, int ms, GUIStyle text, float alpha = 1f)
        {
            if (ms < 0)
                return;
            int lit = ms < 80 ? 4 : ms < 150 ? 3 : ms < 250 ? 2 : 1;
            Color on = ms < 80 ? new Color(0.45f, 0.95f, 0.5f) : ms < 150 ? new Color(0.55f, 0.9f, 0.45f)
                : ms < 250 ? new Color(0.98f, 0.82f, 0.3f) : new Color(0.98f, 0.4f, 0.35f);
            Color off = new Color(1f, 1f, 1f, 0.18f);
            var old = GUI.color;
            float gap = bars.width * 0.08f, bw = (bars.width - gap * 3f) / 4f;
            for (int i = 0; i < 4; i++)
            {
                float bh = bars.height * (0.35f + 0.65f * i / 3f);
                var c = i < lit ? on : off;
                GUI.color = new Color(c.r, c.g, c.b, c.a * alpha);
                GUI.DrawTexture(new Rect(bars.x + i * (bw + gap), bars.yMax - bh, bw, bh), Texture2D.whiteTexture);
            }
            GUI.color = new Color(on.r, on.g, on.b, 0.9f * alpha);
            GUI.Label(new Rect(bars.xMax + 8f, bars.y - 6f, 120f, bars.height + 12f), ms + " ms", text);
            GUI.color = old;
        }
    }
}
