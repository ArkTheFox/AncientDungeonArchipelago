using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AncientDungeonAP
{
    // Connection screen built into the game's main menu, so the game's own pointer clicks it.
    public partial class Menu : MonoBehaviour
    {
        public Menu(IntPtr ptr) : base(ptr) { }

        private static readonly string[] Names = { "Slot Name", "Server URL", "Server Port", "Password" };
        private static readonly string[] Rows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm.-_" };
        private readonly string[] values = { "", "", "", "" };
        private readonly TextMeshProUGUI[] fields = new TextMeshProUGUI[4];
        private readonly List<TextMeshProUGUI> letters = new List<TextMeshProUGUI>();
        private GameObject panel, openButton;
        private TextMeshProUGUI status, resultTitle, resultDetail, resultButton;
        private GameObject result;
        private bool waiting;
        private float giveUp;
        private bool shift, shownOnce;
        private int field;
        private float nextScan;

        private void Update()
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                try { Attach(); }
                catch (Exception e) { Plugin.Write("Menu failed: " + e); nextScan += 10f; }
            }
            if (panel == null || !panel.activeInHierarchy) return;
            status.text = Plugin.Client.Status + "\n" + Plugin.Client.Problem;
            if (hintResult != null) hintResult.text = Plugin.Client.HintText;
            deathButton.text = DeathText();
            if (waiting) Check();
            if (!result.activeSelf) Type(Keyboard.current);
        }

        private void Attach()
        {
            if (openButton != null) return;
            foreach (var menu in Object.FindObjectsOfType<UIMainMenu>())
            {
                var anchor = menu.versionCode;
                if (anchor == null || !anchor.gameObject.activeInHierarchy) continue;
                var canvas = anchor.canvas;
                if (canvas == null) continue;
                var area = canvas.GetComponent<RectTransform>().rect;
                if (panel != null) Object.Destroy(panel);
                Build(canvas.transform, area);
                Plugin.Write($"Menu added to canvas '{canvas.name}' ({area.width}x{area.height})");
                // Pops up by itself the first time, before a world is picked.
                panel.SetActive(!shownOnce);
                shownOnce = true;
                if (panel.activeSelf) Show();
                return;
            }
        }

        private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            var r = go.AddComponent<RectTransform>();
            r.SetParent(parent, false);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(x, y);
            return r;
        }

        private static TextMeshProUGUI Label(Transform parent, string s, float size, float x, float y, float w, float h)
        {
            var t = Box(parent, "ApLabel", x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            Style.Apply(t);
            t.fontSize = size;
            t.richText = false;
            t.raycastTarget = false;
            t.text = s;
            return t;
        }

        private static TextMeshProUGUI Click(Transform parent, string s, float x, float y, float w, float h, float size, Action action)
        {
            var r = Box(parent, "ApButton", x, y, w, h);
            var image = r.gameObject.AddComponent<Image>();
            image.color = Color.white;
            var edge = r.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0.95f, 0.76f, 0.36f, 0.55f);
            edge.effectDistance = new Vector2(2f, -2f);
            var button = r.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(0.15f, 0.18f, 0.27f, 1f);
            colors.highlightedColor = new Color(0.30f, 0.37f, 0.55f, 1f);
            colors.pressedColor = new Color(0.55f, 0.43f, 0.18f, 1f);
            colors.selectedColor = colors.normalColor;
            button.colors = colors;
            button.onClick.AddListener((UnityAction)action);
            return Label(r, s, size, 0, 0, w, h);
        }

        private void Build(Transform canvas, Rect area)
        {
            letters.Clear();
            float scale = Mathf.Min(area.width / 800f, area.height / 1100f);

            var open = Box(canvas, "ApOpen", 0, 0, 260, 60);
            open.anchorMin = open.anchorMax = open.pivot = new Vector2(1f, 1f);
            open.anchoredPosition = new Vector2(-10, -10);
            open.localScale = Vector3.one * scale;
            openButton = open.gameObject;
            Click(open, "Archipelago", 0, 0, 260, 60, 34, () => { panel.SetActive(true); Show(); });

            var p = Box(canvas, "ApPanel", 0, 0, 800, 1100);
            p.localScale = Vector3.one * scale;
            panel = p.gameObject;
            panel.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 0.98f);

            Label(p, "Archipelago", 64, 0, 455, 760, 80).color = Accent;
            Stripe(p, 415);
            status = Label(p, "", 22, 0, 382, 760, 60);
            for (int i = 0; i < 4; i++)
            {
                int n = i;
                fields[i] = Click(p, "", 0, 315 - i * 80, 720, 70, 34, () => { field = n; Refresh(); });
            }
            for (int y = 0; y < Rows.Length; y++)
                for (int x = 0; x < Rows[y].Length; x++)
                {
                    char c = Rows[y][x];
                    float left = -(Rows[y].Length - 1) * 37f;
                    letters.Add(Click(p, c.ToString(), left + x * 74, -30 - y * 74, 68, 68, 36,
                        () => Add((shift ? char.ToUpperInvariant(c) : c).ToString())));
                }
            Click(p, "Shift", -270, -330, 170, 66, 32, () => { shift = !shift; Refresh(); });
            Click(p, "Space", -90, -330, 170, 66, 32, () => Add(" "));
            Click(p, "Delete", 90, -330, 170, 66, 32, Erase);
            Click(p, "Paste", 270, -330, 170, 66, 32, Paste);
            Click(p, "Connect", -160, -430, 290, 80, 42, () =>
            {
                Plugin.Client.SaveLink(values[1].Trim() + ":" + values[2].Trim(), values[0].Trim(), values[3]);
                waiting = true;
                giveUp = Time.unscaledTime + 30f;
                Result("Connecting...", "Checking your details", "Cancel");
            });
            Click(p, "Back", 160, -430, 290, 80, 42, () => panel.SetActive(false));

            deathButton = Click(p, "", -310, -510, 148, 60, 19, () =>
            {
                Plugin.Client.ToggleDeathLink();
                deathButton.text = DeathText();
            });
            deathButton.text = DeathText();

            GameObject tracker = null;
            TextMeshProUGUI trackerText = null;
            Click(p, "Tracker", -155, -510, 148, 60, 24, () =>
            {
                trackerText.text = Plugin.Client.Tracker();
                tracker.transform.SetAsLastSibling();
                tracker.SetActive(true);
            });
            var page = Box(p, "ApTracker", 0, 0, 800, 1100);
            tracker = page.gameObject;
            tracker.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 1f);
            Label(page, "Tracker", 56, 0, 445, 760, 80);
            trackerText = Label(page, "", 34, 0, 20, 720, 760);
            Click(page, "Back", 0, -470, 300, 80, 36, () => tracker.SetActive(false));
            tracker.SetActive(false);

            BuildPages(p);

            // Covers the form while connecting and shows how it went.
            var r = Box(p, "ApResult", 0, 0, 800, 1100);
            result = r.gameObject;
            result.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 1f);
            resultTitle = Label(r, "", 58, 0, 180, 760, 160);
            resultDetail = Label(r, "", 32, 0, 0, 700, 200);
            resultButton = Click(r, "", 0, -250, 360, 90, 42, () =>
            {
                waiting = false;
                result.SetActive(false);
                if (Plugin.Client.Connected) panel.SetActive(false);
                else Refresh();
            });
            result.SetActive(false);
        }

        private TextMeshProUGUI deathButton;

        private static string DeathText() => "Death Link: " + (Plugin.Client.DeathLinkOn ? "ON" : "OFF");

        private void Result(string title, string detail, string button)
        {
            resultTitle.text = title;
            resultDetail.text = detail;
            resultButton.text = button;
            result.SetActive(true);
        }

        private void Check()
        {
            var client = Plugin.Client;
            if (client.Pending) return;
            if (client.Connected)
                Result("Connect successful", client.Status, "Continue");
            else if (client.Problem.Length > 0)
                Result("Connect failed", client.Problem, "Try again");
            else if (Time.unscaledTime > giveUp)
                Result("Connect failed", "No answer from the server. Check the URL and port.", "Try again");
            else return;
            waiting = false;
        }

        private void Show()
        {
            Plugin.Client.ReadCurrent(values);
            panel.transform.SetAsLastSibling();
            waiting = false;
            result.SetActive(false);
            field = 0;
            Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < 4; i++)
            {
                string shown = i == 3 ? new string('*', values[i].Length) : values[i];
                fields[i].text = Names[i] + ":  " + shown + (field == i ? "_" : "");
                fields[i].color = field == i ? new Color(1f, 0.83f, 0.48f, 1f) : new Color(0.97f, 0.94f, 0.88f, 1f);
            }
            foreach (var t in letters)
                t.fontStyle = shift ? FontStyles.UpperCase : FontStyles.Normal;
        }

        private void Add(string s)
        {
            if (values[field].Length + s.Length <= 64) values[field] += s;
            Refresh();
        }

        private void Erase()
        {
            if (values[field].Length > 0) values[field] = values[field].Substring(0, values[field].Length - 1);
            Refresh();
        }

        private void Paste() => Add((GUIUtility.systemCopyBuffer ?? "").Trim());

        private static bool Hit(Keyboard kb, Key k) => kb[k].wasPressedThisFrame;

        // The PC keyboard works too.
        private void Type(Keyboard kb)
        {
            if (kb == null) return;
            bool upper = kb[Key.LeftShift].isPressed || kb[Key.RightShift].isPressed;
            if (kb[Key.LeftCtrl].isPressed || kb[Key.RightCtrl].isPressed)
            {
                if (Hit(kb, Key.V)) Paste();
                return;
            }
            for (var k = Key.A; k <= Key.Z; k++)
                if (Hit(kb, k)) Add(((char)((upper ? 'A' : 'a') + (k - Key.A))).ToString());
            var digits = new[] { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
            for (int i = 0; i < 10; i++)
                if (Hit(kb, digits[i])) Add("1234567890"[i].ToString());
            if (Hit(kb, Key.Period)) Add(".");
            if (Hit(kb, Key.Minus)) Add(upper ? "_" : "-");
            if (Hit(kb, Key.Space)) Add(" ");
            if (Hit(kb, Key.Backspace)) Erase();
        }
    }
}
