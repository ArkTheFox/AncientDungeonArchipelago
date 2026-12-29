using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using HarmonyLib;
using UnityEngine;

namespace AncientDungeonAP
{
    // Home base upgrade checks and Death Link.
    public partial class ApClient
    {
        readonly Dictionary<string, long> upgrades = new Dictionary<string, long>();
        bool yamlDeathLink;
        readonly Dictionary<long, string> weapons = new Dictionary<long, string>();
        readonly HashSet<string> ownedWeapons = new HashSet<string>();

        // Null when this weapon is not part of the randomizer, so the game decides.
        public bool? WeaponAllowed(string id)
        {
            lock (gate) return weapons.ContainsValue(id) ? ownedWeapons.Contains(id) : (bool?)null;
        }
        public string DeathLinkMode = "Auto";
        public Action<string> SaveDeathLinkMode;
        public volatile bool KillPending;

        public bool DeathLinkOn => DeathLinkMode == "On" || (DeathLinkMode == "Auto" && yamlDeathLink);

        public void ToggleDeathLink()
        {
            DeathLinkMode = DeathLinkOn ? "Off" : "On";
            SaveDeathLinkMode?.Invoke(DeathLinkMode);
            if (!DeathLinkOn) KillPending = false;
            if (ready) Task.Run(SendTags);
        }

        Task SendTags() => Send(new { cmd = "ConnectUpdate", tags = DeathLinkOn ? new[] { "DeathLink" } : new string[0] });

        void ReadExtras(JsonElement data)
        {
            lock (gate)
            {
                upgrades.Clear();
                weapons.Clear();
                ownedWeapons.Clear();
                if (data.TryGetProperty("weapons", out var list))
                    foreach (var w in list.EnumerateObject()) weapons[long.Parse(w.Name)] = w.Value.GetString();
                if (data.TryGetProperty("upgrades", out var map))
                    foreach (var u in map.EnumerateObject()) upgrades[u.Name] = u.Value.GetInt64();
                ReadProgress(data);
                yamlDeathLink = data.TryGetProperty("death_link", out var d) && d.GetBoolean();
            }
        }

        public void UpgradeBought(string shopName, string id)
        {
            lock (gate)
            {
                if (!upgrades.TryGetValue(shopName + "/" + id, out var location))
                {
                    var same = upgrades.Where(u => u.Key.EndsWith("/" + id)).Select(u => u.Value).ToArray();
                    if (same.Length != 1) { log($"No upgrade check for '{shopName}/{id}'."); return; }
                    location = same[0];
                }
                if (!done.Add(location)) return;
                Save();
            }
            if (ready) Task.Run(Flush);
        }

        public void Died()
        {
            if (!ready || !DeathLinkOn) return;
            var data = new Dictionary<string, object>
            {
                ["time"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0,
                ["source"] = slot,
                ["cause"] = slot + " died in the Ancient Dungeon"
            };
            Task.Run(() => Send(new { cmd = "Bounce", tags = new[] { "DeathLink" }, data }));
        }

        void ReadBounce(JsonElement p)
        {
            if (!DeathLinkOn || !p.TryGetProperty("tags", out var tags) || !tags.EnumerateArray().Any(t => t.GetString() == "DeathLink")) return;
            var source = p.GetProperty("data").GetProperty("source").GetString();
            if (source == slot) return;
            KillPending = true;
            Popups.Enqueue("Death Link from " + source);
        }
    }

    // Floors, bosses, marks, filler, traps and the goal.
    public partial class ApClient
    {
        readonly Dictionary<int, long> floors = new Dictionary<int, long>();
        readonly List<long> bosses = new List<long>(), arena = new List<long>();
        readonly Dictionary<long, string> marks = new Dictionary<long, string>(), consumableKinds = new Dictionary<long, string>();
        readonly HashSet<string> ownedMarks = new HashSet<string>();
        readonly List<string> consumables = new List<string>();
        string goal = "complete_runs";
        int goalCount = 1, wins, kills, used;

        string ExtraFile => Path.Combine(stateDir, $"ancient_dungeon_ap_{seed}_{slot}_progress.txt");

        void ReadProgress(JsonElement data)
        {
            floors.Clear(); bosses.Clear(); arena.Clear();
            if (data.TryGetProperty("arena", out var a))
                foreach (var p in a.EnumerateArray()) arena.Add(p.GetInt64()); marks.Clear(); consumableKinds.Clear(); ownedMarks.Clear(); consumables.Clear();
            if (data.TryGetProperty("floors", out var f))
                foreach (var p in f.EnumerateObject()) floors[int.Parse(p.Name)] = p.Value.GetInt64();
            if (data.TryGetProperty("bosses", out var b))
                foreach (var p in b.EnumerateArray()) bosses.Add(p.GetInt64());
            if (data.TryGetProperty("marks", out var m))
                foreach (var p in m.EnumerateObject()) marks[long.Parse(p.Name)] = p.Value.GetString();
            if (data.TryGetProperty("consumables", out var c))
                foreach (var p in c.EnumerateObject()) consumableKinds[long.Parse(p.Name)] = p.Value.GetString();
            if (data.TryGetProperty("goal", out var g)) goal = g.GetString();
            if (data.TryGetProperty("goal_count", out var n)) goalCount = n.GetInt32();
            wins = kills = used = 0;
            if (File.Exists(ExtraFile))
            {
                var v = File.ReadAllLines(ExtraFile).Select(int.Parse).ToArray();
                if (v.Length == 3) { wins = v[0]; kills = v[1]; used = v[2]; }
            }
        }

        void SaveExtras()
        {
            if (stateFile != null) File.WriteAllLines(ExtraFile, new[] { wins.ToString(), kills.ToString(), used.ToString() });
        }

        void CheckGoal()
        {
            if ((goal == "defeat_bosses" ? kills : wins) < goalCount) return;
            won = true;
            Save();
        }

        bool TakeExtra(long id, bool isNew)
        {
            if (marks.TryGetValue(id, out var mark))
            {
                if (ownedMarks.Add(mark) && isNew) Popups.Enqueue("Class mark unlocked: " + mark.Replace('_', ' '));
                return true;
            }
            if (!consumableKinds.TryGetValue(id, out var kind)) return false;
            consumables.Add(kind);
            return true;
        }

        public string[] LockedMarks()
        {
            lock (gate) return marks.Values.Where(m => !ownedMarks.Contains(m)).ToArray();
        }

        // The oldest filler or trap not yet used, or null. Each is used once per seed.
        public string TakeConsumable()
        {
            lock (gate)
            {
                if (!ready || used >= consumables.Count) return null;
                var kind = consumables[used++];
                SaveExtras();
                return kind;
            }
        }

        public void FloorCleared(int floor)
        {
            lock (gate)
            {
                if (!floors.TryGetValue(floor, out var location) || !done.Add(location)) return;
                Save();
                log($"Check: floor {floor} cleared");
            }
            if (ready) Task.Run(Flush);
        }

        // One check for every five Arena floors finished.
        public void ArenaFloorsDone(int finished)
        {
            lock (gate)
            {
                if (!ready) return;
                bool added = false;
                for (int i = 0; i < arena.Count && (i + 1) * 5 <= finished; i++)
                    if (done.Add(arena[i])) { added = true; log($"Check: Arena floor {(i + 1) * 5}"); }
                if (!added) return;
                Save();
            }
            Task.Run(Flush);
        }

        public void BossKilled()
        {
            lock (gate)
            {
                if (!ready) return;
                kills++;
                SaveExtras();
                var next = bosses.FindIndex(id => !done.Contains(id));
                if (next >= 0) { done.Add(bosses[next]); Save(); }
                CheckGoal();
                log($"Boss kill {kills}");
            }
            if (ready) Task.Run(Flush);
        }

        public string Tracker()
        {
            lock (gate)
            {
                if (!ready) return "Not connected.";
                string Count(string label, IEnumerable<long> ids) => $"{label}: {ids.Count(done.Contains)}/{ids.Count()}";
                var lines = new List<string> { Count("Chests", chests), Count("Shop purchases", shop) };
                if (upgrades.Count > 0) lines.Add(Count("Home upgrades", upgrades.Values));
                if (floors.Count > 0) lines.Add(Count("Floors", floors.Values));
                if (bosses.Count > 0) lines.Add(Count("Boss checks", bosses));
                if (arena.Count > 0) lines.Add(Count("Arena checks", arena));
                lines.Add("");
                foreach (var stat in new[] { "Luck", "Evade", "Primary Crit", "Secondary Crit" })
                    lines.Add($"{stat}: +{5 * received.Count(s => s == stat)}");
                if (weapons.Count > 0) lines.Add($"Weapons: {ownedWeapons.Count}/{weapons.Count}");
                if (marks.Count > 0) lines.Add($"Class marks: {ownedMarks.Count}/{marks.Count}");
                lines.Add("");
                lines.Add(goal == "defeat_bosses" ? $"Goal: bosses {kills}/{goalCount}" : $"Goal: runs {wins}/{goalCount}");
                return string.Join("\n", lines);
            }
        }
    }

    [HarmonyPatch(typeof(ItemInterpreter), "GetRandomPickup")]
    internal static class MarkPatch
    {
        static void Prefix(ref Il2CppStringArray blockedRelics)
        {
            var locked = Plugin.Client.LockedMarks();
            if (locked.Length == 0) return;
            var all = new HashSet<string>(locked);
            if (blockedRelics != null)
                foreach (var r in blockedRelics) all.Add(r);
            blockedRelics = new Il2CppStringArray(all.ToArray());
        }
    }

    [HarmonyPatch(typeof(BossRoom), "BossDeathEvent")]
    internal static class BossPatch
    {
        static void Postfix(BossRoom __instance)
        {
            Plugin.Write("Boss died.");
            if (Once.First("boss", __instance.GetInstanceID())) Plugin.Client.BossKilled();
        }
    }

    [HarmonyPatch(typeof(ProgressHandler.ProgressDiskRepresentation), "OnBuy")]
    internal static class UpgradePatch
    {
        static void Postfix(ProgressHandler.ProgressDiskRepresentation __instance)
        {
            Plugin.Write($"Upgrade bought: '{__instance.npcId}/{__instance.id}'");
            Plugin.Client.UpgradeBought(__instance.npcId, __instance.id);
        }
    }

    [HarmonyPatch(typeof(WeaponComboInterpreter.WeaponComboDiskRepresentation), "IsUnlocked")]
    internal static class WeaponPatch
    {
        static readonly HashSet<string> logged = new HashSet<string>();

        static void Postfix(WeaponComboInterpreter.WeaponComboDiskRepresentation __instance, ref bool __result)
        {
            var id = __instance.id;
            if (id == null) return;
            var allowed = Plugin.Client.WeaponAllowed(id.ToLowerInvariant().Replace("_", ""));
            if (logged.Add(id)) Plugin.Write($"Weapon set '{id}' allowed by Archipelago: {allowed?.ToString() ?? "not managed"}");
            if (allowed != null) __result = allowed.Value;
        }
    }

    [HarmonyPatch(typeof(PlayerLiving), "OnDeathNetwork")]
    internal static class DeathPatch
    {
        // Deaths caused by the link are not sent back out.
        internal static float IgnoreUntil;

        static void Postfix(PlayerLiving __instance)
        {
            if (!__instance.HasStateAuthority || Time.unscaledTime < IgnoreUntil) return;
            Plugin.Write("Player died.");
            Plugin.Client.Died();
        }
    }
}
