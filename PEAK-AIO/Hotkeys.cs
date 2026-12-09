using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Optional keyboard shortcuts. Everything starts unassigned and the master switch starts off.
public static class Hotkeys
{
    public sealed class Binding
    {
        public string Label;
        public string Tooltip;
        public Action Execute;
        public ConfigEntry<Key> Key;
        public ConfigEntry<bool> Enabled;
    }

    public static ConfigEntry<bool> MasterEnabled;
    public static readonly List<Binding> Bindings = new List<Binding>();

    // Index of the binding waiting for a key press, or -1. Written by the UI, consumed on the main thread.
    public static volatile int CapturingIndex = -1;

    public static void Bind(ConfigFile config)
    {
        MasterEnabled = config.Bind("Hotkeys", "Enabled", false, "Master switch for all mod hotkeys.");

        AddToggle(config, "Fly", "Fly Mode", ConfigManager.FlyMod);
        AddToggle(config, "InfiniteStamina", "Infinite Stamina", ConfigManager.InfiniteStamina);
        AddToggle(config, "FreezeAfflictions", "Freeze Afflictions", ConfigManager.LockStatus);
        AddToggle(config, "NoWeight", "No Weight", ConfigManager.NoWeight);
        AddToggle(config, "Speed", "Change Speed", ConfigManager.SpeedMod);
        AddToggle(config, "Jump", "Change Jump", ConfigManager.JumpMod);
        AddToggle(config, "TeleportToPing", "Teleport to Ping", ConfigManager.TeleportToPing);
        Add(config, "ReviveSelf", "Revive Me", "Revives you where you are (or where your ghost is).", Utilities.ReviveSelf);
        Add(config, "GoBack", "Go Back", "Returns you to where you were before your last teleport.", Utilities.ReturnToPreviousPosition);
    }

    private static void AddToggle(ConfigFile config, string id, string label, ConfigEntry<bool> target)
    {
        Add(config, id, label, $"Turns {label} on or off.", () =>
        {
            target.Value = !target.Value;
            Status.Info($"{label}: {(target.Value ? "ON" : "OFF")}");
        });
    }

    private static void Add(ConfigFile config, string id, string label, string tooltip, Action execute)
    {
        Bindings.Add(new Binding
        {
            Label = label,
            Tooltip = tooltip,
            Execute = execute,
            Key = config.Bind("Hotkeys", id + " Key", Key.None, $"Key for: {label}."),
            Enabled = config.Bind("Hotkeys", id + " Enabled", true, $"Whether the {label} hotkey is active.")
        });
    }

    public static string KeyName(Key key) => key == Key.None ? "Not set" : key.ToString();

    // Returns what else already uses this binding's key, or null.
    public static string GetConflict(int index)
    {
        var b = Bindings[index];
        Key key = b.Key.Value;
        if (key == Key.None)
            return null;

        var menuKey = DearImGuiInjection.DearImGuiInjection.CursorVisibilityToggle?.Get();
        if (menuKey != null && string.Equals(menuKey.ToString(), key.ToString(), StringComparison.OrdinalIgnoreCase))
            return "the menu key";

        for (int i = 0; i < Bindings.Count; i++)
        {
            if (i != index && Bindings[i].Key.Value == key)
                return Bindings[i].Label;
        }
        return null;
    }

    // Main thread only.
    public static void Tick()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        int capturing = CapturingIndex;
        if (capturing >= 0)
        {
            Capture(keyboard, capturing);
            return;
        }

        if (MasterEnabled == null || !MasterEnabled.Value || DearImGuiInjection.DearImGuiInjection.IsCursorVisible)
            return;

        foreach (var b in Bindings)
        {
            Key key = b.Key.Value;
            if (key == Key.None || !b.Enabled.Value)
                continue;

            if (keyboard[key].wasPressedThisFrame)
            {
                try { b.Execute(); }
                catch (Exception ex) { Status.Error($"{b.Label} failed: {ex.Message}"); }
            }
        }
    }

    private static void Capture(Keyboard keyboard, int index)
    {
        if (index >= Bindings.Count)
        {
            CapturingIndex = -1;
            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            CapturingIndex = -1;
            Status.Info("Key assignment cancelled.");
            return;
        }

        foreach (KeyControl control in keyboard.allKeys)
        {
            if (control == null || !control.wasPressedThisFrame || control.keyCode == Key.Escape)
                continue;

            var b = Bindings[index];
            b.Key.Value = control.keyCode;
            CapturingIndex = -1;

            string conflict = GetConflict(index);
            if (conflict != null)
                Status.Warning($"{b.Label} set to {KeyName(control.keyCode)}, but {conflict} uses it too.");
            else
                Status.Success($"{b.Label} set to {KeyName(control.keyCode)}.");
            return;
        }
    }
}
