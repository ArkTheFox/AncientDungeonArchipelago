using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AncientDungeonAP
{
	[BepInPlugin("ancientdungeon.archipelago", "Ancient Dungeon Archipelago", "0.14.0")]
	public class Plugin : BasePlugin
	{
		internal static ApClient Client;

		internal static Action<string> Write;

		public override void Load()
		{
			Write = (string m) =>
			{
				((BasePlugin)this).Log.LogInfo((object)m);
			};
			string value = ((BasePlugin)this).Config.Bind<string>("Archipelago", "Server", "localhost:38281", "Address and port of the room").Value;
			string value2 = ((BasePlugin)this).Config.Bind<string>("Archipelago", "Slot", "Player1", "Your player name from the yaml").Value;
			string value3 = ((BasePlugin)this).Config.Bind<string>("Archipelago", "Password", "", "Room password, if any").Value;
			Client = new ApClient(value, value2, value3, Paths.ConfigPath, Write);
			var coins = ((BasePlugin)this).Config.Bind<int>("Coins", "Multiplier", 3, "Every coin pickup is worth this many times more");
			var showPopups = ((BasePlugin)this).Config.Bind<bool>("Menu", "Popups", true, "Show in-game pop-up messages");
			var trapsOn = ((BasePlugin)this).Config.Bind<bool>("Menu", "Traps", true, "Apply received traps");
			CoinPatch.Multiplier = coins.Value;
			Settings.Popups = showPopups.Value;
			Settings.Traps = trapsOn.Value;
			Settings.Save = () => { coins.Value = CoinPatch.Multiplier; showPopups.Value = Settings.Popups; trapsOn.Value = Settings.Traps; };
			var deathLink = ((BasePlugin)this).Config.Bind<string>("DeathLink", "Mode", "Auto", "Auto (use the yaml), On or Off");
			Client.DeathLinkMode = deathLink.Value;
			Client.SaveDeathLinkMode = mode => deathLink.Value = mode;
			Harmony val = new Harmony("ancientdungeon.archipelago");
			Type[] array = new Type[11]
			{
								typeof(ChestPatch),
				typeof(ChestLootPatch),
				typeof(ShopPatch),
				typeof(ShopRpcPatch),
				typeof(WinPatch),
				typeof(CoinPatch),
				typeof(UpgradePatch),
				typeof(DeathPatch),
				typeof(WeaponPatch),
				typeof(MarkPatch),
				typeof(BossPatch)
			};
			foreach (Type type in array)
			{
				try
				{
					val.PatchAll(type);
					Write("Hooked " + type.Name);
				}
				catch (Exception ex)
				{
					Write("FAILED to hook " + type.Name + ": " + ex);
				}
			}
			AddComponent<Overlay>();
			AddComponent<Menu>();
			AddComponent<Booster>();
			AddComponent<WristUI>();
			Client.Start();
		}
	}
	[HarmonyPatch(typeof(Chest), "SpawnLoot")]
	internal static class ChestPatch
	{
		private static void Postfix(Chest __instance)
		{
			Opened(__instance, "SpawnLoot");
		}

		internal static void Opened(Chest chest, string route)
		{
			Plugin.Write($"Chest event via {route}, table '{chest.dropTable}'");
			if (Once.First("chest", ((Object)chest).GetInstanceID()))
			{
				Plugin.Client.ChestOpened();
			}
		}
	}
	[HarmonyPatch(typeof(Chest), "LetOut")]
	internal static class ChestLootPatch
	{
		private static void Postfix(Chest __instance)
		{
			ChestPatch.Opened(__instance, "LetOut");
		}
	}
	[HarmonyPatch(typeof(BuyItem), "MarkBought")]
	internal static class ShopPatch
	{
		internal static void Postfix(BuyItem __instance)
		{
			if (Once.First("shop", ((Object)__instance).GetInstanceID()))
			{
				Plugin.Write("Shop purchase from table '" + __instance.dropTable + "'");
				Overlay.Bought.Add(((Object)__instance).GetInstanceID());
				Plugin.Client.ShopBought();
			}
		}
	}
	[HarmonyPatch(typeof(BuyItem), "RpcOnBuyItem")]
	internal static class ShopRpcPatch
	{
		private static void Postfix(BuyItem __instance)
		{
			ShopPatch.Postfix(__instance);
		}
	}
	[HarmonyPatch(typeof(Coin), "HandleObjectCollect")]
	internal static class CoinPatch
	{
		internal static int Multiplier = 3;

		private static void Prefix(string type, ref int amount)
		{
			if (type != null && type.ToLowerInvariant().Contains("key")) return;
			int before = amount;
			amount *= Math.Max(1, Multiplier);
			Plugin.Write($"Coin pickup type='{type}' {before} -> {amount}");
		}
	}
	[HarmonyPatch(typeof(GameOverUI), "IncreaseStatistics")]
	internal static class WinPatch
	{
		private static void Postfix(bool isWonRun)
		{
			if (isWonRun)
			{
				Plugin.Client.RunWon();
			}
		}
	}
	internal static class Once
	{
		private static readonly Dictionary<string, DateTime> seen = new Dictionary<string, DateTime>();

		internal static bool First(string kind, int instance)
		{
			string key = kind + instance;
			if (seen.TryGetValue(key, out var value) && (DateTime.UtcNow - value).TotalSeconds < 10.0)
			{
				return false;
			}
			seen[key] = DateTime.UtcNow;
			return true;
		}
	}
	public partial class ApClient
	{
		private string url;

		private string slot;

		private string password;

		private readonly string stateDir;

		private readonly Action<string> log;

		private readonly object gate = new object();

		private readonly SemaphoreSlim sending = new SemaphoreSlim(1, 1);

		private readonly List<long> chests = new List<long>();

		private readonly List<long> shop = new List<long>();

		private readonly Dictionary<long, string> boosts = new Dictionary<long, string>();

		private readonly List<string> received = new List<string>();

		private readonly HashSet<long> done = new HashSet<long>();

		private bool won;

		private ClientWebSocket ws;

		private string seed = "";

		private string stateFile;

		private volatile bool ready;

		private static string LinkFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AncientDungeonAP", "connection.txt");

		public ApClient(string url, string slot, string password, string stateDir, Action<string> log)
		{
			this.url = url;
			this.slot = slot;
			this.password = password;
			this.stateDir = stateDir;
			this.log = log;
		}

		public void Start()
		{
			Task.Run((Func<Task?>)Loop);
		}

		public void ChestOpened()
		{
			Next(chests, "chest");
		}

		public void ShopBought()
		{
			Next(shop, "shop purchase");
		}

		public void RunWon()
		{
			lock (gate)
			{
				wins++;
				SaveExtras();
				CheckGoal();
			}
			if (ready)
			{
				Task.Run((Func<Task?>)Flush);
			}
		}

		// Stat names of every boost received so far, in server order.
		public string[] Boosts()
		{
			lock (gate) return received.ToArray();
		}

		private void Next(List<long> list, string what)
		{
			lock (gate)
			{
				int num = list.FindIndex((long id) => !done.Contains(id));
				if (num < 0)
				{
					log((list.Count == 0) ? ("Not connected yet, " + what + " not counted.") : ("All " + what + " checks done."));
					return;
				}
				done.Add(list[num]);
				Save();
				log($"Check: {what} {num + 1}/{list.Count}");
			}
			if (ready)
			{
				Task.Run((Func<Task?>)Flush);
			}
		}

		private async Task Loop()
		{
			Task.Run((Func<Task?>)Watch);
			while (true)
			{
				try
				{
					ReadLink();
					string address = (url.Contains("://") ? url : ((url.Contains("archipelago.gg") ? "wss://" : "ws://") + url));
					Status = "Connecting to " + address + " as " + slot;
					forced = false;
					ws = new ClientWebSocket();
					await ws.ConnectAsync(new Uri(address), CancellationToken.None);
					byte[] buffer = new byte[65536];
					while (ws.State == WebSocketState.Open)
					{
						MemoryStream message = new MemoryStream();
						WebSocketReceiveResult r;
						do
						{
							r = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
							message.Write(buffer, 0, r.Count);
						}
						while (!r.EndOfMessage);
						if (r.MessageType == WebSocketMessageType.Close)
						{
							break;
						}
						using JsonDocument doc = JsonDocument.Parse((ReadOnlyMemory<byte>)message.ToArray(), default(JsonDocumentOptions));
						foreach (JsonElement packet in doc.RootElement.EnumerateArray())
						{
							await Handle(packet);
						}
					}
					log("Disconnected.");
					if (!forced) Problem = "Disconnected by the server.";
				}
				catch (Exception ex)
				{
					Exception e = ex;
					log("Connection problem: " + e.Message);
					if (!forced) Problem = e.Message;
				}
				ready = false;
				await Task.Delay(5000);
			}
		}

		private bool ReadLink()
		{
			try
			{
				if (!File.Exists(LinkFile))
				{
					return false;
				}
				string[] array = File.ReadAllLines(LinkFile);
				if (array.Length < 2)
				{
					return false;
				}
				string text = ((array.Length > 2) ? array[2] : "");
				if (array[0] == url && array[1] == slot && text == password)
				{
					return false;
				}
				url = array[0];
				slot = array[1];
				password = text;
				log("Using room from the client: " + url + " as " + slot);
				return true;
			}
			catch (IOException)
			{
				return false;
			}
		}

		private async Task Watch()
		{
			while (true)
			{
				await Task.Delay(3000);
				bool again = pending;
				if (ReadLink() || again)
				{
					ready = false;
					lock (gate)
					{
						chests.Clear();
						shop.Clear();
						boosts.Clear();
						received.Clear();
						done.Clear();
						won = false;
						stateFile = null;
						scouted.Clear();
					}
					forced = true;
					Problem = "";
					ws?.Abort();
					pending = false;
				}
			}
		}

		private async Task Handle(JsonElement p)
		{
			switch (p.GetProperty("cmd").GetString())
			{
			case "RoomInfo":
				seed = p.GetProperty("seed_name").GetString();
				await Send(new
				{
					cmd = "Connect",
					game = "Ancient Dungeon",
					name = slot,
					password = password,
					uuid = "ancient-dungeon-ap",
					version = new Dictionary<string, object>
					{
						["major"] = 0,
						["minor"] = 6,
						["build"] = 4,
						["class"] = "Version"
					},
					items_handling = 7,
					tags = new string[0],
					slot_data = true
				});
				break;
			case "ConnectionRefused":
				log("Server refused the connection: " + p.GetProperty("errors"));
				Problem = "Server refused: " + p.GetProperty("errors");
				break;
			case "Connected":
			{
				JsonElement data = p.GetProperty("slot_data");
				lock (gate)
				{
					if (!data.TryGetProperty("boosts", out var map))
					{
						log("This seed was made with the old apworld. Generate a new one.");
						Problem = "Old apworld seed. Generate a new one.";
						break;
					}
					chests.Clear();
					shop.Clear();
					boosts.Clear();
					received.Clear();
					foreach (JsonElement c in data.GetProperty("chests").EnumerateArray())
					{
						chests.Add(c.GetInt64());
					}
					foreach (JsonElement c2 in data.GetProperty("shop").EnumerateArray())
					{
						shop.Add(c2.GetInt64());
					}
					foreach (JsonProperty r in map.EnumerateObject())
					{
						boosts[long.Parse(r.Name)] = r.Value.GetString();
					}
					Load();
					foreach (JsonElement c3 in p.GetProperty("checked_locations").EnumerateArray())
					{
						done.Add(c3.GetInt64());
					}
				}
				ReadExtras(data);
				ready = true;
				Problem = "";
				Status = "Connected as " + slot;
				await RequestNames(p);
				await SendTags();
				log($"Connected as {slot}. {chests.Count} chest and {shop.Count} shop checks.");
				await Flush();
				break;
			}
			case "Bounced":
				ReadBounce(p);
				break;
			case "DataPackage":
				ReadNames(p);
				ReadLocationNames(p);
				break;
			case "LocationInfo":
				ReadScouts(p);
				ReadLocationHint(p);
				break;
			case "PrintJSON":
				ReadSend(p);
				ReadHint(p);
				break;
			case "ReceivedItems":
				lock (gate)
				{
					// Index 0 is a full resend; anything else is new since we connected.
					var index = p.GetProperty("index").GetInt32();
					if (index == 0) { receivedLog.Clear(); received.Clear(); ownedWeapons.Clear(); ownedMarks.Clear(); consumables.Clear(); }
					foreach (JsonElement item in p.GetProperty("items").EnumerateArray())
					{
						if (weapons.TryGetValue(item.GetProperty("item").GetInt64(), out var weapon))
						{
							if (ownedWeapons.Add(weapon) && index > 0) Popups.Enqueue("Weapon unlocked: " + weapon);
							continue;
						}
						LogReceived(item.GetProperty("item").GetInt64());
						if (TakeExtra(item.GetProperty("item").GetInt64(), index > 0)) continue;
						if (!boosts.TryGetValue(item.GetProperty("item").GetInt64(), out var stat)) continue;
						received.Add(stat);
						if (index > 0) Popups.Enqueue("Got +5 " + stat);
					}
					log($"Boosts received: {received.Count}");
				}
				break;
			}
		}

		private async Task Flush()
		{
			long[] ids;
			bool goal;
			lock (gate)
			{
				ids = done.ToArray();
				goal = won;
			}
			try
			{
				if (ids.Length != 0)
				{
					await Send(new
					{
						cmd = "LocationChecks",
						locations = ids
					});
				}
				if (goal)
				{
					await Send(new
					{
						cmd = "StatusUpdate",
						status = 30
					});
					log("Goal sent.");
				}
			}
			catch (Exception ex)
			{
				log("Could not send, will retry on reconnect: " + ex.Message);
			}
		}

		private async Task Send(object packet)
		{
			byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new object[1] { packet }));
			await sending.WaitAsync();
			try
			{
				await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, endOfMessage: true, CancellationToken.None);
			}
			finally
			{
				sending.Release();
			}
		}

		private void Load()
		{
			string text = Path.Combine(stateDir, $"ancient_dungeon_ap_{seed}_{slot}_v2.txt");
			if (stateFile != text)
			{
				done.Clear();
				won = false;
			}
			stateFile = text;
			if (!File.Exists(text))
			{
				return;
			}
			string[] array = File.ReadAllLines(text);
			foreach (string text2 in array)
			{
				if (text2 == "won")
				{
					won = true;
				}
				else
				{
					done.Add(long.Parse(text2));
				}
			}
		}

		private void Save()
		{
			if (stateFile != null)
			{
				List<string> list = done.Select((long i) => i.ToString()).ToList();
				if (won)
				{
					list.Add("won");
				}
				File.WriteAllLines(stateFile, list);
			}
		}
	}
}

