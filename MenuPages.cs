using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AncientDungeonAP
{
    public partial class Menu
    {
        private GameObject NewPage(RectTransform parent, string title)
        {
            var page = Box(parent, "ApPage", 0, 0, 800, 1100);
            page.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.07f, 0.1f, 1f);
            Label(page, title, 56, 0, 480, 760, 80).color = Accent;
            Stripe(page, 436);
            Click(page, "Back", 0, -500, 300, 70, 34, () => page.gameObject.SetActive(false));
            page.gameObject.SetActive(false);
            return page.gameObject;
        }

        private static readonly Color Accent = new Color(0.95f, 0.76f, 0.36f, 1f);

        private static void Stripe(Transform parent, float y)
        {
            Box(parent, "ApStripe", 0, y, 720, 4).gameObject.AddComponent<Image>().color = Accent;
        }

        private static void Open(GameObject page)
        {
            page.transform.SetAsLastSibling();
            page.SetActive(true);
        }

        private void BuildPages(RectTransform p)
        {
            var log = NewPage(p, "Item Log");
            var logText = Label(log.transform, "", 28, 0, 0, 740, 860);
            Click(p, "Log", 0, -510, 148, 60, 24, () => { logText.text = Plugin.Client.ItemLog(); Open(log); });

            var settings = NewPage(p, "Settings");
            TextMeshProUGUI coins = null, popups = null, traps = null;
            Action show = () =>
            {
                coins.text = "Coin multiplier: x" + CoinPatch.Multiplier;
                popups.text = "Pop-ups: " + (Settings.Popups ? "ON" : "OFF");
                traps.text = "Traps: " + (Settings.Traps ? "ON" : "OFF");
            };
            Action changed = () => { Settings.Save?.Invoke(); show(); };
            coins = Label(settings.transform, "", 38, 0, 260, 700, 70);
            Click(settings.transform, "Less", -170, 170, 300, 80, 36, () => { CoinPatch.Multiplier = Math.Max(1, CoinPatch.Multiplier - 1); changed(); });
            Click(settings.transform, "More", 170, 170, 300, 80, 36, () => { CoinPatch.Multiplier = Math.Min(10, CoinPatch.Multiplier + 1); changed(); });
            popups = Click(settings.transform, "", 0, 20, 640, 80, 36, () => { Settings.Popups = !Settings.Popups; changed(); });
            traps = Click(settings.transform, "", 0, -90, 640, 80, 36, () => { Settings.Traps = !Settings.Traps; changed(); });
            Click(p, "Settings", 310, -510, 148, 60, 24, () => { show(); Open(settings); });

            var hints = NewPage(p, "Hints (5 keys)");
            var result = Label(hints.transform, "", 24, 0, 405, 760, 70);
            var labels = new TextMeshProUGUI[20];
            var items = new List<(long id, string name)>();
            int page = 0;
            Action fill = () =>
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    int at = page * labels.Length + i;
                    labels[i].text = at < items.Count ? items[at].name : "";
                    labels[i].transform.parent.gameObject.SetActive(at < items.Count);
                }
            };
            for (int i = 0; i < labels.Length; i++)
            {
                int n = i;
                labels[i] = Click(hints.transform, "", i % 2 == 0 ? -190 : 190, 335 - i / 2 * 70, 370, 62, 20, () =>
                {
                    int at = page * labels.Length + n;
                    if (at < items.Count) Plugin.Client.AskHint(items[at].id, items[at].name);
                    result.text = Plugin.Client.HintText;
                });
            }
            Click(hints.transform, "< Prev", -250, -420, 200, 60, 28, () => { if (page > 0) page--; fill(); });
            Click(hints.transform, "Next >", 250, -420, 200, 60, 28, () => { if ((page + 1) * labels.Length < items.Count) page++; fill(); });
            hintResult = result;
            Click(p, "Hints", 155, -510, 148, 60, 24, () =>
            {
                items.Clear();
                items.AddRange(Plugin.Client.Hintable());
                page = 0;
                fill();
                result.text = Plugin.Client.HintText;
                Open(hints);
            });
        }

        private TextMeshProUGUI hintResult;
    }
}
