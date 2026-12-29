using System;
using UnityEngine;

namespace AncientDungeonAP
{
    // Adds the received +5 boosts to the local player, the way relics add stats.
    public class Booster : MonoBehaviour
    {
        float next;
        int lastWave = -1;
        DUNGEON_FLOOR lastFloor = DUNGEON_FLOOR.HOME_BASE;

        public Booster(IntPtr pointer) : base(pointer) { }

        void Update()
        {
            if (Time.unscaledTime < next || Plugin.Client == null) return;
            next = Time.unscaledTime + 2f;
            var game = GameHandler.INSTANCE;
            var floor = game == null ? DUNGEON_FLOOR.NONE : game.currentFloor;
            bool inDungeon = floor >= DUNGEON_FLOOR.DUNGEON_APPROACH && floor <= DUNGEON_FLOOR.THE_CRADLE;
            bool inArena = floor == DUNGEON_FLOOR.ARENA;
            if (floor != DUNGEON_FLOOR.NONE && floor != lastFloor)
            {
                // Moving on to another floor clears the last one; going home or dying does not.
                bool left = lastFloor >= DUNGEON_FLOOR.DUNGEON_APPROACH && lastFloor <= DUNGEON_FLOOR.THE_CRADLE;
                if (left && (inDungeon || floor == DUNGEON_FLOOR.WON_RUN_AREA)) Plugin.Client.FloorCleared((int)lastFloor);
                lastFloor = floor;
            }
            var arena = floor == DUNGEON_FLOOR.ARENA ? ArenaManager.INSTANCE : null;
            if (arena != null)
            {
                try
                {
                    int wave = arena.networkedCurrentWave;
                    if (wave != lastWave) Plugin.Write($"Arena floor counter: {wave}");
                    lastWave = wave;
                    // The floor being played is not finished yet.
                    Plugin.Client.ArenaFloorsDone(wave - 1);
                }
                catch (Exception e) { Plugin.Write("Arena check failed: " + e.Message); }
            }
            else lastWave = -1;
            var boosts = Plugin.Client.Boosts();
            bool kill = Plugin.Client.KillPending;
            if (boosts.Length == 0 && !kill && !inDungeon && !inArena && Plugin.Client.KeysOwed == 0) return;
            try
            {
                foreach (var player in UnityEngine.Object.FindObjectsOfType<PlayerLiving>())
                {
                    if (!player.HasStateAuthority) continue;
                    if (kill)
                    {
                        Plugin.Client.KillPending = false;
                        DeathPatch.IgnoreUntil = Time.unscaledTime + 15f;
                        player.DamagePlayer(short.MaxValue, false);
                    }
                    var extra = (inDungeon || inArena) && !kill ? Plugin.Client.TakeConsumable() : null;
                    if (extra == "coins") player.CurrentCash += 50;
                    else if (extra == "heal") player.Heal((short)2);
                    else if (!Settings.Traps) extra = null;
                    else if (extra == "thief") player.CurrentCash = Math.Max(0, player.CurrentCash - 30);
                    else if (extra == "damage") player.DamagePlayer((short)1, false);
                    if (extra != null) Plugin.Client.Popups.Enqueue(
                        extra == "coins" ? "Coin Bag: +50 coins" : extra == "heal" ? "Healing received"
                        : extra == "thief" ? "Thief Trap!" : "Damage Trap!");
                    if (Plugin.Client.KeysOwed > 0)
                    {
                        player.CurrentKeys = Math.Max(0, player.CurrentKeys - Plugin.Client.KeysOwed);
                        Plugin.Client.KeysOwed = 0;
                    }
                    for (int i = 0; i < boosts.Length; i++)
                    {
                        if (boosts[i] == "Luck") Add(player.Luck, i);
                        else if (boosts[i] == "Evade") Add(player.EvasionChance, i);
                        else if (boosts[i] == "Primary Crit") Add(player.PrimaryCritChance, i);
                        else if (boosts[i] == "Secondary Crit") Add(player.SecondaryCritChance, i);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Write("Boost failed: " + e.Message);
                next += 10f;
            }
        }

        static void Add(PlayerLiving.PlayerStat stat, int number)
        {
            // RegisterAddend stacks under the same id, so each boost gets its own id and is added once.
            var id = "ap_boost_" + number;
            if (stat == null || stat.statAddends.ContainsKey(id)) return;
            stat.RegisterAddend(id, 0.05f, false);
            Plugin.Write("Applied " + id);
        }
    }
}
