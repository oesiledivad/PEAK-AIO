using UnityEngine;

// Main-thread driver: applies the mods every frame, restores game defaults when a mod is
// switched off, refreshes the snapshot the UI reads, and polls hotkeys.
public class EventComponent : MonoBehaviour
{
    // Values the game ships with (CharacterMovement / Character*Climbing field initializers).
    private const float DefaultMovementModifier = 1f;
    private const float DefaultJumpGravity = 10f;
    private const float DefaultFallDamageTime = 1.5f;
    private const float DefaultClimbSpeedMod = 1f;
    private const float NoFallDamageTime = 999f;

    private bool wasSpeed, wasJump, wasNoFall, wasClimb, wasVine, wasRope, wasStamina, wasLock;

    private void Update()
    {
        WorldState.Tick();
        Hotkeys.Tick();
        ApplyMods();
    }

    private void ApplyMods()
    {
        var movement = GameHelpers.GetMovementComponent();
        if (movement != null)
        {
            Apply(ref wasSpeed, ConfigManager.SpeedMod.Value, ConstantFields.GetMovementModifierField(), movement,
                ConfigManager.SpeedAmount.Value, DefaultMovementModifier);

            bool jump = ConfigManager.JumpMod.Value;
            Apply(ref wasJump, jump, ConstantFields.GetJumpGravityField(), movement,
                ConfigManager.JumpAmount.Value, DefaultJumpGravity);

            // No Fall Damage lives under Change Jump in the menu, so it follows that switch.
            Apply(ref wasNoFall, jump && ConfigManager.NoFallDmg.Value, ConstantFields.GetFallDamageTimeField(), movement,
                NoFallDamageTime, DefaultFallDamageTime);
        }

        var character = GameHelpers.GetCharacterComponent();
        if (character != null)
        {
            ApplyFlag(ref wasStamina, ConfigManager.InfiniteStamina.Value, ConstantFields.GetInfiniteStaminaProperty(), character);
            ApplyFlag(ref wasLock, ConfigManager.LockStatus.Value, ConstantFields.GetStatusLockProperty(), character);
        }

        var climb = GameHelpers.GetClimbingComponent();
        if (climb != null)
            Apply(ref wasClimb, ConfigManager.ClimbMod.Value, ConstantFields.GetClimbSpeedModField(), climb,
                ConfigManager.ClimbAmount.Value, DefaultClimbSpeedMod);

        var vine = GameHelpers.GetVineClimbComponent();
        if (vine != null)
            Apply(ref wasVine, ConfigManager.VineClimbMod.Value, ConstantFields.GetVineClimbSpeedModField(), vine,
                ConfigManager.VineClimbAmount.Value, DefaultClimbSpeedMod);

        var rope = GameHelpers.GetRopeClimbComponent();
        if (rope != null)
            Apply(ref wasRope, ConfigManager.RopeClimbMod.Value, ConstantFields.GetRopeClimbSpeedModField(), rope,
                ConfigManager.RopeClimbAmount.Value, DefaultClimbSpeedMod);
    }

    private static void Apply(ref bool wasOn, bool on, System.Reflection.FieldInfo field, object target, float value, float defaultValue)
    {
        if (field == null)
            return;

        if (on)
            field.SetValue(target, value);
        else if (wasOn)
            field.SetValue(target, defaultValue);

        wasOn = on;
    }

    private static void ApplyFlag(ref bool wasOn, bool on, System.Reflection.PropertyInfo prop, object target)
    {
        if (prop == null)
            return;

        if (on)
            prop.SetValue(target, true);
        else if (wasOn)
            prop.SetValue(target, false);

        wasOn = on;
    }
}
