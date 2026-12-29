using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace AncientDungeonAP
{
    public partial class ApClient
    {
        internal readonly ConcurrentQueue<string> Popups = new ConcurrentQueue<string>();
        private int me;
        private readonly Dictionary<int, string> players = new Dictionary<int, string>();
        private readonly Dictionary<int, string> games = new Dictionary<int, string>();
        private readonly Dictionary<string, string> itemNames = new Dictionary<string, string>();
        private readonly Dictionary<long, (long item, int player)> scouted = new Dictionary<long, (long item, int player)>();

        private async Task RequestNames(JsonElement p)
        {
            long[] ids;
            string[] wanted;
            lock (gate)
            {
                me = p.GetProperty("slot").GetInt32();
                players.Clear();
                games.Clear();
                scouted.Clear();
                foreach (var x in p.GetProperty("players").EnumerateArray())
                    players[x.GetProperty("slot").GetInt32()] = x.GetProperty("alias").GetString();
                foreach (var x in p.GetProperty("slot_info").EnumerateObject())
                    games[int.Parse(x.Name)] = x.Value.GetProperty("game").GetString();
                ids = shop.ToArray();
                wanted = games.Values.Distinct().ToArray();
            }
            await Send(new { cmd = "GetDataPackage", games = wanted });
            await Send(new { cmd = "LocationScouts", locations = ids, create_as_hint = 0 });
        }

        private void ReadNames(JsonElement p)
        {
            lock (gate)
                foreach (var g in p.GetProperty("data").GetProperty("games").EnumerateObject())
                    foreach (var i in g.Value.GetProperty("item_name_to_id").EnumerateObject())
                        itemNames[g.Name + ":" + i.Value.GetInt64()] = i.Name;
        }

        private void ReadScouts(JsonElement p)
        {
            lock (gate)
                foreach (var x in p.GetProperty("locations").EnumerateArray())
                    scouted[x.GetProperty("location").GetInt64()] =
                        (x.GetProperty("item").GetInt64(), x.GetProperty("player").GetInt32());
        }

        private void ReadSend(JsonElement p)
        {
            if (!p.TryGetProperty("type", out var type) || type.GetString() != "ItemSend") return;
            var item = p.GetProperty("item");
            int to = p.GetProperty("receiving").GetInt32();
            lock (gate)
            {
                // In an ItemSend, item.player is the finder and "receiving" is who gets it.
                if (item.GetProperty("player").GetInt32() != me || to == me) return;
                var line = ItemName(to, item.GetProperty("item").GetInt64()) + " to " + PlayerName(to);
                Popups.Enqueue("Sent " + line);
                sentLog.Add(line);
            }
        }

        private string ItemName(int player, long id) =>
            games.TryGetValue(player, out var g) && itemNames.TryGetValue(g + ":" + id, out var n) ? n : "item " + id;

        private string PlayerName(int slotNumber) =>
            players.TryGetValue(slotNumber, out var n) ? n : "player " + slotNumber;

        internal volatile string Status = "Not connected";
        internal volatile string Problem = "";
        private volatile bool forced, pending;
        internal bool Connected => ready && !pending;
        internal bool Pending => pending;

        internal void ReadCurrent(string[] into)
        {
            string address = url.Contains("://") ? url.Substring(url.IndexOf("://") + 3) : url;
            int colon = address.LastIndexOf(':');
            into[0] = slot;
            into[1] = colon < 0 ? address : address.Substring(0, colon);
            into[2] = colon < 0 ? "38281" : address.Substring(colon + 1);
            into[3] = password;
        }

        // The existing watcher notices this file within a few seconds and reconnects.
        internal void SaveLink(string address, string name, string pass)
        {
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LinkFile));
                System.IO.File.WriteAllLines(LinkFile, new[] { address, name, pass });
                log("Connect pressed: " + address + " as " + name);
                Status = "Connecting to " + address + " as " + name;
                Problem = "";
                // Reconnect even when nothing changed, e.g. after a refusal.
                pending = true;
            }
            catch (System.Exception e) { log("Could not save connection: " + e.Message); Problem = "Could not save: " + e.Message; }
        }

        // Shop checks are handed out in order, so every stand sells the same next one.
        internal string NextShopText()
        {
            lock (gate)
            {
                foreach (long id in shop)
                {
                    if (done.Contains(id)) continue;
                    if (!scouted.TryGetValue(id, out var s)) return null;
                    string who = s.player == me ? "you" : PlayerName(s.player);
                    return "Buying also sends:\n" + ItemName(s.player, s.item) + "\nfor " + who;
                }
                return null;
            }
        }
    }
}
