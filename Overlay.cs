using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace AncientDungeonAP
{
    // World-space text, because screen overlays don't show up in a VR headset.
    public class Overlay : MonoBehaviour
    {
        public Overlay(IntPtr ptr) : base(ptr) { }

        internal static readonly HashSet<int> Bought = new HashSet<int>();
        private readonly Dictionary<int, TextMeshPro> labels = new Dictionary<int, TextMeshPro>();
        private TextMeshPro popup;
        private float popupUntil, nextScan;

        private void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var view = cam.transform;

            if (Time.time >= popupUntil)
            {
                if (popup != null) popup.text = "";
                if (Plugin.Client.Popups.TryDequeue(out var message) && Settings.Popups)
                {
                    if (popup == null) { popup = Style.Text(0.8f, 1.6f, 0.6f); popup.richText = false; }
                    popup.text = message;
                    popupUntil = Time.time + 4f;
                }
            }
            if (popup != null)
            {
                popup.transform.position = view.position + view.forward * 1.5f - view.up * 0.25f;
                popup.transform.rotation = view.rotation;
                popup.alpha = Mathf.Clamp01((popupUntil - Time.time) * 2f);
            }

            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.25f;
            string text = Plugin.Client.NextShopText();
            var seen = new HashSet<int>();
            foreach (var stand in UnityEngine.Object.FindObjectsOfType<BuyItem>())
            {
                int id = stand.GetInstanceID();
                if (text == null || Bought.Contains(id)) continue;
                seen.Add(id);
                if (!labels.TryGetValue(id, out var label) || label == null) { labels[id] = label = Style.Text(0.6f, 1.6f, 0.6f); label.richText = false; }
                label.text = text;
                var at = stand.transform.position + Vector3.up * 0.45f;
                label.transform.position = at;
                label.transform.rotation = Quaternion.LookRotation(at - view.position);
            }
            foreach (var id in new List<int>(labels.Keys))
            {
                if (seen.Contains(id)) continue;
                if (labels[id] != null) UnityEngine.Object.Destroy(labels[id].gameObject);
                labels.Remove(id);
            }
        }
    }
}
