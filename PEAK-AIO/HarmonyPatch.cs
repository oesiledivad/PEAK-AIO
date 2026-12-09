using HarmonyLib;
using Photon.Pun;
using System;
using UnityEngine;

[HarmonyPatch(typeof(PointPinger), "ReceivePoint_Rpc")]
public class PointPingPatch
{
    static void Postfix(Vector3 point, Vector3 hitNormal, PointPinger __instance)
    {
        try
        {
            if (!ConfigManager.TeleportToPing.Value)
                return;

            var owner = __instance.character?.photonView?.Owner;
            if (owner != null && owner == PhotonNetwork.LocalPlayer)
            {
                if (Character.localCharacter != null && !Character.localCharacter.data.dead)
                {
                    Vector3 safePoint = point + Vector3.up;
                    if (Utilities.WarpCharacter(Character.localCharacter, safePoint))
                        Status.Success("Teleported to your ping.");
                }
            }
        }
        catch (Exception ex)
        {
            ConfigManager.Logger.LogError("[Patch] Exception: " + ex);
        }
    }
}


[HarmonyPatch(typeof(Character), "Update")]
public class FlyPatch
{
    private static bool isFlying = false;
    private static Vector3 flyVelocity = Vector3.zero;

    public static void SetFlying(bool enable)
    {
        isFlying = enable;
        flyVelocity = Vector3.zero;

        ConfigManager.Logger.LogInfo($"[FlyMod] Flight {(enable ? "enabled" : "disabled")}.");
    }

    public static bool IsFlying => isFlying;

    static void Postfix(Character __instance)
    {
        if (!__instance.IsLocal)
            return;

        if (!ConfigManager.FlyMod.Value)
        {
            if (isFlying)
            {
                isFlying = false;
                flyVelocity = Vector3.zero;
                ConfigManager.Logger.LogInfo("[FlyMod] Flight disabled.");
            }
            return;
        }

        if (!isFlying)
        {
            isFlying = true;
            ConfigManager.Logger.LogInfo("[FlyMod] Flight enabled.");
        }

        __instance.data.isGrounded = true;
        __instance.data.sinceGrounded = 0f;
        __instance.data.sinceJump = 0f;

        Vector3 input = __instance.input.movementInput;
        Vector3 forward = __instance.data.lookDirection_Flat.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 moveVec = forward * input.y + right * input.x;

        if (__instance.input.jumpIsPressed)
            moveVec += Vector3.up;

        if (__instance.input.crouchIsPressed)
            moveVec += Vector3.down;

        float speed = ConfigManager.FlySpeed.Value;
        float accel = ConfigManager.FlyAcceleration.Value;

        flyVelocity = Vector3.Lerp(flyVelocity, moveVec.normalized * speed, Time.deltaTime * accel);

        foreach (var part in __instance.refs.ragdoll.partList)
        {
            if (part?.Rig != null)
            {
                part.Rig.linearVelocity = flyVelocity;
            }
        }
    }
}

[HarmonyPatch(typeof(CharacterAfflictions), "UpdateWeight")]
public class Patch_UpdateWeight
{
    static void Postfix(CharacterAfflictions __instance)
    {
        if (ConfigManager.NoWeight.Value)
        {
            __instance.SetStatus(CharacterAfflictions.STATUSTYPE.Weight, 0f);
        }
    }
}

// The game's CursorHandler re-locks and hides the cursor every frame during gameplay,
// so ImGui never receives a usable mouse position. Free it while the menu is open.
[HarmonyPatch(typeof(CursorHandler), "Update")]
public class CursorHandlerPatch
{
    static bool Prefix()
    {
        if (!DearImGuiInjection.DearImGuiInjection.IsCursorVisible)
            return true;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        return false;
    }
}

// Stop the character from looking around, moving or using items while the menu is open.
[HarmonyPatch(typeof(CharacterInput), "Sample")]
public class CharacterInputPatch
{
    private static readonly System.Reflection.MethodInfo resetInput =
        AccessTools.Method(typeof(CharacterInput), "ResetInput");

    static bool Prefix(CharacterInput __instance)
    {
        if (!DearImGuiInjection.DearImGuiInjection.IsCursorVisible)
            return true;

        resetInput?.Invoke(__instance, null);
        return false;
    }
}


// Stops petrification from building up at all on the local character while the immunity is on.
[HarmonyPatch(typeof(CharacterData), "SetPetrify")]
public class PetrifyImmunityPatch
{
    static void Prefix(ref int amount, Character ___character)
    {
        if (amount > 0 && ___character != null && ___character.IsLocal &&
            ConfigManager.Immunities.TryGetValue(CharacterAfflictions.STATUSTYPE.Petrify, out var on) && on.Value)
        {
            amount = 0;
        }
    }
}
