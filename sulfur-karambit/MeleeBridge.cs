using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PerfectRandom.Sulfur.Core;
using PerfectRandom.Sulfur.Core.Items;
using PerfectRandom.Sulfur.Core.Weapons;
using UnityEngine;

namespace SulfurKarambit;

// MB5 is press-driven: a fresh press starts native quick melee at once, the
// heirloom clip drives the native damage collider, and native cleanup waits
// for the clip to finish.  Native clips stay at 1x speed.
public static class MeleeBridge
{
    public static bool Active;
    public static bool FromHeld;
    public static bool CallingNative;
    static bool launched;
    static bool windowOpen;
    static bool windowDone;
    static bool prevHeld;
    static bool pendingPress;
    static Weapon nativeWeapon;
    static EquipmentManager nativeEq;
    static readonly List<Renderer> hiddenVisuals = new List<Renderer>();
    static readonly FieldInfo CooldownField = AccessTools.Field(typeof(EquipmentManager), "meleeInputCooldown");

    public static bool Owns(Weapon w) => Active && w == nativeWeapon;

    public static void ResetInput(bool holding)
    {
        prevHeld = holding;
        pendingPress = false;
    }

    public static void HandleInput(EquipmentManager eq, bool holding)
    {
        var view = KarambitView.Instance;
        if (view == null) return;

        // If a failed start left a native charge behind, finish it natively.
        if (!Active && eq.meleePressed && eq.isInMeleeCharge && eq.weaponCurrentSlot == InventorySlot.BasicMelee &&
            eq.CurrentHoldable is Weapon stale && stale.IsMeleeCharging())
            eq.UseBasicMelee();

        bool pressed = holding && !prevHeld;
        prevHeld = holding;

        if (Active)
        {
            // Release the charge ourselves on the next frame, regardless of
            // whether the button is still held.
            if (!launched && eq.isInMeleeCharge && eq.CurrentHoldable is Weapon w && w.IsMeleeCharging())
            {
                launched = true;
                eq.UseBasicMelee();
            }
            if (pressed) QueueNext(view, "mb5");
            return;
        }

        if (pressed) pendingPress = true;
        if (!pendingPress) return;
        if (view.IsAttacking || view.IsTransitioning) { pendingPress = false; return; }

        float cooldown = CooldownField != null ? (float)CooldownField.GetValue(eq) : 0f;
        if (Time.time < cooldown) return;

        pendingPress = false;
        StartChain(eq, view, "mb5");
    }

    // LMB attacks use the same native weapon host and damage window as MB5.
    public static void PlayerAttack(EquipmentManager eq, KarambitView view)
    {
        if (view == null || eq == null || !Plugin.Enabled || Plugin.TestMode) return;
        if (view.IsAttacking) { QueueNext(view, "click"); return; }
        if (Active || view.IsTransitioning) return;
        StartChain(eq, view, "click");
    }

    static void QueueNext(KarambitView view, string source)
    {
        if (!view.IsAttacking) return;
        if (view.QueueAttack())
            Plugin.Log?.LogInfo("[MeleeBridge] queue source=" + source);
    }

    static bool StartChain(EquipmentManager eq, KarambitView view, string source)
    {
        if (Active || eq.meleePressed || eq.isInMeleeCharge || eq.weaponSwitchingPrevented) return false;
        eq.ChargeBasicMelee();
        if (!eq.meleePressed || !(eq.CurrentHoldable is Weapon)) return false;

        FromHeld = view.Active;
        Active = true;
        CallingNative = false;
        launched = false;
        windowOpen = false;
        windowDone = false;
        nativeWeapon = eq.CurrentHoldable as Weapon;
        nativeEq = eq;

        if (!view.BeginNativeMeleeAttack())
        {
            Plugin.Log?.LogWarning("[MeleeBridge] view attack did not start");
            bool quick = !FromHeld;
            Active = false;
            FromHeld = false;
            launched = false;
            nativeWeapon = null;
            nativeEq = null;
            RestoreNativeVisuals();
            if (quick) view.DeactivateImmediate();
            return false;
        }

        HideCurrent(eq);
        HideNativeVisuals(eq);
        Plugin.Log?.LogInfo("[MeleeBridge] begin source=" + (FromHeld ? "held" : "quick") + " trigger=" + source + " slot=" + eq.weaponCurrentSlot);
        return true;
    }

    // Called by KarambitView.StartAttack for every clip, including chained swings.
    public static void OnAttackClipStarted()
    {
        if (!Active) return;
        if (windowOpen) SetWindow(false);
        windowDone = false;
    }

    // Called from KarambitView.Update while its attack clip is playing.
    public static void OnAttackTime(ClipDef def, float t)
    {
        if (!Active || def == null) return;
        float end = def.hitE >= 0f ? def.hitE : def.dur;
        if (!windowDone && def.hitS >= 0f && t >= def.hitS)
        {
            windowDone = true;
            if (end > def.hitS) SetWindow(true);
        }
        if (windowOpen && t >= end) SetWindow(false);
    }

    static void SetWindow(bool on)
    {
        if (windowOpen == on) return;
        windowOpen = on;
        var w = nativeWeapon;
        if (w == null) return;
        CallingNative = true;
        try
        {
            if (on) w.ClearColliderHits();
            w.SetSlashColliderState(on ? 1 : 0);
        }
        catch (Exception e) { Plugin.Log?.LogWarning("[MeleeBridge] damage window: " + e.Message); }
        finally { CallingNative = false; }
        Plugin.Log?.LogInfo("[MeleeBridge] damage " + (on ? "on" : "off"));
    }

    static void CloseNativeMelee()
    {
        if (!Active) return;
        SetWindow(false);
        var w = nativeWeapon;
        var eq = nativeEq;
        if (w == null || eq == null) return;
        CallingNative = true;
        try { w.ReportMeleeDone(); }
        catch (Exception e) { Plugin.Log?.LogWarning("[MeleeBridge] native cleanup: " + e.Message); }
        finally { CallingNative = false; }
    }

    // Called at the end of the heirloom attack clip.
    public static bool CompleteAfterAttack(KarambitView view)
    {
        if (!Active) return false;
        bool held = FromHeld;
        Finish(view, true);
        return !held;
    }

    // Plugin.Deactivate can drop the view mid-melee (disabled/TestMode change).
    public static void Release()
    {
        if (Active) Finish(KarambitView.Instance, false);
    }

    static void Finish(KarambitView view, bool deactivateQuick)
    {
        if (!Active) return;
        bool held = FromHeld;
        CloseNativeMelee();
        Active = false;
        FromHeld = false;
        CallingNative = false;
        launched = false;
        windowOpen = false;
        windowDone = false;
        pendingPress = false;
        nativeWeapon = null;
        nativeEq = null;
        RestoreNativeVisuals();
        Plugin.Log?.LogInfo("[MeleeBridge] end source=" + (held ? "held" : "quick"));
        if (deactivateQuick && !held && view != null) view.DeactivateImmediate();
    }

    public static void HideCurrent(EquipmentManager eq)
    {
        var hold = eq != null ? eq.CurrentHoldable : null;
        if (hold == null) return;
        foreach (var r in hold.GetComponentsInChildren<Renderer>(true))
            if (r != null && r.enabled) r.enabled = false;
    }

    // Arms and the weapon rig live outside the Holdable prefab (the old
    // HideCurrent alone left them on screen). Suppress rendering, not
    // enabled/animator state, so native melee logic keeps running untouched.
    static void HideNativeVisuals(EquipmentManager eq)
    {
        var player = GameManager.Instance != null ? GameManager.Instance.PlayerScript : null;
        if (player != null)
        {
            HideTree(player.weaponsRoot);
            if (player.weaponsAnchorAnimator != null) HideTree(player.weaponsAnchorAnimator.transform);
        }
        if (eq != null)
        {
            var anchor = eq.GetWeaponAnchor();
            if (anchor != null) HideTree(anchor.transform);
        }
    }

    static void HideTree(Transform root)
    {
        if (root == null) return;
        var own = KarambitView.Instance != null ? KarambitView.Instance.transform : null;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r.forceRenderingOff) continue;
            if (own != null && r.transform.IsChildOf(own)) continue;
            r.forceRenderingOff = true;
            hiddenVisuals.Add(r);
        }
    }

    static void RestoreNativeVisuals()
    {
        foreach (var r in hiddenVisuals) if (r != null) r.forceRenderingOff = false;
        hiddenVisuals.Clear();
    }
}

[HarmonyPatch(typeof(Weapon), nameof(Weapon.SetSlashColliderState))]
static class PatchSetSlashColliderStateBridge
{
    static bool Prefix(Weapon __instance)
    {
        if (MeleeBridge.CallingNative) return true;
        return !MeleeBridge.Owns(__instance);
    }
}

[HarmonyPatch(typeof(Weapon), nameof(Weapon.ReportMeleeDone))]
static class PatchReportMeleeDoneBridge
{
    static bool Prefix(Weapon __instance)
    {
        if (MeleeBridge.CallingNative) return true;
        return !MeleeBridge.Owns(__instance);
    }
}

[HarmonyPatch(typeof(Weapon), nameof(Weapon.ShootSound))]
static class PatchShootSoundBridge
{
    static bool Prefix(Weapon __instance)
    {
        return !MeleeBridge.Owns(__instance);
    }
}
