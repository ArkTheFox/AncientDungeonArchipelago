using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using UnityEngine;

namespace AncientDungeonAP
{
    internal static class Settings
    {
        internal static bool Popups = true, Traps = true;
        internal static Action Save;
    }

    // Item log and hints bought with dungeon keys.
    public partial class ApClient
    {
        internal const int HintCost = 5;
        readonly List<string> sentLog = new List<string>(), receivedLog = new List<string>();
        readonly Dictionary<string, string> locationNames = new Dictionary<string, string>();
        long hintItem;
        DateTime hintUntil;
        internal volatile int KeysOwed;
        internal volatile string HintText = "";

        void LogReceived(long id) => receivedLog.Add(ItemName(me, id));

        public string ItemLog()
        {
            lock (gate)
            {
                string Last(List<string> list) =>
                    list.Count == 0 ? "nothing yet" : string.Join("\n", list.AsEnumerable().Reverse().Take(8));
                return "RECEIVED\n" + Last(receivedLog) + "\n\nSENT (this session)\n" + Last(sentLog);
            }
        }

        // Items you can look for (positive id), then upcoming checks to peek at (negative id = location).
        public List<(long id, string name)> Hintable()
        {
            lock (gate)
            {
                var ids = weapons.Where(w => !ownedWeapons.Contains(w.Value)).Select(w => w.Key)
                    .Concat(marks.Where(m => !ownedMarks.Contains(m.Value)).Select(m => m.Key))
                    .Concat(boosts.Keys)
                    .Concat(consumableKinds.Where(c => c.Value == "coins" || c.Value == "heal").Select(c => c.Key));
                var list = ids.Select(id => (id, "Find " + ItemName(me, id))).ToList();
                void Peek(IEnumerable<long> from, int count)
                {
                    foreach (var l in from.Where(l => !done.Contains(l)).Take(count))
                        list.Add((-l, "Peek " + LocationName(me, l)));
                }
                Peek(chests, 8);
                Peek(shop, 8);
                Peek(bosses, 3);
                Peek(arena, 10);
                Peek(floors.Values, 20);
                Peek(upgrades.Values, 80);
                return list;
            }
        }

        string LocationName(int owner, long id) =>
            games.TryGetValue(owner, out var g) && locationNames.TryGetValue(g + ":" + id, out var n)
                ? n.Replace('_', ' ') : "location " + id;

        public string Recent(int count)
        {
            lock (gate)
                return string.Join("\n", receivedLog.AsEnumerable().Reverse().Take(count).Select(x => "Got " + x.Replace('_', ' '))
                    .Concat(sentLog.AsEnumerable().Reverse().Take(count).Select(x => "Sent " + x.Replace('_', ' '))));
        }

        void ReadLocationHint(JsonElement p)
        {
            if (DateTime.UtcNow >= hintUntil || hintItem >= 0) return;
            foreach (var x in p.GetProperty("locations").EnumerateArray())
            {
                if (x.GetProperty("location").GetInt64() != -hintItem) continue;
                lock (gate)
                {
                    int to = x.GetProperty("player").GetInt32();
                    HintText = $"{LocationName(me, -hintItem)} holds {ItemName(to, x.GetProperty("item").GetInt64()).Replace('_', ' ')}"
                        + (to == me ? "" : " for " + PlayerName(to));
                    KeysOwed += HintCost;
                }
                hintUntil = DateTime.MinValue;
                return;
            }
        }

        public void AskHint(long id, string name)
        {
            if (!ready) { HintText = "Not connected."; return; }
            if (DateTime.UtcNow < hintUntil) { HintText = "Still waiting for the last hint."; return; }
            var player = UnityEngine.Object.FindObjectsOfType<PlayerLiving>().FirstOrDefault(p => p.HasStateAuthority);
            if (player == null || player.CurrentKeys - KeysOwed < HintCost) { HintText = $"You need {HintCost} keys."; return; }
            hintItem = id;
            hintUntil = DateTime.UtcNow.AddSeconds(10);
            HintText = "Asking about " + name + "...";
            if (id < 0) Task.Run(() => Send(new { cmd = "LocationScouts", locations = new[] { -id }, create_as_hint = 2 }));
            else
            {
                var item = name.Substring("Find ".Length);
                Task.Run(() => Send(new { cmd = "Say", text = "!hint " + item }));
            }
        }

        void ReadLocationNames(JsonElement p)
        {
            lock (gate)
                foreach (var g in p.GetProperty("data").GetProperty("games").EnumerateObject())
                    if (g.Value.TryGetProperty("location_name_to_id", out var map))
                        foreach (var l in map.EnumerateObject()) locationNames[g.Name + ":" + l.Value.GetInt64()] = l.Name;
        }

        // Keys are only taken once the server answers with a hint.
        void ReadHint(JsonElement p)
        {
            if (DateTime.UtcNow >= hintUntil || !p.TryGetProperty("type", out var type)) return;
            if (type.GetString() == "CommandResult")
            {
                HintText = string.Concat(p.GetProperty("data").EnumerateArray().Select(d => d.GetProperty("text").GetString()));
                return;
            }
            if (type.GetString() != "Hint" || p.GetProperty("receiving").GetInt32() != me) return;
            var item = p.GetProperty("item");
            if (item.GetProperty("item").GetInt64() != hintItem || p.GetProperty("found").GetBoolean()) return;
            lock (gate)
            {
                int finder = item.GetProperty("player").GetInt32();
                var key = (games.TryGetValue(finder, out var g) ? g : "") + ":" + item.GetProperty("location").GetInt64();
                var where = locationNames.TryGetValue(key, out var n) ? n.Replace('_', ' ') : "an unknown place";
                HintText = $"{ItemName(me, hintItem)} is at {where} ({PlayerName(finder)})";
                KeysOwed += HintCost;
            }
            hintUntil = DateTime.MinValue;
        }
    }
}
