using System;
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;

// The ImGui callback runs on the render thread, where most Unity APIs are not safe to call.
// This snapshot is rebuilt on the main thread (EventComponent.Update) and only read by the UI.
public static class WorldState
{
    public sealed class PlayerInfo
    {
        public Character Character;
        public string Name;
        public bool IsLocal;
        public bool IsDead;
        public bool IsBot;
    }

    public sealed class LuggageInfo
    {
        public Luggage Luggage;
        public string Name;
        public float Distance;
        public Vector3 Center;
    }

    public const float LuggageRange = 300f;
    private const float RefreshInterval = 0.5f;

    public static volatile bool InRun;
    public static volatile bool IsHost;
    public static Vector3 LocalPosition;
    public static IReadOnlyList<PlayerInfo> Players = new List<PlayerInfo>();
    public static IReadOnlyList<LuggageInfo> NearbyLuggage = new List<LuggageInfo>();
    public static string[] SlotItemNames = new string[3];
    public static int[] SlotIconKeys = new int[3];

    private static float nextRefresh;

    public static void Tick(bool force = false)
    {
        if (!force && Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + RefreshInterval;

        try
        {
            IsHost = PhotonNetwork.IsMasterClient;

            var local = Character.localCharacter;
            InRun = local != null;
            if (local != null)
                LocalPosition = local.Center;

            var players = new List<PlayerInfo>();
            foreach (var c in Character.AllCharacters)
            {
                if (c == null) continue;
                players.Add(new PlayerInfo
                {
                    Character = c,
                    Name = c.characterName,
                    IsLocal = c.IsLocal,
                    IsDead = c.data != null && c.data.dead,
                    IsBot = c.isBot
                });
            }
            Players = players;

            var luggage = new List<LuggageInfo>();
            if (local != null)
            {
                foreach (var lug in Luggage.ALL_LUGGAGE)
                {
                    if (lug == null) continue;
                    Vector3 center = lug.Center();
                    float distance = Vector3.Distance(local.Head, center);
                    if (distance > LuggageRange) continue;
                    luggage.Add(new LuggageInfo
                    {
                        Luggage = lug,
                        Name = string.IsNullOrEmpty(lug.displayName) ? "Luggage" : lug.displayName,
                        Distance = distance,
                        Center = center
                    });
                }
                luggage.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            }
            NearbyLuggage = luggage;

            var slotNames = new string[3];
            var slotIcons = new int[3];
            var player = Player.localPlayer;
            if (player?.itemSlots != null)
            {
                for (int i = 0; i < slotNames.Length && i < player.itemSlots.Length; i++)
                {
                    var prefab = player.itemSlots[i]?.prefab;
                    slotNames[i] = prefab != null ? prefab.GetName() : null;
                    slotIcons[i] = prefab != null ? IconAtlas.KeyFor(prefab) : 0;
                }
            }
            SlotItemNames = slotNames;
            SlotIconKeys = slotIcons;
        }
        catch (Exception ex)
        {
            ConfigManager.Logger.LogError("[WorldState] Refresh failed: " + ex);
        }
    }
}
