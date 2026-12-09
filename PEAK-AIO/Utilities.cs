using BepInEx.Logging;
using DearImGuiInjection.BepInEx;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using UnityEngine;
using Zorro.Core.Serizalization;

// Game actions triggered from the menu or hotkeys. Every action runs on the Unity main thread
// and reports its outcome through Status so the menu can show it.
public static class Utilities
{
    private static ManualLogSource Logger => ConfigManager.Logger;

    private static MethodInfo warpPlayerMethod;
    private static Vector3? positionBeforeLastWarp;

    public static bool HasPreviousPosition => positionBeforeLastWarp.HasValue;

    private static void OnMainThread(string what, Action action)
    {
        UnityMainThreadDispatcher.Enqueue(() =>
        {
            try { action(); }
            catch (Exception ex)
            {
                Status.Error($"{what} failed: {ex.Message}");
                Logger.LogError(ex);
            }
        });
    }

    private static Character RequireLocal(string what)
    {
        var local = Character.localCharacter;
        if (local == null)
            Status.Warning($"{what}: join a run first.");
        return local;
    }

    // WarpPlayerRPC is rejected unless the sender is the MasterClient. The local character
    // owns its own physics, so it can be warped locally (position syncs through Photon);
    // other characters can only be warped by the host.
    public static bool WarpCharacter(Character target, Vector3 position)
    {
        if (target == null)
            return false;

        Vector3 before = target.Center;

        if (PhotonNetwork.IsMasterClient)
        {
            target.photonView.RPC("WarpPlayerRPC", RpcTarget.All, new object[] { position, true });
        }
        else if (target.IsLocal)
        {
            if (warpPlayerMethod == null)
                warpPlayerMethod = typeof(Character).GetMethod("WarpPlayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            if (warpPlayerMethod == null)
            {
                Status.Error("Teleport unavailable: Character.WarpPlayer not found in this game version.");
                return false;
            }

            warpPlayerMethod.Invoke(target, new object[] { position, true });
        }
        else
        {
            Status.Warning($"Only the host can move other players ({target.characterName}).");
            return false;
        }

        if (target.IsLocal)
            positionBeforeLastWarp = before;
        return true;
    }

    // ---------- Self ----------

    public static void TeleportToCoords(float x, float y, float z)
    {
        OnMainThread("Teleport", () =>
        {
            var local = RequireLocal("Teleport");
            if (local == null) return;
            if (local.data.dead)
            {
                Status.Warning("Teleport: you are dead. Revive first.");
                return;
            }

            if (WarpCharacter(local, new Vector3(x, y, z)))
                Status.Success($"Teleported to {x:F0}, {y:F0}, {z:F0}.");
        });
    }

    public static void ReturnToPreviousPosition()
    {
        OnMainThread("Go back", () =>
        {
            var local = RequireLocal("Go back");
            if (local == null) return;
            if (!positionBeforeLastWarp.HasValue)
            {
                Status.Warning("Go back: no teleport to undo yet.");
                return;
            }

            if (WarpCharacter(local, positionBeforeLastWarp.Value))
                Status.Success("Returned to your previous position.");
        });
    }

    public static void ReviveSelf()
    {
        OnMainThread("Revive", () =>
        {
            var local = RequireLocal("Revive");
            if (local == null) return;
            if (!local.data.dead)
            {
                Status.Info("Revive: you are already alive.");
                return;
            }
            Revive(local);
            Status.Success("Revived you.");
        });
    }

    // ---------- Inventory ----------

    public static void UpdateItems()
    {
        Globals.itemsState = Globals.LoadState.Loading;
        OnMainThread("Loading items", () =>
        {
            var items = new List<Item>();
            var names = new List<string>();
            var iconKeys = new List<int>();

            foreach (var obj in Resources.FindObjectsOfTypeAll(typeof(Item)))
            {
                var item = obj as Item;
                if (item != null && item.gameObject.scene.handle == 0 && string.IsNullOrEmpty(item.gameObject.scene.name))
                {
                    items.Add(item);
                    names.Add(item.GetName());
                    iconKeys.Add(IconAtlas.KeyFor(item));
                }
            }

            try { IconAtlas.CaptureIcons(items); }
            catch (Exception ex) { Logger.LogError("[Icons] Capture failed: " + ex); }

            Globals.items = items;
            Globals.itemIconKeys = iconKeys;
            Globals.itemNames = names;
            for (int i = 0; i < Globals.selectedItems.Length; i++) Globals.selectedItems[i] = -1;
            Globals.itemsState = Globals.LoadState.Loaded;
            Logger.LogInfo($"[Inventory] {items.Count} items available.");
        });
    }

    public static void AssignInventoryItem(int slot, int itemIndex)
    {
        OnMainThread("Give item", () =>
        {
            var player = Player.localPlayer;
            if (player == null || player.itemSlots == null || slot >= player.itemSlots.Length)
            {
                Status.Warning("Give item: join a run first.");
                return;
            }
            if (itemIndex < 0 || itemIndex >= Globals.items.Count)
            {
                Status.Warning("Give item: pick an item first.");
                return;
            }

            var instanceData = new ItemInstanceData(Guid.NewGuid());
            ItemInstanceDataHandler.AddInstanceData(instanceData);
            player.itemSlots[slot].SetItem(Globals.items[itemIndex], instanceData);

            byte[] syncData = IBinarySerializable.ToManagedArray<InventorySyncData>(
                new InventorySyncData(player.itemSlots, player.backpackSlot, player.tempFullSlot));
            player.photonView.RPC("SyncInventoryRPC", RpcTarget.Others, new object[] { syncData, true });

            Status.Success($"Slot {slot + 1}: {Globals.itemNames[itemIndex]}.");
        });
    }

    // percent: 0-100. Each data key has its own unit: ItemUses/PetterItemUses are counts,
    // Fuel is 0-100 and UseRemainingPercentage is 0-1.
    public static void RechargeInventorySlot(int slot, float percent)
    {
        OnMainThread("Refill", () =>
        {
            var player = Player.localPlayer;
            if (player == null || player.itemSlots == null || slot >= player.itemSlots.Length)
            {
                Status.Warning("Refill: join a run first.");
                return;
            }

            var itemSlot = player.itemSlots[slot];
            if (itemSlot?.prefab == null || itemSlot.data?.data == null)
            {
                Status.Warning($"Refill: slot {slot + 1} is empty.");
                return;
            }

            float fraction = Mathf.Clamp01(percent / 100f);
            bool changed = false;

            foreach (var kvp in itemSlot.data.data)
            {
                switch (kvp.Key)
                {
                    case DataEntryKey.ItemUses when kvp.Value is OptionableIntItemData uses && itemSlot.prefab.totalUses > 0:
                        uses.Value = Mathf.RoundToInt(itemSlot.prefab.totalUses * fraction);
                        changed = true;
                        break;
                    case DataEntryKey.PetterItemUses when kvp.Value is IntItemData ammo:
                        var shooter = itemSlot.prefab.GetComponent<RopeShooter>();
                        int max = shooter != null ? shooter.startAmmo : 1;
                        ammo.Value = Mathf.RoundToInt(max * fraction);
                        changed = true;
                        break;
                    case DataEntryKey.Fuel when kvp.Value is FloatItemData fuel:
                        fuel.Value = 100f * fraction;
                        changed = true;
                        break;
                    case DataEntryKey.UseRemainingPercentage when kvp.Value is FloatItemData remaining:
                        remaining.Value = fraction;
                        changed = true;
                        break;
                }
            }

            if (changed)
                Status.Success($"Slot {slot + 1} ({itemSlot.prefab.GetName()}) refilled to {percent:F0}%.");
            else
                Status.Warning($"Refill: {itemSlot.prefab.GetName()} has no uses or fuel to refill.");
        });
    }

    // ---------- Lobby ----------

    private static void Revive(Character c)
    {
        Vector3 at = c.Ghost != null ? c.Ghost.transform.position : c.Head;
        c.photonView.RPC("RPCA_ReviveAtPosition", RpcTarget.All, new object[] { at + new Vector3(0f, 4f, 0f), false, -1 });
    }

    public static void RevivePlayer(Character target)
    {
        OnMainThread("Revive", () =>
        {
            if (target == null) { Status.Warning("Revive: pick a player first."); return; }
            if (!target.data.dead) { Status.Info($"{target.characterName} is already alive."); return; }
            Revive(target);
            Status.Success($"Revived {target.characterName}.");
        });
    }

    public static void ReviveAllPlayers()
    {
        OnMainThread("Revive all", () =>
        {
            int count = 0;
            foreach (var c in Character.AllCharacters)
            {
                if (c == null || !c.data.dead) continue;
                Revive(c);
                count++;
            }
            Status.Success(count == 0 ? "Nobody is dead." : $"Revived {count} player(s).");
        });
    }

    public static void KillPlayer(Character target)
    {
        OnMainThread("Kill", () =>
        {
            if (target == null) { Status.Warning("Kill: pick a player first."); return; }
            if (!target.IsLocal && !PhotonNetwork.IsMasterClient) { Status.Warning("Only the host can kill other players."); return; }
            target.photonView.RPC("RPCA_Die", RpcTarget.All);
            Status.Success($"Killed {target.characterName}.");
        });
    }

    public static void KillAllPlayers(bool excludeSelf)
    {
        OnMainThread("Kill all", () =>
        {
            if (!PhotonNetwork.IsMasterClient) { Status.Warning("Only the host can kill other players."); return; }
            int count = 0;
            foreach (var c in Character.AllCharacters)
            {
                if (c == null || c.data.dead || (excludeSelf && c.IsLocal)) continue;
                c.photonView.RPC("RPCA_Die", RpcTarget.All);
                count++;
            }
            Status.Success($"Killed {count} player(s){(excludeSelf ? ", you were spared" : "")}.");
        });
    }

    public static void WarpToPlayer(Character target)
    {
        OnMainThread("Warp", () =>
        {
            var local = RequireLocal("Warp");
            if (local == null) return;
            if (target == null) { Status.Warning("Warp: pick a player first."); return; }
            if (WarpCharacter(local, target.Head + new Vector3(0f, 4f, 0f)))
                Status.Success($"Warped to {target.characterName}.");
        });
    }

    public static void BringPlayer(Character target)
    {
        OnMainThread("Bring", () =>
        {
            var local = RequireLocal("Bring");
            if (local == null) return;
            if (target == null) { Status.Warning("Bring: pick a player first."); return; }
            if (WarpCharacter(target, local.Head + new Vector3(0f, 4f, 0f)))
                Status.Success($"Brought {target.characterName} to you.");
        });
    }

    public static void BringAllPlayers()
    {
        OnMainThread("Bring all", () =>
        {
            var local = RequireLocal("Bring all");
            if (local == null) return;
            if (!PhotonNetwork.IsMasterClient) { Status.Warning("Only the host can move other players."); return; }

            Vector3 at = local.Head + new Vector3(0f, 4f, 0f);
            int count = 0;
            foreach (var c in Character.AllCharacters)
            {
                if (c == null || c.IsLocal) continue;
                if (WarpCharacter(c, at)) count++;
            }
            Status.Success($"Brought {count} player(s) to you.");
        });
    }

    public static void SpawnScoutmasterFor(Character target)
    {
        OnMainThread("Scoutmaster", async () =>
        {
            if (!PhotonNetwork.IsMasterClient) { Status.Warning("Only the host can spawn the Scoutmaster."); return; }
            if (target == null) { Status.Warning("Scoutmaster: pick a player first."); return; }

            Vector3 origin = target.transform.position + new Vector3(UnityEngine.Random.Range(-10f, 10f), 25f, UnityEngine.Random.Range(-10f, 10f));
            if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 100f, ~0))
            {
                Status.Warning("Scoutmaster: no ground near that player.");
                return;
            }

            GameObject scoutObj = PhotonNetwork.InstantiateRoomObject("Character_Scoutmaster", hit.point + Vector3.up, Quaternion.identity, 0, null);
            var character = scoutObj.GetComponent<Character>();
            if (character != null)
                character.data.spawnPoint = character.transform;

            await Task.Delay(100);

            try
            {
                var scoutmaster = scoutObj.GetComponent<Scoutmaster>();
                var setTarget = typeof(Scoutmaster).GetMethod("SetCurrentTarget", BindingFlags.Instance | BindingFlags.NonPublic);
                if (scoutmaster != null && setTarget != null)
                {
                    setTarget.Invoke(scoutmaster, new object[] { target, 15f });
                    Status.Success($"Scoutmaster is after {target.characterName}.");
                }
                else
                {
                    Status.Warning("Scoutmaster spawned, but its target could not be set.");
                }
            }
            catch (Exception ex)
            {
                Status.Error("Scoutmaster target failed: " + ex.Message);
            }
        });
    }

    // ---------- World ----------

    public static void OpenLuggage(Luggage luggage)
    {
        OnMainThread("Open luggage", () =>
        {
            if (luggage == null) { Status.Warning("Open: pick a luggage first."); return; }
            var view = luggage.GetComponent<PhotonView>();
            if (view == null) { Status.Error("Open: this luggage has no network view."); return; }
            view.RPC("OpenLuggageRPC", RpcTarget.All, new object[] { true });
            Status.Success($"Opened {luggage.displayName}.");
        });
    }

    public static void OpenAllNearbyLuggage()
    {
        OnMainThread("Open all luggage", () =>
        {
            int opened = 0;
            foreach (var info in WorldState.NearbyLuggage)
            {
                if (info.Luggage == null) continue;
                var view = info.Luggage.GetComponent<PhotonView>();
                if (view == null) continue;
                view.RPC("OpenLuggageRPC", RpcTarget.All, new object[] { true });
                opened++;
            }
            Status.Success(opened == 0 ? "No luggage within range." : $"Opened {opened} luggage.");
        });
    }

    public static void WarpToLuggage(Luggage luggage)
    {
        OnMainThread("Warp to luggage", () =>
        {
            var local = RequireLocal("Warp");
            if (local == null) return;
            if (luggage == null) { Status.Warning("Warp: pick a luggage first."); return; }
            if (WarpCharacter(local, luggage.Center() + new Vector3(0f, 1.5f, 0f)))
                Status.Success($"Warped to {luggage.displayName}.");
        });
    }
}
