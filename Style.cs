using System;
using TMPro;
using UnityEngine;

namespace AncientDungeonAP
{
    internal static class Style
    {
        private static TMP_FontAsset font;
        private static bool tried;

        // A Windows serif in small caps; falls back to the game's default font.
        private static TMP_FontAsset Font
        {
            get
            {
                if (font == null && !tried)
                {
                    tried = true;
                    try { font = TMP_FontAsset.CreateFontAsset("Palatino Linotype", "Regular", 90); }
                    catch (Exception e) { Plugin.Write("Serif font unavailable: " + e.Message); }
                    if (font != null) font.hideFlags = HideFlags.HideAndDontSave;
                }
                return font;
            }
        }

        internal static void Apply(TMP_Text t)
        {
            try { if (Font != null) t.font = Font; }
            catch (Exception e) { Plugin.Write("Font not applied: " + e.Message); }
            t.alignment = TextAlignmentOptions.Center;
            t.color = new Color(0.97f, 0.94f, 0.88f, 1f);
        }

        internal static TextMeshPro Text(float size, float width, float height)
        {
            var t = new GameObject("ApText").AddComponent<TextMeshPro>();
            try { if (Font != null) t.font = Font; }
            catch (Exception e) { Plugin.Write("Font not applied: " + e.Message); }
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.SmallCaps;
            t.color = new Color(0.97f, 0.94f, 0.88f, 1f);
            t.rectTransform.sizeDelta = new Vector2(width, height);
            try { t.outlineWidth = 0.18f; t.outlineColor = new Color32(12, 10, 20, 255); }
            catch (Exception e) { Plugin.Write("No outline: " + e.Message); }
            return t;
        }
    }
}
