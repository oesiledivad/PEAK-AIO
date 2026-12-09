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
    public static ConfigEntry<bool> CloseMenuEnabled;
    public static ConfigEntry<Key> CloseMenuKey;

    // Special capture targets besides the binding indexes.
    public const int CaptureMenuKey = 1000;
    public const int CaptureCloseKey = 1001;

    private static readonly System.Reflection.MethodInfo toggleCursor =
        HarmonyLib.AccessTools.Method(typeof(DearImGuiInjection.DearImGuiInjection), "ToggleCursor");
    public static readonly List<Binding> Bindings = new List<Binding>();

    // Index of the binding waiting for a key press, or -1. Written by the UI, consumed on the main thread.
    public static volatile int CapturingIndex = -1;

    public static void Bind(ConfigFile config)
    {
        MasterEnabled = config.Bind("Hotkeys", "Enabled", false, "Master switch for all mod hotkeys.");
        CloseMenuEnabled = config.Bind("Menu", "CloseWithKey", true, "Close the menu with CloseKey in addition to the menu key.");
        CloseMenuKey = config.Bind("Menu", "CloseKey", Key.Escape, "Extra key that closes the menu.");

        AddToggle(config, "Fly", "Fly Mode", ConfigManager.FlyMod);
        AddToggle(config, "InfiniteStamina", "Infinite Stamina", ConfigManager.InfiniteStamina);
        AddToggle(config, "FreezeAfflictions", "Freeze Afflictions", ConfigManager.LockStatus);
        AddToggle(config, "NoWeight", "No Weight", ConfigManager.NoWeight);
        AddToggle(config, "Speed", "Change Speed", ConfigManager.SpeedMod);
        AddToggle(config, "Jump", "Change Jump", ConfigManager.JumpMod);
        AddToggle(config, "NoFallDamage", "No Fall Damage", ConfigManager.NoFallDmg);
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

        if (IsMenuKey(key))
            return "the menu key";

        for (int i = 0; i < Bindings.Count; i++)
        {
            if (i != index && Bindings[i].Key.Value == key)
                return Bindings[i].Label;
        }
        return null;
    }

    public static bool IsMenuKey(Key key)
    {
        var menu = DearImGuiInjection.DearImGuiInjection.CursorVisibilityToggle?.Get();
        return menu != null && TryToVirtualKey(key, out var vk) && vk == menu.Value;
    }

    // InputSystem key -> Win32 virtual key used by DearImGuiInjection's toggle.
    public static bool TryToVirtualKey(Key key, out DearImGuiInjection.Windows.VirtualKey vk)
    {
        string name;
        switch (key)
        {
            case Key.PageUp: name = "Prior"; break;
            case Key.PageDown: name = "Next"; break;
            case Key.Enter: case Key.NumpadEnter: name = "Return"; break;
            case Key.Backspace: name = "Back"; break;
            case Key.LeftArrow: name = "Left"; break;
            case Key.RightArrow: name = "Right"; break;
            case Key.UpArrow: name = "Up"; break;
            case Key.DownArrow: name = "Down"; break;
            case Key.NumpadPlus: name = "Add"; break;
            case Key.NumpadMinus: name = "Subtract"; break;
            case Key.NumpadMultiply: name = "Multiply"; break;
            case Key.NumpadDivide: name = "Divide"; break;
            case Key.NumpadPeriod: name = "Decimal"; break;
            case Key.Backquote: name = "OEM3"; break;
            case Key.Minus: name = "OEMMinus"; break;
            case Key.Equals: name = "OEMPlus"; break;
            case Key.Comma: name = "OEMComma"; break;
            case Key.Period: name = "OEMPeriod"; break;
            default:
                name = key.ToString();
                if (name.StartsWith("Digit")) name = "N" + name.Substring(5);
                break;
        }

        try
        {
            vk = (DearImGuiInjection.Windows.VirtualKey)Enum.Parse(typeof(DearImGuiInjection.Windows.VirtualKey), name, true);
            return true;
        }
        catch
        {
            vk = default;
            return false;
        }
    }

    // Main thread, LateUpdate.
    public static void TickMenuClose()
    {
        if (!DearImGuiInjection.DearImGuiInjection.IsCursorVisible || CapturingIndex >= 0)
            return;
        if (CloseMenuEnabled == null || !CloseMenuEnabled.Value || CloseMenuKey.Value == Key.None)
            return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard[CloseMenuKey.Value].wasPressedThisFrame)
            toggleCursor?.Invoke(null, null);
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
        bool escapeAssignable = index == CaptureCloseKey;
        if (!escapeAssignable && keyboard.escapeKey.wasPressedThisFrame)
        {
            CapturingIndex = -1;
            Status.Info("Key assignment cancelled.");
            return;
        }

        foreach (KeyControl control in keyboard.allKeys)
        {
            if (control == null || !control.wasPressedThisFrame)
                continue;
            if (control.keyCode == Key.Escape && !escapeAssignable)
                continue;

            if (index == CaptureMenuKey)
            {
                CapturingIndex = -1;
                SetMenuKey(control.keyCode);
                return;
            }
            if (index == CaptureCloseKey)
            {
                CapturingIndex = -1;
                CloseMenuKey.Value = control.keyCode;
                if (IsMenuKey(control.keyCode))
                    Status.Warning($"Close key set to {KeyName(control.keyCode)}, which is also the menu key.");
                else
                    Status.Success($"Close key set to {KeyName(control.keyCode)}.");
                return;
            }
            if (index >= Bindings.Count)
            {
                CapturingIndex = -1;
                return;
            }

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

    private static void SetMenuKey(Key key)
    {
        var entry = DearImGuiInjection.DearImGuiInjection.CursorVisibilityToggle;
        if (entry == null)
        {
            Status.Error("Menu key: DearImGuiInjection is not ready.");
            return;
        }
        if (!TryToVirtualKey(key, out var vk))
        {
            Status.Warning($"{KeyName(key)} can't be used as the menu key. Try a letter, a number or an F key.");
            return;
        }
        entry.Set(vk);
        Status.Success($"Menu key set to {vk}.");
    }
}
