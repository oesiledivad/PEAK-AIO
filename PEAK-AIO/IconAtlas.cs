using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using HarmonyLib;
using ImGuiNET;
using UnityEngine;
using V2 = System.Numerics.Vector2;

// Item icons inside ImGui.
//
// DearImGuiInjection's DX12 backend only has a descriptor slot for the font texture, so the
// icons are packed into the font atlas as custom rects and the atlas is re-uploaded:
//   1. Main thread: each item's icon is blitted to a small readable texture (CaptureIcons).
//   2. Render thread, right before ImGui.NewFrame (atlas unlocked): add one custom rect per new
//      icon, rebuild the atlas, copy the pixels in, wait for the GPU to finish the frames that
//      still use the old atlas, then call the backend's CreateFontsTexture.
// If anything is missing (DX11, a different DearImGuiInjection build) the menu simply shows no icons.
public static class IconAtlas
{
    public const int Size = 32;

    private sealed class Icon
    {
        public byte[] Rgba;          // Size x Size, top row first
        public int RectId = -1;
        public V2 Uv0, Uv1;
    }

    private static readonly object gate = new object();
    private static readonly Dictionary<int, Icon> icons = new Dictionary<int, Icon>(); // key: icon texture instance id
    private static readonly List<int> pending = new List<int>();
    private static volatile bool ready;
    private static bool failed;

    private static Type dx12Type, implType;

    public static bool Enabled => !failed && implType != null;

    // ---------------------------------------------------------------- setup

    public static void Patch(Harmony harmony)
    {
        try
        {
            dx12Type = AccessTools.TypeByName("DearImGuiInjection.Backends.ImGuiDX12");
            implType = AccessTools.TypeByName("DearImGuiInjection.Backends.ImGuiDX12Impl");
            var newFrame = implType != null ? AccessTools.Method(implType, "NewFrame") : null;
            if (dx12Type == null || newFrame == null || AccessTools.Method(implType, "CreateFontsTexture") == null)
            {
                implType = null;
                ConfigManager.Logger.LogWarning("[Icons] DX12 backend not found; item icons are disabled.");
                return;
            }
            harmony.Patch(newFrame, prefix: new HarmonyMethod(typeof(IconAtlas), nameof(BeforeNewFrame)));
        }
        catch (Exception ex)
        {
            failed = true;
            ConfigManager.Logger.LogError("[Icons] Setup failed, icons disabled: " + ex);
        }
    }

    // ---------------------------------------------------------------- main thread

    public static int KeyFor(Item item)
    {
        var tex = item != null && item.UIData != null ? item.UIData.icon : null;
        return tex != null ? tex.GetInstanceID() : 0;
    }

    public static void CaptureIcons(IList<Item> items)
    {
        if (!Enabled)
            return;

        var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var readable = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        var previous = RenderTexture.active;
        int added = 0;

        try
        {
            foreach (var item in items)
            {
                var tex = item != null && item.UIData != null ? item.UIData.icon : null;
                if (tex == null)
                    continue;

                int key = tex.GetInstanceID();
                lock (gate)
                {
                    if (icons.ContainsKey(key))
                        continue;
                }

                RenderTexture.active = rt;
                GL.Clear(true, true, Color.clear);
                Graphics.Blit(tex, rt);
                readable.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                readable.Apply(false);

                // Unity rows start at the bottom; ImGui expects the top row first.
                var px = readable.GetPixels32();
                var rgba = new byte[Size * Size * 4];
                for (int y = 0; y < Size; y++)
                {
                    int src = (Size - 1 - y) * Size;
                    for (int x = 0; x < Size; x++)
                    {
                        var c = px[src + x];
                        int o = (y * Size + x) * 4;
                        rgba[o] = c.r; rgba[o + 1] = c.g; rgba[o + 2] = c.b; rgba[o + 3] = c.a;
                    }
                }

                lock (gate)
                {
                    icons[key] = new Icon { Rgba = rgba };
                    pending.Add(key);
                }
                added++;
            }
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.Destroy(readable);
        }

        if (added > 0)
            ConfigManager.Logger.LogInfo($"[Icons] Captured {added} icons.");
    }

    // ---------------------------------------------------------------- render thread

    public static bool TryGet(int key, out V2 uv0, out V2 uv1)
    {
        uv0 = uv1 = default;
        if (!ready || key == 0)
            return false;
        lock (gate)
        {
            if (icons.TryGetValue(key, out var icon) && icon.RectId >= 0)
            {
                uv0 = icon.Uv0;
                uv1 = icon.Uv1;
                return true;
            }
        }
        return false;
    }

    public static void Draw(int key, float size)
    {
        if (TryGet(key, out var uv0, out var uv1))
            ImGui.Image(ImGui.GetIO().Fonts.TexID, new V2(size, size), uv0, uv1);
        else
            ImGui.Dummy(new V2(size, size));
    }

    private static void BeforeNewFrame()
    {
        if (failed)
            return;

        List<int> toAdd;
        lock (gate)
        {
            if (pending.Count == 0)
                return;
            toAdd = new List<int>(pending);
            pending.Clear();
        }

        try
        {
            Upload(toAdd);
            ready = true;
        }
        catch (Exception ex)
        {
            failed = true;
            ready = false;
            ConfigManager.Logger.LogError("[Icons] Upload failed, icons disabled: " + ex);
        }
    }

    private static void Upload(List<int> newKeys)
    {
        var fonts = ImGui.GetIO().Fonts;

        lock (gate)
        {
            foreach (int key in newKeys)
                icons[key].RectId = fonts.AddCustomRectRegular(Size, Size);
        }

        if (!fonts.Build())
            throw new InvalidOperationException("ImFontAtlas.Build failed");

        fonts.GetTexDataAsRGBA32(out IntPtr pixels, out int width, out int height);

        lock (gate)
        {
            foreach (var icon in icons.Values)
            {
                if (icon.RectId < 0)
                    continue;
                var rect = fonts.GetCustomRectByIndex(icon.RectId);
                for (int y = 0; y < Size; y++)
                {
                    IntPtr dst = pixels + ((rect.Y + y) * width + rect.X) * 4;
                    Marshal.Copy(icon.Rgba, y * Size * 4, dst, Size * 4);
                }
                fonts.CalcCustomRectUV(rect, out icon.Uv0, out icon.Uv1);
            }
        }

        WaitForGpu();
        AccessTools.Method(implType, "CreateFontsTexture").Invoke(null, null);
        ConfigManager.Logger.LogInfo($"[Icons] Atlas rebuilt ({width}x{height}) with {newKeys.Count} new icons.");
    }

    // The backend disposes the old atlas texture right away; make sure no queued frame still reads it.
    private static void WaitForGpu()
    {
        var queue = AccessTools.Field(dx12Type, "_commandQueue")?.GetValue(null) as SharpDX.Direct3D12.CommandQueue;
        var device = AccessTools.Field(implType, "_device")?.GetValue(null) as SharpDX.Direct3D12.Device;
        if (queue == null || device == null)
            throw new InvalidOperationException("DX12 queue or device not available");

        using (var fence = device.CreateFence(0, SharpDX.Direct3D12.FenceFlags.None))
        using (var done = new AutoResetEvent(false))
        {
            queue.Signal(fence, 1);
            if (fence.CompletedValue >= 1)
                return;
            fence.SetEventOnCompletion(1, done.SafeWaitHandle.DangerousGetHandle());
            done.WaitOne(2000);
        }
    }
}
