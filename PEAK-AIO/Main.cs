using BepInEx;
using BepInEx.Configuration;
using DearImGuiInjection.BepInEx;
using HarmonyLib;
using ImGuiNET;
using System;
using System.Collections.Generic;
using V2 = System.Numerics.Vector2;
using V4 = System.Numerics.Vector4;

[BepInDependency(DearImGuiInjection.Metadata.GUID)]
[BepInPlugin("com.onigremlin.peakaio", "PEAK AIO Mod", PeakMod.Version)]
public class PeakMod : BaseUnityPlugin
{
    public const string Version = "1.1.0";

    // Palette: scout-camp tones taken from PEAK (sand, paper, ink, pine, rope).
    // Pine is the single accent and always means "selected / on". Red only marks actions that kill.
    private static readonly V4 Paper = new V4(0.990f, 0.985f, 0.970f, 1f);   // input wells
    private static readonly V4 Canvas = new V4(0.953f, 0.941f, 0.902f, 1f);  // panels
    private static readonly V4 Sand = new V4(0.866f, 0.827f, 0.741f, 1f);    // window, buttons, headers
    private static readonly V4 SandHover = new V4(0.800f, 0.760f, 0.640f, 1f);
    private static readonly V4 SandActive = new V4(0.740f, 0.690f, 0.570f, 1f);
    private static readonly V4 Ink = new V4(0.180f, 0.180f, 0.180f, 1f);
    private static readonly V4 Muted = new V4(0.430f, 0.330f, 0.210f, 1f);   // 4.7:1 on Sand
    private static readonly V4 Rope = new V4(0.550f, 0.420f, 0.280f, 1f);    // borders, 4.3:1 on Canvas
    private static readonly V4 Pine = new V4(0.180f, 0.280f, 0.220f, 1f);
    private static readonly V4 PineHover = new V4(0.260f, 0.380f, 0.300f, 1f);
    private static readonly V4 Sage = new V4(0.600f, 0.740f, 0.620f, 1f);    // title bar, ink 6.5:1
    private static readonly V4 Danger = new V4(0.620f, 0.200f, 0.160f, 1f);  // canvas text 6.2:1
    private static readonly V4 DangerHover = new V4(0.520f, 0.150f, 0.120f, 1f);
    private static readonly V4 DangerActive = new V4(0.440f, 0.120f, 0.100f, 1f);
    private static readonly V4 Amber = new V4(0.500f, 0.330f, 0.050f, 1f);   // warnings, 5.8:1 on Canvas

    private static readonly string[] Tabs = { "PLAYER", "ITEMS", "LOBBY", "WORLD", "SETTINGS", "ABOUT" };

    private bool styleApplied;
    private bool resetWindowLayout;
    private int selectedTab;

    // Two-click confirmation for destructive buttons.
    private string pendingConfirmId;
    private double pendingConfirmUntil;

    private void Awake()
    {
        Logger.LogInfo("Mod Initialized");
        gameObject.AddComponent<EventComponent>();
    }

    private void OnEnable()
    {
        ConfigManager.Init(Config, Logger);
        DearImGuiInjection.DearImGuiInjection.Render += MyUI;

        var harmony = new Harmony("com.onigremlin.peakaio");
        harmony.PatchAll();
        IconAtlas.Patch(harmony);
        Logger.LogInfo("Harmony patches applied.");
    }

    private void OnDisable()
    {
        DearImGuiInjection.DearImGuiInjection.Render -= MyUI;
    }

    // ------------------------------------------------------------------ style

    private void ApplyCustomStyle()
    {
        var style = ImGui.GetStyle();
        var c = style.Colors;

        c[(int)ImGuiCol.Text] = Ink;
        c[(int)ImGuiCol.TextDisabled] = Muted;
        c[(int)ImGuiCol.WindowBg] = Sand;
        c[(int)ImGuiCol.ChildBg] = Canvas;
        c[(int)ImGuiCol.PopupBg] = Canvas;
        c[(int)ImGuiCol.Border] = Rope;
        c[(int)ImGuiCol.Separator] = Rope;

        c[(int)ImGuiCol.TitleBg] = Sage;
        c[(int)ImGuiCol.TitleBgActive] = Sage;
        c[(int)ImGuiCol.TitleBgCollapsed] = Sage;

        c[(int)ImGuiCol.FrameBg] = Paper;
        c[(int)ImGuiCol.FrameBgHovered] = new V4(0.930f, 0.910f, 0.850f, 1f);
        c[(int)ImGuiCol.FrameBgActive] = new V4(0.890f, 0.860f, 0.780f, 1f);

        c[(int)ImGuiCol.Button] = Sand;
        c[(int)ImGuiCol.ButtonHovered] = SandHover;
        c[(int)ImGuiCol.ButtonActive] = SandActive;

        c[(int)ImGuiCol.Header] = Sand;
        c[(int)ImGuiCol.HeaderHovered] = SandHover;
        c[(int)ImGuiCol.HeaderActive] = SandActive;

        c[(int)ImGuiCol.CheckMark] = Pine;
        c[(int)ImGuiCol.SliderGrab] = Pine;
        c[(int)ImGuiCol.SliderGrabActive] = PineHover;

        c[(int)ImGuiCol.ScrollbarBg] = Canvas;
        c[(int)ImGuiCol.ScrollbarGrab] = SandActive;
        c[(int)ImGuiCol.ScrollbarGrabHovered] = Rope;
        c[(int)ImGuiCol.ScrollbarGrabActive] = Pine;

        c[(int)ImGuiCol.ResizeGrip] = SandActive;
        c[(int)ImGuiCol.ResizeGripHovered] = Rope;
        c[(int)ImGuiCol.ResizeGripActive] = Pine;

        c[(int)ImGuiCol.TableHeaderBg] = Sand;
        c[(int)ImGuiCol.TableBorderStrong] = Rope;
        c[(int)ImGuiCol.TableBorderLight] = SandActive;
        c[(int)ImGuiCol.TableRowBg] = new V4(0, 0, 0, 0);
        c[(int)ImGuiCol.TableRowBgAlt] = new V4(0, 0, 0, 0.03f);

        c[(int)ImGuiCol.NavHighlight] = Pine;

        // One small radius family: 6 for the window, 4 for everything inside it.
        style.WindowRounding = 6f;
        style.ChildRounding = 4f;
        style.FrameRounding = 4f;
        style.PopupRounding = 4f;
        style.GrabRounding = 4f;
        style.FrameBorderSize = 1f;
        style.ChildBorderSize = 1f;
        style.WindowPadding = new V2(8, 8);
        style.FramePadding = new V2(6, 4);
        style.ItemSpacing = new V2(6, 6);
        style.CellPadding = new V2(6, 4);
    }

    // ------------------------------------------------------------------ helpers

    private static void Help(string text)
    {
        ImGui.SameLine();
        ImGui.TextDisabled("(?)");
        if (ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(380f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }

    private static void Hint(string text)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.TextWrapped(text);
        ImGui.PopStyleColor();
    }

    private static bool Header(string label) => ImGui.CollapsingHeader(label, ImGuiTreeNodeFlags.DefaultOpen);

    private static bool Toggle(ConfigEntry<bool> config, string label)
    {
        bool value = config.Value;
        if (!ImGui.Checkbox(label, ref value))
            return false;
        config.Value = value;
        return true;
    }

    private static void Slider(ConfigEntry<float> config, string id, float min, float max, string format)
    {
        float value = config.Value;
        ImGui.SetNextItemWidth(-1);
        if (ImGui.SliderFloat(id, ref value, min, max, format))
            config.Value = value;
    }

    // A disabled button that explains itself on hover.
    private static bool Button(string label, bool enabled = true, string disabledReason = null, float width = 0)
    {
        ImGui.BeginDisabled(!enabled);
        bool clicked = ImGui.Button(label, new V2(width, 0));
        ImGui.EndDisabled();
        if (!enabled && disabledReason != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(disabledReason);
        return clicked;
    }

    // Red button that needs a second click within 3 seconds.
    private bool DangerButton(string label, string id, bool enabled = true, string disabledReason = null)
    {
        double now = ImGui.GetTime();
        bool armed = pendingConfirmId == id && now < pendingConfirmUntil;

        ImGui.PushStyleColor(ImGuiCol.Button, Danger);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, DangerHover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, DangerActive);
        ImGui.PushStyleColor(ImGuiCol.Text, Canvas);
        bool clicked = Button((armed ? "Click again to confirm" : label) + "##" + id, enabled, disabledReason);
        ImGui.PopStyleColor(4);

        if (!clicked)
            return false;
        if (armed)
        {
            pendingConfirmId = null;
            return true;
        }
        pendingConfirmId = id;
        pendingConfirmUntil = now + 3.0;
        return false;
    }

    // Selected rows share the sidebar's look: pine background, light text.
    private static bool SelectableRow(string label, bool selected)
    {
        if (selected)
        {
            ImGui.PushStyleColor(ImGuiCol.Header, Pine);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, PineHover);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, Pine);
            ImGui.PushStyleColor(ImGuiCol.Text, Canvas);
        }
        bool clicked = ImGui.Selectable(label, selected);
        if (selected)
            ImGui.PopStyleColor(4);
        return clicked;
    }

    // List row with the item icon on the left. Falls back to text only when icons aren't available.
    private static bool ItemRow(string name, int index, int iconKey, bool selected)
    {
        if (!IconAtlas.TryGet(iconKey, out var uv0, out var uv1))
            return SelectableRow($"{name}##{index}", selected);

        const float icon = 22f;
        var pos = ImGui.GetCursorScreenPos();

        if (selected)
        {
            ImGui.PushStyleColor(ImGuiCol.Header, Pine);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, PineHover);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, Pine);
        }
        bool clicked = ImGui.Selectable($"##item{index}", selected, ImGuiSelectableFlags.None, new V2(0, icon));
        if (selected)
            ImGui.PopStyleColor(3);

        var draw = ImGui.GetWindowDrawList();
        draw.AddImage(ImGui.GetIO().Fonts.TexID, pos, pos + new V2(icon, icon), uv0, uv1);
        float textY = pos.Y + (icon - ImGui.GetTextLineHeight()) / 2f;
        draw.AddText(new V2(pos.X + icon + 6f, textY), ImGui.GetColorU32(selected ? Canvas : Ink), name);
        return clicked;
    }

    private static string MenuKeyName()
    {
        var key = DearImGuiInjection.DearImGuiInjection.CursorVisibilityToggle?.Get();
        return key?.ToString() ?? "Insert";
    }

    // ------------------------------------------------------------------ window

    private void MyUI()
    {
        try
        {
            if (!DearImGuiInjection.DearImGuiInjection.IsCursorVisible)
                return;

            if (!styleApplied)
            {
                ApplyCustomStyle();
                styleApplied = true;
            }

            // Keyboard navigation, except while a hotkey is being captured (Space/Enter would
            // otherwise press the focused button instead of being recorded).
            var io = ImGui.GetIO();
            if (Hotkeys.CapturingIndex >= 0)
                io.ConfigFlags &= ~ImGuiConfigFlags.NavEnableKeyboard;
            else
                io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;

            var cond = resetWindowLayout ? ImGuiCond.Always : ImGuiCond.FirstUseEver;
            resetWindowLayout = false;
            ImGui.SetNextWindowPos(new V2(20, 20), cond);
            ImGui.SetNextWindowSize(new V2(760, 540), cond);
            ImGui.SetNextWindowSizeConstraints(new V2(660, 440), new V2(4096, 4096));

            if (ImGui.Begin($"PEAK AIO {Version}##Main", ImGuiWindowFlags.NoCollapse))
            {
                float footerHeight = ImGui.GetTextLineHeightWithSpacing() * 2 + 6;

                DrawSidebar(footerHeight);
                ImGui.SameLine();

                ImGui.BeginChild("MainArea", new V2(0, -footerHeight), false);
                switch (selectedTab)
                {
                    case 0: DrawPlayerTab(); break;
                    case 1: DrawItemsTab(); break;
                    case 2: DrawLobbyTab(); break;
                    case 3: DrawWorldTab(); break;
                    case 4: DrawSettingsTab(); break;
                    case 5: DrawAboutTab(); break;
                }
                ImGui.EndChild();

                DrawFooter();
            }
            ImGui.End();
        }
        catch (Exception ex)
        {
            ConfigManager.Logger.LogError("[UI ERROR] Exception in MyUI: " + ex);
        }
    }

    private void DrawSidebar(float footerHeight)
    {
        ImGui.BeginChild("Sidebar", new V2(110, -footerHeight), true);
        for (int i = 0; i < Tabs.Length; i++)
        {
            if (SelectableRow(Tabs[i], selectedTab == i))
                selectedTab = i;
        }
        ImGui.EndChild();
    }

    private void DrawFooter()
    {
        ImGui.Separator();
        if (Status.TryGet(out string text, out Status.Kind kind, out DateTime at))
        {
            bool stale = (DateTime.Now - at).TotalSeconds > 10;
            V4 color;
            string prefix;
            switch (kind)
            {
                case Status.Kind.Success: color = Pine; prefix = "Done: "; break;
                case Status.Kind.Warning: color = Amber; prefix = "Warning: "; break;
                case Status.Kind.Error: color = Danger; prefix = "Error: "; break;
                default: color = Ink; prefix = ""; break;
            }
            ImGui.PushStyleColor(ImGuiCol.Text, stale ? Muted : color);
            ImGui.TextUnformatted(prefix + text);
            ImGui.PopStyleColor();
        }
        else
        {
            Hint("Results of your actions show up here.");
        }

        string close = Hotkeys.CloseMenuEnabled.Value && Hotkeys.CloseMenuKey.Value != UnityEngine.InputSystem.Key.None
            ? $" ({Hotkeys.KeyName(Hotkeys.CloseMenuKey.Value)} also closes it)" : "";
        Hint($"{MenuKeyName()}: show or hide this menu{close}. Your character is paused while it is open.");
    }

    // ------------------------------------------------------------------ PLAYER

    private void DrawPlayerTab()
    {
        float half = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X) / 2f;

        ImGui.BeginChild("PlayerSelf", new V2(half, 0), true);
        if (!WorldState.InRun)
            Hint("You are not in a run. Choices are saved and apply once you join one.");

        if (Header("Body"))
        {
            Toggle(ConfigManager.InfiniteStamina, "Infinite Stamina");
            Help("Stamina never runs out.");
            Toggle(ConfigManager.LockStatus, "Freeze Afflictions");
            Help("Hunger, cold, poison and other statuses stay where they are now.");
            Toggle(ConfigManager.NoWeight, "No Weight");
            Help("Carried items and your backpack add no weight.");
        }

        if (Header("Immunities"))
        {
            Hint("Checked statuses are kept at zero.");
            var types = ConfigManager.ImmunityTypes;
            if (ImGui.BeginTable("Immunities", 2))
            {
                for (int i = 0; i < types.Length; i++)
                {
                    ImGui.TableNextColumn();
                    Toggle(ConfigManager.Immunities[types[i]], StatusLabel(types[i]));
                }
                ImGui.EndTable();
            }
        }

        if (Header("Movement"))
        {
            Toggle(ConfigManager.SpeedMod, "Change Speed");
            Help("Walking and running speed multiplier.");
            if (ConfigManager.SpeedMod.Value)
                Indented(() => Slider(ConfigManager.SpeedAmount, "##speed", 1f, 20f, "Speed x%.1f"));

            Toggle(ConfigManager.JumpMod, "Change Jump");
            Help("Jump strength. Default is 10.");
            if (ConfigManager.JumpMod.Value)
                Indented(() => Slider(ConfigManager.JumpAmount, "##jump", 10f, 500f, "Jump %.0f"));

            Toggle(ConfigManager.NoFallDmg, "No Fall Damage");
            Help("Falls of any height don't hurt you.");

            Toggle(ConfigManager.FlyMod, "Fly Mode");
            Help("Move freely in the air. Jump goes up, crouch goes down.");
            if (ConfigManager.FlyMod.Value)
                Indented(() =>
                {
                    Slider(ConfigManager.FlySpeed, "##flyspeed", 10f, 100f, "Fly speed %.0f");
                    Slider(ConfigManager.FlyAcceleration, "##flyaccel", 10f, 300f, "Acceleration %.0f");
                });
        }

        if (Header("Climbing"))
        {
            Toggle(ConfigManager.ClimbMod, "Change Climb Speed");
            Help("Rock and wall climbing.");
            if (ConfigManager.ClimbMod.Value)
                Indented(() => Slider(ConfigManager.ClimbAmount, "##climb", 1f, 20f, "Climb x%.1f"));

            Toggle(ConfigManager.VineClimbMod, "Change Vine Speed");
            if (ConfigManager.VineClimbMod.Value)
                Indented(() => Slider(ConfigManager.VineClimbAmount, "##vine", 1f, 20f, "Vine x%.1f"));

            Toggle(ConfigManager.RopeClimbMod, "Change Rope Speed");
            if (ConfigManager.RopeClimbMod.Value)
                Indented(() => Slider(ConfigManager.RopeClimbAmount, "##rope", 1f, 20f, "Rope x%.1f"));
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("PlayerTeleport", new V2(0, 0), true);
        if (Header("Teleport"))
        {
            if (WorldState.InRun)
            {
                var p = WorldState.LocalPosition;
                ImGui.Text($"You are at  X {p.x:F0}   Y {p.y:F0}   Z {p.z:F0}");
                if (Button("Use my position"))
                {
                    Globals.teleportX = p.x;
                    Globals.teleportY = p.y;
                    Globals.teleportZ = p.z;
                }
            }
            else
            {
                Hint("Join a run to see your position and teleport.");
            }

            ImGui.SetNextItemWidth(-30); ImGui.InputFloat("X", ref Globals.teleportX, 1f, 10f, "%.1f");
            ImGui.SetNextItemWidth(-30); ImGui.InputFloat("Y", ref Globals.teleportY, 1f, 10f, "%.1f");
            ImGui.SetNextItemWidth(-30); ImGui.InputFloat("Z", ref Globals.teleportZ, 1f, 10f, "%.1f");

            if (Button("Teleport##go", WorldState.InRun, "Join a run first."))
                Utilities.TeleportToCoords(Globals.teleportX, Globals.teleportY, Globals.teleportZ);
            ImGui.SameLine();
            if (Button("Go back", WorldState.InRun && Utilities.HasPreviousPosition, "Nothing to undo yet: teleport somewhere first."))
                Utilities.ReturnToPreviousPosition();
            Help("Returns you to where you stood before your last teleport.");

            ImGui.Spacing();
            Toggle(ConfigManager.TeleportToPing, "Teleport to Ping");
            Help("When you ping a spot, you are moved there.");
        }

        if (Header("Respawn"))
        {
            if (Button("Revive me", WorldState.InRun, "Join a run first."))
                Utilities.ReviveSelf();
            Help("Brings you back where your ghost is.");
        }
        ImGui.EndChild();
    }

    private static string StatusLabel(CharacterAfflictions.STATUSTYPE type)
    {
        switch (type)
        {
            case CharacterAfflictions.STATUSTYPE.Petrify: return "Petrification";
            case CharacterAfflictions.STATUSTYPE.Hot: return "Heat";
            case CharacterAfflictions.STATUSTYPE.Drowsy: return "Drowsiness";
            default: return type.ToString();
        }
    }

    private static void Indented(Action draw)
    {
        ImGui.Indent(20f);
        draw();
        ImGui.Unindent(20f);
    }

    // ------------------------------------------------------------------ ITEMS

    private void DrawItemsTab()
    {
        if (Globals.itemsState == Globals.LoadState.NotLoaded)
            Utilities.UpdateItems();

        ImGui.BeginChild("ItemsPanel", new V2(0, 0), true);

        if (!WorldState.InRun)
            Hint("Join a run to give or refill items. You can still browse the list.");

        if (Globals.itemsState == Globals.LoadState.Loading)
        {
            ImGui.Text("Loading the item list...");
        }
        else if (Globals.itemNames.Count == 0)
        {
            ImGui.TextWrapped("No items found yet. The game loads its items during a run: join one, then press Refresh list.");
        }
        else if (ImGui.BeginTable("Slots", 3, ImGuiTableFlags.Borders | ImGuiTableFlags.SizingStretchSame))
        {
            for (int s = 0; s < 3; s++)
                ImGui.TableSetupColumn($"Slot {s + 1}");
            ImGui.TableHeadersRow();
            ImGui.TableNextRow();

            for (int slot = 0; slot < 3; slot++)
            {
                ImGui.TableSetColumnIndex(slot);
                ImGui.PushID(slot);
                DrawSlot(slot);
                ImGui.PopID();
            }
            ImGui.EndTable();
        }

        ImGui.Spacing();
        if (Button("Refresh list", Globals.itemsState != Globals.LoadState.Loading))
            Utilities.UpdateItems();
        Help("Reloads every item the game knows about.");

        ImGui.EndChild();
    }

    private void DrawSlot(int slot)
    {
        string holding = WorldState.SlotItemNames[slot];
        ImGui.TextDisabled("Holding");
        if (holding != null && IconAtlas.TryGet(WorldState.SlotIconKeys[slot], out _, out _))
        {
            IconAtlas.Draw(WorldState.SlotIconKeys[slot], 28f);
            ImGui.SameLine();
            ImGui.SetCursorPosY(ImGui.GetCursorPosY() + (28f - ImGui.GetTextLineHeight()) / 2f);
        }
        ImGui.PushTextWrapPos(0f);
        ImGui.TextUnformatted(holding ?? "Empty");
        ImGui.PopTextWrapPos();
        ImGui.Separator();

        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##search", "Search items", ref Globals.itemSearchBuffers[slot], 64);

        string filter = Globals.itemSearchBuffers[slot];
        int selected = Globals.selectedItems[slot];

        // Matches are listed right under the field and update on every keystroke.
        var matches = new List<int>();
        for (int i = 0; i < Globals.itemNames.Count; i++)
        {
            if (string.IsNullOrEmpty(filter) || Globals.itemNames[i].IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                matches.Add(i);
        }

        ImGui.PushStyleColor(ImGuiCol.Text, Muted);
        ImGui.TextUnformatted(string.IsNullOrEmpty(filter)
            ? $"{matches.Count} items"
            : matches.Count == 1 ? "1 match" : $"{matches.Count} matches");
        ImGui.PopStyleColor();

        if (ImGui.BeginListBox("##items", new V2(-1, ImGui.GetTextLineHeightWithSpacing() * 9)))
        {
            foreach (int i in matches)
            {
                int key = i < Globals.itemIconKeys.Count ? Globals.itemIconKeys[i] : 0;
                if (ItemRow(Globals.itemNames[i], i, key, selected == i))
                    Globals.selectedItems[slot] = selected = i;
            }
            if (matches.Count == 0)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Muted);
                ImGui.TextUnformatted($"No item matches \"{filter}\".");
                ImGui.PopStyleColor();
            }
            ImGui.EndListBox();
        }

        string chosen = selected >= 0 && selected < Globals.itemNames.Count ? Globals.itemNames[selected] : null;
        bool canGive = WorldState.InRun && chosen != null;
        if (Button(chosen != null ? $"Give {chosen}##give" : "Give##give", canGive, WorldState.InRun ? "Pick an item first." : "Join a run first.", -1))
            Utilities.AssignInventoryItem(slot, selected);

        ImGui.Separator();

        var refill = slot == 0 ? ConfigManager.RechargeAmountSlot1 : slot == 1 ? ConfigManager.RechargeAmountSlot2 : ConfigManager.RechargeAmountSlot3;
        Slider(refill, "##refill", 0f, 100f, "Refill to %.0f%%");
        if (Button("Refill", WorldState.InRun && holding != null, WorldState.InRun ? "This slot is empty." : "Join a run first.", -1))
            Utilities.RechargeInventorySlot(slot, refill.Value);
    }

    // ------------------------------------------------------------------ LOBBY

    private void DrawLobbyTab()
    {
        var players = WorldState.Players;
        bool host = WorldState.IsHost;
        const string hostOnly = "Only the host can do this.";

        if (Globals.selectedPlayer != null && !ContainsPlayer(players, Globals.selectedPlayer))
            Globals.selectedPlayer = null;

        float half = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X) / 2f;

        ImGui.BeginChild("LobbyList", new V2(half, 0), true);
        if (Header($"Players ({players.Count})"))
        {
            if (players.Count == 0)
                Hint("No players yet. Host or join a run to see the lobby.");

            foreach (var p in players)
            {
                string label = p.Name;
                if (p.IsLocal) label += "  (you)";
                if (p.IsBot) label += "  (bot)";
                if (p.IsDead) label += "  (dead)";
                if (SelectableRow($"{label}##{p.Character.GetInstanceID()}", Globals.selectedPlayer == p.Character))
                    Globals.selectedPlayer = p.Character;
            }
        }

        if (Header("Everyone"))
        {
            if (!host)
                Hint("You are not the host: only Revive all works for you.");

            if (Button("Revive all", players.Count > 0, "No players yet."))
                Utilities.ReviveAllPlayers();
            ImGui.SameLine();
            if (Button("Bring all to me", host && players.Count > 0, host ? "No players yet." : hostOnly))
                Utilities.BringAllPlayers();

            if (DangerButton("Kill all", "killall", host && players.Count > 0, host ? "No players yet." : hostOnly))
                Utilities.KillAllPlayers(Globals.excludeSelfFromKillAll);
            ImGui.SameLine();
            ImGui.Checkbox("Spare me", ref Globals.excludeSelfFromKillAll);
            Help("When checked, Kill all skips you.");
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("LobbyActions", new V2(0, 0), true);
        var target = Globals.selectedPlayer;
        var info = target != null ? FindPlayer(players, target) : null;

        if (Header(info != null ? $"Selected: {info.Name}" : "Selected player"))
        {
            if (info == null)
            {
                Hint("Pick a player on the left to see what you can do with them.");
            }
            else
            {
                bool self = info.IsLocal;

                if (Button("Revive", info.IsDead, "They are alive."))
                    Utilities.RevivePlayer(target);
                ImGui.SameLine();
                if (Button("Warp to them", !self && WorldState.InRun, self ? "This is you." : "Join a run first."))
                    Utilities.WarpToPlayer(target);
                ImGui.SameLine();
                if (Button("Bring here", !self && host, self ? "This is you." : hostOnly))
                    Utilities.BringPlayer(target);

                if (DangerButton("Kill", "kill", !info.IsDead && (self || host), info.IsDead ? "They are already dead." : hostOnly))
                    Utilities.KillPlayer(target);

                ImGui.Spacing();
                ImGui.Separator();
                ImGui.TextDisabled("Scoutmaster");
                if (Button("Send the Scoutmaster", host && !info.IsBot, host ? "Pick a real player." : hostOnly))
                    Utilities.SpawnScoutmasterFor(target);
                Help("Spawns the Scoutmaster near this player and makes it chase them.");
            }
        }
        ImGui.EndChild();
    }

    private static bool ContainsPlayer(IReadOnlyList<WorldState.PlayerInfo> players, Character c) => FindPlayer(players, c) != null;

    private static WorldState.PlayerInfo FindPlayer(IReadOnlyList<WorldState.PlayerInfo> players, Character c)
    {
        foreach (var p in players)
            if (p.Character == c) return p;
        return null;
    }

    // ------------------------------------------------------------------ WORLD

    private void DrawWorldTab()
    {
        var luggage = WorldState.NearbyLuggage;
        WorldState.LuggageInfo selected = null;
        foreach (var l in luggage)
            if (l.Luggage == Globals.selectedLuggage) { selected = l; break; }
        if (selected == null)
            Globals.selectedLuggage = null;

        float half = (ImGui.GetContentRegionAvail().X - ImGui.GetStyle().ItemSpacing.X) / 2f;

        ImGui.BeginChild("WorldList", new V2(half, 0), true);
        if (Header($"Luggage within {WorldState.LuggageRange:F0} m ({luggage.Count})"))
        {
            if (!WorldState.InRun)
                Hint("Join a run to find luggage.");
            else if (luggage.Count == 0)
                Hint($"No luggage within {WorldState.LuggageRange:F0} m. The list updates as you move.");

            foreach (var l in luggage)
            {
                if (SelectableRow($"{l.Name}  {l.Distance:F0} m##{l.Luggage.GetInstanceID()}", l == selected))
                    Globals.selectedLuggage = l.Luggage;
            }

            ImGui.Spacing();
            if (Button("Open all nearby", luggage.Count > 0, "No luggage within range."))
                Utilities.OpenAllNearbyLuggage();
        }
        ImGui.EndChild();

        ImGui.SameLine();

        ImGui.BeginChild("WorldActions", new V2(0, 0), true);
        if (Header(selected != null ? $"Selected: {selected.Name}" : "Selected luggage"))
        {
            if (selected == null)
            {
                Hint("Pick a luggage on the left.");
            }
            else
            {
                ImGui.Text($"{selected.Distance:F0} m away");
                if (Button("Warp to it"))
                    Utilities.WarpToLuggage(selected.Luggage);
                ImGui.SameLine();
                if (Button("Open it"))
                    Utilities.OpenLuggage(selected.Luggage);
            }
        }
        ImGui.EndChild();
    }

    // ------------------------------------------------------------------ SETTINGS

    private void DrawSettingsTab()
    {
        ImGui.BeginChild("SettingsPanel", new V2(0, 0), true);

        if (Header("Hotkeys"))
        {
            bool master = Hotkeys.MasterEnabled.Value;
            if (ImGui.Checkbox("Enable hotkeys", ref master))
                Hotkeys.MasterEnabled.Value = master;
            Help("Hotkeys only work while this menu is closed. Every key starts unassigned.");

            if (!master)
                Hint("Hotkeys are off. You can still assign keys now and turn them on later.");

            if (ImGui.BeginTable("HotkeyTable", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            {
                ImGui.TableSetupColumn("Action", ImGuiTableColumnFlags.WidthStretch, 1.4f);
                ImGui.TableSetupColumn("Key", ImGuiTableColumnFlags.WidthStretch, 1.6f);
                ImGui.TableSetupColumn("Active", ImGuiTableColumnFlags.WidthFixed, 52f);
                ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthFixed, 130f);
                ImGui.TableHeadersRow();

                int capturing = Hotkeys.CapturingIndex;
                for (int i = 0; i < Hotkeys.Bindings.Count; i++)
                {
                    var b = Hotkeys.Bindings[i];
                    ImGui.PushID(i);
                    ImGui.TableNextRow();

                    ImGui.TableSetColumnIndex(0);
                    ImGui.TextUnformatted(b.Label);
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip(b.Tooltip);

                    ImGui.TableSetColumnIndex(1);
                    if (capturing == i)
                    {
                        ImGui.PushStyleColor(ImGuiCol.Text, Pine);
                        ImGui.TextUnformatted("Press a key (Esc cancels)");
                        ImGui.PopStyleColor();
                    }
                    else
                    {
                        var key = b.Key.Value;
                        if (key == UnityEngine.InputSystem.Key.None)
                            ImGui.TextDisabled("Not set");
                        else
                            ImGui.TextUnformatted(Hotkeys.KeyName(key));

                        string conflict = Hotkeys.GetConflict(i);
                        if (conflict != null)
                        {
                            ImGui.PushStyleColor(ImGuiCol.Text, Amber);
                            ImGui.TextWrapped($"Also used by {conflict}");
                            ImGui.PopStyleColor();
                        }
                    }

                    ImGui.TableSetColumnIndex(2);
                    bool on = b.Enabled.Value;
                    if (ImGui.Checkbox("##on", ref on))
                        b.Enabled.Value = on;
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip(on ? "This hotkey is active." : "This hotkey is ignored.");

                    ImGui.TableSetColumnIndex(3);
                    if (capturing == i)
                    {
                        if (ImGui.Button("Cancel", new V2(-1, 0)))
                            Hotkeys.CapturingIndex = -1;
                    }
                    else
                    {
                        if (Button("Assign", capturing < 0, "Finish the other assignment first."))
                            Hotkeys.CapturingIndex = i;
                        ImGui.SameLine();
                        if (Button("Clear", b.Key.Value != UnityEngine.InputSystem.Key.None, "No key to clear."))
                        {
                            b.Key.Value = UnityEngine.InputSystem.Key.None;
                            Status.Info($"{b.Label}: key cleared.");
                        }
                    }

                    ImGui.PopID();
                }
                ImGui.EndTable();
            }
        }

        if (Header("Menu"))
        {
            int capturing = Hotkeys.CapturingIndex;

            ImGui.Text("Open / close key:");
            ImGui.SameLine();
            if (capturing == Hotkeys.CaptureMenuKey)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Pine);
                ImGui.TextUnformatted("Press a key (Esc cancels)");
                ImGui.PopStyleColor();
                ImGui.SameLine();
                if (ImGui.Button("Cancel##menukey"))
                    Hotkeys.CapturingIndex = -1;
            }
            else
            {
                ImGui.TextUnformatted(MenuKeyName());
                ImGui.SameLine();
                if (Button("Change##menukey", capturing < 0, "Finish the other assignment first."))
                    Hotkeys.CapturingIndex = Hotkeys.CaptureMenuKey;
            }
            Help("Opens and closes this menu. Saved in DearImGuiInjection's config.");

            bool closeOn = Hotkeys.CloseMenuEnabled.Value;
            if (ImGui.Checkbox("Also close with:", ref closeOn))
                Hotkeys.CloseMenuEnabled.Value = closeOn;
            ImGui.SameLine();
            if (capturing == Hotkeys.CaptureCloseKey)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, Pine);
                ImGui.TextUnformatted("Press a key");
                ImGui.PopStyleColor();
                ImGui.SameLine();
                if (ImGui.Button("Cancel##closekey"))
                    Hotkeys.CapturingIndex = -1;
            }
            else
            {
                ImGui.TextUnformatted(Hotkeys.KeyName(Hotkeys.CloseMenuKey.Value));
                ImGui.SameLine();
                if (Button("Change##closekey", capturing < 0, "Finish the other assignment first."))
                    Hotkeys.CapturingIndex = Hotkeys.CaptureCloseKey;
            }
            Help("A second key that only closes the menu. Escape by default.");

            ImGui.Spacing();

            if (Button("Reset window size and position"))
                resetWindowLayout = true;

            if (DangerButton("Restore all mod settings", "restore"))
                RestoreDefaults();
            Help("Turns every mod off and puts sliders and hotkeys back to their defaults.");
        }

        ImGui.EndChild();
    }

    private static void RestoreDefaults()
    {
        Hotkeys.CapturingIndex = -1;
        var file = ConfigManager.File;
        foreach (var def in file.Keys)
        {
            var entry = file[def];
            entry.BoxedValue = entry.DefaultValue;
        }
        Globals.teleportX = Globals.teleportY = Globals.teleportZ = 0f;
        Status.Success("All mod settings restored to their defaults.");
    }

    // ------------------------------------------------------------------ ABOUT

    private void DrawAboutTab()
    {
        ImGui.BeginChild("AboutPanel", new V2(0, 0), true);

        ImGui.Text($"PEAK AIO {Version}");
        ImGui.TextDisabled("by OniGremlin");
        ImGui.Separator();

        ImGui.TextWrapped("One menu for movement tweaks, inventory editing, teleports, lobby tools and luggage, for PEAK.");

        ImGui.Spacing();
        ImGui.Text("What it covers");
        ImGui.BulletText("Stamina, afflictions and weight");
        ImGui.BulletText("Speed, jump, climbing and flight");
        ImGui.BulletText("Giving and refilling items in your three slots");
        ImGui.BulletText("Teleport to coordinates, pings, players or luggage");
        ImGui.BulletText("Revive, bring, kill and Scoutmaster tools (most need host)");
        ImGui.BulletText("Optional hotkeys");

        ImGui.Spacing();
        ImGui.Text("Thanks to");
        ImGui.BulletText("Penswer, for insight and guidance");
        ImGui.BulletText("Luluberlu, for the FlyMod example");
        ImGui.BulletText("BepInEx, HarmonyX and DearImGuiInjection");

        ImGui.Spacing();
        ImGui.Separator();
        Hint("Provided as-is for personal use. Not affiliated with or endorsed by the developers of PEAK.");

        ImGui.EndChild();
    }
}
