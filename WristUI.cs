using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AncientDungeonAP
{
    // A small item log above the arm map, and a touch menu that works during a run.
    public class WristUI : MonoBehaviour
    {
        class Key { public TextMeshPro Text; public Action Press; public float Width; }

        readonly List<Key> keys = new List<Key>();
        readonly List<(long id, string name)> hints = new List<(long, string)>();
        PlayerController player;
        TextMeshPro log, toggle;
        GameObject menu;
        string view = "home";
        int page;
        float nextFind, nextText, readyAt;
        bool touching;

        public WristUI(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            if (Plugin.Client == null) return;
            try { Tick(); }
            catch (Exception e) { Plugin.Write("Wrist menu failed: " + e.Message); nextFind = Time.unscaledTime + 10f; player = null; }
        }

        void Tick()
        {
            if (player == null)
            {
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + 2f;
                foreach (var p in UnityEngine.Object.FindObjectsOfType<PlayerController>())
                    if (p.HasStateAuthority) player = p;
                if (player == null) return;
            }
            var cam = Camera.main;
            var map = player.minimap;
            if (cam == null || map == null || player.leftHand == null || player.rightHand == null) return;

            if (log == null) log = Make(0.16f, 0.34f, 0.2f);
            if (toggle == null) toggle = Make(0.22f, 0.12f, 0.05f);

            bool mapShown = map.gameObject.activeInHierarchy;
            log.gameObject.SetActive(mapShown);
            toggle.gameObject.SetActive(mapShown);
            var above = map.transform.position + Vector3.up * 0.14f;
            Face(log.transform, above, cam);
            Face(toggle.transform, above + Vector3.up * 0.08f, cam);
            if (Time.unscaledTime >= nextText)
            {
                nextText = Time.unscaledTime + 0.5f;
                log.text = Plugin.Client.Recent(3);
                toggle.text = "<mark=#8a6a2acc> AP MENU </mark>";
                if (menu != null && view == "hints") keys[0].Text.text = Label(Plugin.Client.HintText.Length == 0 ? "Hints: 5 keys" : Plugin.Client.HintText);
            }

            // The hand that is not wearing the map does the touching.
            var map3 = map.transform.position;
            var finger = Vector3.Distance(player.leftHand.transform.position, map3) > Vector3.Distance(player.rightHand.transform.position, map3)
                ? player.leftHand.transform.position : player.rightHand.transform.position;

            Action pressed = null;
            if (mapShown && Vector3.Distance(finger, toggle.transform.position) < 0.06f)
                pressed = () => { if (menu == null) Show("home", cam); else Close(); };
            foreach (var key in keys)
            {
                if (key.Press == null) continue;
                var local = key.Text.transform.InverseTransformPoint(finger);
                if (Mathf.Abs(local.x) < key.Width / 2f && Mathf.Abs(local.y) < 0.025f && Mathf.Abs(local.z) < 0.06f) pressed = key.Press;
            }
            // One press per touch: the hand has to leave before the next one counts.
            if (pressed != null && !touching && Time.unscaledTime >= readyAt)
            {
                readyAt = Time.unscaledTime + 0.4f;
                pressed();
            }
            touching = pressed != null;
        }

        static TextMeshPro Make(float size, float width, float height)
        {
            var t = Style.Text(size, width, height);
            t.richText = true;
            return t;
        }

        static void Face(Transform t, Vector3 position, Camera cam)
        {
            t.position = position;
            t.rotation = Quaternion.LookRotation(position - cam.transform.position);
        }

        static string Label(string s) => "<mark=#26304acc> " + s + " </mark>";

        void Close()
        {
            if (menu != null) UnityEngine.Object.Destroy(menu);
            menu = null;
            keys.Clear();
        }

        void Add(string text, float x, float y, float width, Action press)
        {
            var t = Make(0.22f, width, 0.045f);
            t.text = Label(text);
            t.transform.SetParent(menu.transform, false);
            t.transform.localPosition = new Vector3(x, y, 0f);
            keys.Add(new Key { Text = t, Press = press, Width = width });
        }

        // Builds one page of the menu in front of the player.
        void Show(string name, Camera cam)
        {
            var position = menu != null ? menu.transform.position : Vector3.zero;
            var rotation = menu != null ? menu.transform.rotation : Quaternion.identity;
            if (menu == null)
            {
                var forward = cam.transform.forward;
                forward.y = 0f;
                forward.Normalize();
                position = cam.transform.position + forward * 0.45f - Vector3.up * 0.1f;
                rotation = Quaternion.LookRotation(forward);
            }
            Close();
            view = name;
            menu = new GameObject("ApWristMenu");
            menu.transform.position = position;
            menu.transform.rotation = rotation;

            if (name == "home")
            {
                Add("ARCHIPELAGO", 0, 0.18f, 0.4f, null);
                Add("Tracker", 0, 0.11f, 0.3f, () => Show("tracker", cam));
                Add("Item Log", 0, 0.05f, 0.3f, () => Show("log", cam));
                Add("Hints", 0, -0.01f, 0.3f, () => { hints.Clear(); hints.AddRange(Plugin.Client.Hintable()); page = 0; Show("hints", cam); });
                Add("Settings", 0, -0.07f, 0.3f, () => Show("settings", cam));
                Add("Close", 0, -0.14f, 0.2f, Close);
                return;
            }
            if (name == "tracker" || name == "log")
            {
                var body = Make(0.2f, 0.5f, 0.4f);
                body.richText = false;
                body.text = name == "tracker" ? Plugin.Client.Tracker() : Plugin.Client.ItemLog().Replace('_', ' ');
                body.transform.SetParent(menu.transform, false);
                body.transform.localPosition = new Vector3(0, 0.05f, 0f);
                Add("Back", 0, -0.2f, 0.2f, () => Show("home", cam));
                return;
            }
            if (name == "settings")
            {
                Action<Action> change = a => { a(); Settings.Save?.Invoke(); Show("settings", cam); };
                Add("Pop-ups: " + (Settings.Popups ? "ON" : "OFF"), 0, 0.12f, 0.3f, () => change(() => Settings.Popups = !Settings.Popups));
                Add("Traps: " + (Settings.Traps ? "ON" : "OFF"), 0, 0.06f, 0.3f, () => change(() => Settings.Traps = !Settings.Traps));
                Add("Death Link: " + (Plugin.Client.DeathLinkOn ? "ON" : "OFF"), 0, 0f, 0.3f, () => change(Plugin.Client.ToggleDeathLink));
                Add("Coins x" + CoinPatch.Multiplier + " (tap to change)", 0, -0.06f, 0.34f, () => change(() => CoinPatch.Multiplier = CoinPatch.Multiplier % 10 + 1));
                Add("Back", 0, -0.14f, 0.2f, () => Show("home", cam));
                return;
            }
            Add("Hints: 5 keys", 0, 0.2f, 0.5f, null);
            for (int i = 0; i < 6 && page * 6 + i < hints.Count; i++)
            {
                var hint = hints[page * 6 + i];
                Add(hint.name, 0, 0.13f - i * 0.055f, 0.34f, () => Plugin.Client.AskHint(hint.id, hint.name));
            }
            Add("Prev", -0.13f, -0.22f, 0.11f, () => { if (page > 0) page--; Show("hints", cam); });
            Add("Back", 0, -0.22f, 0.11f, () => Show("home", cam));
            Add("Next", 0.13f, -0.22f, 0.11f, () => { if ((page + 1) * 6 < hints.Count) page++; Show("hints", cam); });
        }
    }
}
