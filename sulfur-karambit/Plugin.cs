using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using PerfectRandom.Sulfur.Core;
using PerfectRandom.Sulfur.Core.Input;
using PerfectRandom.Sulfur.Core.Items;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SulfurKarambit;

[BepInPlugin("sulfur.karambit.heirloom", "Sulfur Apex Heirloom", "0.0.1")]
public class Plugin : BaseUnityPlugin
{
    public static Plugin Instance;
    public static ManualLogSource Log;
    public static string PluginDir;
    public static bool Enabled = true;
    public static bool TestMode;
    public static readonly string[] InspectClips =
    {
        "apex_inspect_generic", "apex_inspect_holo", "apex_inspect_cellspin",
        "apex_inspect_brepicspin", "apex_inspect_oops", "apex_inspect_oopssike"
    };
    public static readonly string[] DrawStanding =
    {
        "draw", "apex_draw_spin", "apex_draw_open_spin", "apex_draw_fingerspin",
        "apex_draw_backhand_spin", "apex_draw_brspinflick", "apex_draw_allan",
        "apex_draw_sharp", "apex_drawfirst", "apex_drawfirst_onehanded",
        "apex_draw_onehanded", "apex_onehanded_draw_to_idle"
    };
    public static readonly string[] DrawSprinting =
    {
        "apex_draw_sprinting", "apex_draw_sprinting_flick", "apex_draw_sprinting_flickforward",
        "apex_draw_sprinting_onehanded", "apex_draw_airsprint", "apex_draw_airsprint_onehanded",
        "apex_draw_sprint_toss", "apex_draw_to_sprint", "apex_draw_to_onehand_sprint",
        "apex_drawonehanded_to_sprint", "apex_drawsprint_thumbswitch"
    };
    public static readonly string[] HolsterStanding =
    {
        "holster", "apex_lower", "apex_holster_onehanded", "apex_lower_onehanded"
    };
    public static readonly string[] HolsterSprinting =
    {
        "apex_holster_sprinting", "apex_holster_airsprint", "apex_holster_sprinting_onehanded",
        "apex_holster_airsprint_onehanded", "apex_lower_sprinting", "apex_lower_airsprint",
        "apex_lower_sprinting_onehanded", "apex_lower_airsprint_onehanded"
    };
    public static readonly string[] AttackStanding = { "attack_slash", "attack_swipe", "apex_melee_brinandout" };
    public static readonly string[] AttackSprinting = { "apex_melee_sprint", "apex_melee_sprint02" };
    public static readonly string[] AttackAir = { "apex_melee_jump", "apex_melee_jump_airsprint", "apex_melee_jump_kick" };
    public static readonly string[] AttackCrouch = { "apex_melee_crouch" };
    public static readonly string[] AttackSliding = { "apex_melee_slide" };
    public static readonly string[] JumpNormal = { "apex_jump" };
    public static readonly string[] JumpSprint = { "apex_sprintjump", "apex_jump_sprinting", "apex_jump_airsprinting" };
    public static readonly string[] JumpSliding = { "apex_jump_sliding" };
    public static readonly string[] LandNormal = { "apex_land", "apex_land_low", "apex_land_med", "apex_land_high" };
    public static readonly string[] LandSprint = { "apex_land_airsprint", "apex_land_airsprint_low", "apex_land_airsprint_med", "apex_land_airsprint_high" };
    public static bool AutoEquip = true;
    public static KeyCode ToggleKey = KeyCode.Alpha3;
    public static KeyCode InspectKey = KeyCode.F;
    public static float ModelScale = 1f;
    public static float OffX, OffY, OffZ;
    public static float FadeTime = 0.15f;
    public static float ShakeMagnitude = 0.35f;
    public static float ShakeRoughness = 3f;
    public static float ShakeFadeIn = 0.02f;
    public static float ShakeFadeOut = 0.12f;
    public static float BladeGlow = 1f;
    public static bool KatarBladeFx = true;
    static float inspectHold;
    static bool inspectLongFired;
    const float InspectLongPress = 0.25f;
    static PlayerSetting skinSetting;
    static PlayerSetting katarBaseSetting, katarGripSetting, katarThemeSetting, katarGripColorSetting, katarPowerSetting, katarEffectSetting;
    static bool previewActivation;
    static PlayerSetting heirloomSetting, categorySetting;
    static PlayerSetting scaleSetting, offsetXSetting, offsetYSetting, offsetZSetting, fadeSetting, glowSetting;
    static string activeSetId;
    static bool applyingSettings;
    const string SetPrefix = "SulfurKarambit.Heirloom.";
    public static readonly string[] PerHeirloomKeys = { "Karambit_Scale", "Karambit_OffsetX", "Karambit_OffsetY", "Karambit_OffsetZ", "Karambit_FadeTime", "Karambit_BladeGlow" };
    public static bool PendingAutoEquip;
    public static bool EquipmentLoaded;
    static bool pendingPanelFromOptions;
    public static bool KnifeLast;
    public static InventorySlot lastSlot = InventorySlot.None;


    void Awake()
    {
        Instance = this;
        Log = Logger;
        PluginDir = Path.GetDirectoryName(Info.Location);
        try { HeirloomDatabase.InitCategorySelection(); }
        catch (Exception e) { Log.LogWarning("InitCategorySelection: " + e); }
        TestPanel.Ensure();
        RegisterSettings();
        applyingSettings = true;
        try { InitHeirloomSettings(); }
        catch (Exception e) { Log.LogWarning("InitHeirloomSettings: " + e); }
        try { InitKatarSettings(); }
        catch (Exception e) { Log.LogWarning("InitKatarSettings: " + e); }
        finally { applyingSettings = false; }
        try { new Harmony("sulfur.karambit.heirloom").PatchAll(); }
        catch (Exception e) { Log.LogWarning("PatchAll: " + e); }
        Log.LogInfo("Sulfur Apex Heirloom 0.0.1 loaded (standalone view model)");
        TestRoom.EnableIfRequested();
    }

    void Update()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;
        if (Assets.GlowDirty) { Assets.GlowDirty = false; Assets.RefreshKarambitGlow(); }
        if (pendingPanelFromOptions)
        {
            pendingPanelFromOptions = false;
            try
            {
                if (gm.gameState == GameState.Paused || gm.gameState == GameState.Running)
                {
                    OptionsScreen.Instance?.Hide();
                    gm.ResumeGame();
                }
                SetTestMode(true);
            }
            catch (Exception e) { Log.LogWarning("open panel from options: " + e.Message); }
            return;
        }
        var view = KarambitView.Instance;
        if (!Enabled)
        {
            if (view != null && view.Active) Deactivate(gm, view);
            return;
        }
        bool panelOpen = TestPanel.Instance != null && TestPanel.Instance.Open;
        if (gm.gameState != GameState.Running || (Cursor.visible && !panelOpen))
        {
            if (view != null) view.SetVisible(false);
            return;
        }
        if (view == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var template = Assets.FindTemplateMaterial();
            if (template == null) return;
            view = KarambitView.Create(cam.transform, template);
        }
        if (view.Active)
        {
            view.SetVisible(true);
            if (previewActivation && !TestMode && !view.IsTransitioning && !view.IsAttacking &&
                (OptionsScreen.Instance == null || !OptionsScreen.Instance.IsShown))
            {
                previewActivation = false;
                if (view.BeginActivation()) Log.LogInfo("[Karambit] preview effect=" + KatarDatabase.EffectIndex);
            }
            EnforceExclusive(gm);
            if (!TestMode)
            {
                if (!MeleeBridge.Active) InspectInput(view);
                CombatInput(view, gm);
            }
        }
        else
        {
            inspectHold = 0f;
            inspectLongFired = false;
        }
        if (TestMode)
        {
            if (!view.Active && !view.IsTransitioning) Activate(gm, view);
        }
        else if (KeyPressed(ToggleKey))
        {
            if (!view.Active) Activate(gm, view);
        }
        if (PendingAutoEquip && !view.Active)
        {
            PendingAutoEquip = false;
            Activate(gm, view);
        }
        if (!view.Active && EquipmentLoaded)
        {
            var eq = gm.EquipmentManager;
            if (eq != null && eq.weaponCurrentSlot == InventorySlot.None) Activate(gm, view);
        }
    }

    public static void ToggleTestMode()
    {
        SetTestMode(!TestMode);
    }

    public static void RequestTestPanelFromOptions()
    {
        pendingPanelFromOptions = true;
    }

    public static void SetTestMode(bool on)
    {
        if (TestMode == on) return;
        TestMode = on;
        if (!on)
        {
            TestPanel.Instance?.ForceClose();
            var gm = GameManager.Instance;
            var view = KarambitView.Instance;
            if (gm != null && view != null && view.Active) Deactivate(gm, view);
        }
        Log.LogInfo("[Karambit] test mode " + (on ? "ON (panel opens after closing options)" : "OFF"));
    }

    public static bool IsSprintingNow()
    {
        var gm = GameManager.Instance;
        if (gm == null) return false;
        var p = gm.PlayerScript;
        if (p == null || p.movement == null) return false;
        if (!p.movement.isSprinting || p.movement.isCrouching) return false;
        var ir = gm.InputReader;
        return ir != null && ir.GetMovementInput().sqrMagnitude > 0.01f;
    }

    public static bool IsCrouchingNow()
    {
        var p = GameManager.Instance?.PlayerScript;
        return p != null && p.movement != null && (p.movement.isCrouching || p.movement.isCrouchSliding);
    }

    public static bool IsSlidingNow()
    {
        var p = GameManager.Instance?.PlayerScript;
        return p != null && p.movement != null && p.movement.isCrouchSliding;
    }

    public static bool IsAirborneNow()
    {
        var p = GameManager.Instance?.PlayerScript;
        return p != null && p.movement != null && (p.movement.isJumping || p.movement.isFalling);
    }

    void CombatInput(KarambitView view, GameManager gm)
    {
        if (!view.CanAct) return;
        if (KeyPressed(KeyCode.Mouse0))
            MeleeBridge.PlayerAttack(gm.EquipmentManager, view);
    }

    static void EnforceExclusive(GameManager gm)
    {
        var eq = gm.EquipmentManager;
        if (eq == null) return;
        if (MeleeBridge.Active)
        {
            MeleeBridge.HideCurrent(eq);
            return;
        }
        var slot = eq.weaponCurrentSlot;
        if (slot != InventorySlot.None && slot != InventorySlot.Gadget0)
        {
            lastSlot = slot;
            try { eq.ChangeWeapon(InventorySlot.None, true, true); } catch (Exception e) { Log.LogWarning("hide weapon: " + e.Message); }
        }
        MeleeBridge.HideCurrent(eq);
    }

    public static void Activate(GameManager gm, KarambitView view)
    {
        if (view == null || view.Active) return;
        var eq = gm.EquipmentManager;
        if (eq == null) return;
        if (eq.weaponCurrentSlot != InventorySlot.None && eq.weaponCurrentSlot != InventorySlot.Gadget0) lastSlot = eq.weaponCurrentSlot;
        try { eq.ChangeWeapon(InventorySlot.None, true, true); } catch (Exception e) { Log.LogWarning("ChangeWeapon(None): " + e.Message); }
        view.Activate();
        KnifeLast = false;
        Log.LogInfo("[Karambit] activated, saved slot=" + lastSlot);
    }

    public static void Deactivate(GameManager gm, KarambitView view)
    {
        if (view == null || !view.Active) return;
        var eq = gm?.EquipmentManager;
        var slot = lastSlot;
        if (slot != InventorySlot.None && slot != InventorySlot.End && slot != InventorySlot.Gadget0 && (eq == null || eq.GetItemAtSlot(slot) == null)) slot = InventorySlot.None;
        MeleeBridge.Release();
        view.DeactivateImmediate();
        if (eq != null)
        {
        try { eq.ChangeWeapon(slot, true, false); } catch (Exception e) { Log.LogWarning("ChangeWeapon(back): " + e.Message); }
        }
        KnifeLast = true;
        Log.LogInfo("[Karambit] deactivated instantly, restore slot=" + slot);
    }

    void InspectInput(KarambitView view)
    {
        if (!view.CanInspect)
        {
            inspectHold = 0f;
            inspectLongFired = false;
            return;
        }
        if (KeyHeld(InspectKey))
        {
            if (!inspectLongFired && inspectHold == 0f && Keyboard.current != null &&
                Keyboard.current.leftAltKey.isPressed && view.BeginActivation())
            {
                inspectLongFired = true;
                Log.LogInfo("[Karambit] apex_activate effect=" + KatarDatabase.EffectIndex);
                return;
            }
            inspectHold += Time.deltaTime;
            if (!inspectLongFired && inspectHold >= InspectLongPress)
            {
                inspectLongFired = true;
                if (view.BeginInspect(false, false)) Log.LogInfo("[Karambit] inspect " + view.CurrentClip);
            }
        }
        else
        {
            if (inspectHold > 0f && !inspectLongFired && inspectHold < InspectLongPress)
            {
                if (view.BeginInspect(IsSprintingNow())) Log.LogInfo("[Karambit] inspect " + view.CurrentClip);
            }
            inspectHold = 0f;
            inspectLongFired = false;
        }
    }

    public static string[] GetClipsForTag(string tag)
    {
        if (string.IsNullOrEmpty(tag)) return new string[0];
        var panel = TestPanel.Instance;
        return panel != null ? panel.ClipsForTag(tag) : new string[0];
    }

    public static bool KeyPressed(KeyCode kc)
    {
        var mouse = Mouse.current;
        switch (kc)
        {
            case KeyCode.None: return false;
            case KeyCode.Mouse0: return mouse != null && mouse.leftButton.wasPressedThisFrame;
            case KeyCode.Mouse1: return mouse != null && mouse.rightButton.wasPressedThisFrame;
            case KeyCode.Mouse2: return mouse != null && mouse.middleButton.wasPressedThisFrame;
            case KeyCode.Mouse3: return mouse != null && mouse.backButton.wasPressedThisFrame;
            case KeyCode.Mouse4: return mouse != null && mouse.forwardButton.wasPressedThisFrame;
        }
        var kb = Keyboard.current;
        if (kb == null) return false;
        if (kc >= KeyCode.Alpha0 && kc <= KeyCode.Alpha9) return kb[DigitKey(kc - KeyCode.Alpha0)].wasPressedThisFrame;
        Key key = ToKey(kc);
        return key != Key.None && kb[key].wasPressedThisFrame;
    }

    public static bool KeyHeld(KeyCode kc)
    {
        var mouse = Mouse.current;
        switch (kc)
        {
            case KeyCode.Mouse0: return mouse != null && mouse.leftButton.isPressed;
            case KeyCode.Mouse1: return mouse != null && mouse.rightButton.isPressed;
            case KeyCode.Mouse2: return mouse != null && mouse.middleButton.isPressed;
            case KeyCode.Mouse3: return mouse != null && mouse.backButton.isPressed;
            case KeyCode.Mouse4: return mouse != null && mouse.forwardButton.isPressed;
        }
        var kb = Keyboard.current;
        if (kb == null) return false;
        if (kc >= KeyCode.Alpha0 && kc <= KeyCode.Alpha9) return kb[DigitKey(kc - KeyCode.Alpha0)].isPressed;
        Key key = ToKey(kc);
        return key != Key.None && kb[key].isPressed;
    }

    static Key DigitKey(int n) => n switch
    {
        0 => Key.Digit0, 1 => Key.Digit1, 2 => Key.Digit2, 3 => Key.Digit3, 4 => Key.Digit4,
        5 => Key.Digit5, 6 => Key.Digit6, 7 => Key.Digit7, 8 => Key.Digit8, _ => Key.Digit9
    };

    static Key ToKey(KeyCode kc)
    {
        if (kc >= KeyCode.A && kc <= KeyCode.Z) return (Key)((int)Key.A + (kc - KeyCode.A));
        if (kc >= KeyCode.F1 && kc <= KeyCode.F12) return (Key)((int)Key.F1 + (kc - KeyCode.F1));
        return kc switch
        {
            KeyCode.Space => Key.Space,
            KeyCode.Tab => Key.Tab,
            KeyCode.Escape => Key.Escape,
            KeyCode.LeftShift => Key.LeftShift,
            KeyCode.RightShift => Key.RightShift,
            KeyCode.LeftControl => Key.LeftCtrl,
            KeyCode.RightControl => Key.RightCtrl,
            KeyCode.LeftAlt => Key.LeftAlt,
            KeyCode.RightAlt => Key.RightAlt,
            KeyCode.Return => Key.Enter,
            KeyCode.Backspace => Key.Backspace,
            KeyCode.Delete => Key.Delete,
            KeyCode.Insert => Key.Insert,
            KeyCode.Home => Key.Home,
            KeyCode.End => Key.End,
            KeyCode.PageUp => Key.PageUp,
            KeyCode.PageDown => Key.PageDown,
            KeyCode.UpArrow => Key.UpArrow,
            KeyCode.DownArrow => Key.DownArrow,
            KeyCode.LeftArrow => Key.LeftArrow,
            KeyCode.RightArrow => Key.RightArrow,
            KeyCode.Minus => Key.Minus,
            KeyCode.Equals => Key.Equals,
            KeyCode.Comma => Key.Comma,
            KeyCode.Period => Key.Period,
            KeyCode.Slash => Key.Slash,
            KeyCode.BackQuote => Key.Backquote,
            KeyCode.LeftBracket => Key.LeftBracket,
            KeyCode.RightBracket => Key.RightBracket,
            KeyCode.Semicolon => Key.Semicolon,
            KeyCode.Quote => Key.Quote,
            KeyCode.Backslash => Key.Backslash,
            _ => Key.None
        };
    }

    static Type FindOptionsType()
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType("SulfurOptionsScreenSettings.ModOptionsRegistry", false);
            if (t != null) return t;
        }
        return Type.GetType("SulfurOptionsScreenSettings.ModOptionsRegistry, OptionsScreen设置项", false);
    }

    void RegisterSettings()
    {
        try
        {
            var reg = FindOptionsType();
            if (reg == null)
            {
                Logger.LogWarning("OptionsScreen设置项 not found");
                return;
            }
            var regCat = reg.GetMethod("RegisterModCategory", new[] { typeof(string), typeof(string), typeof(int) });
            var catType = regCat.ReturnType;
            var cat = regCat.Invoke(null, new object[] { "SulfurKarambit", "Sulfur Apex Heirloom", 9000 });
            var addBool = reg.GetMethod("AddBool", new[] { catType, typeof(string), typeof(string), typeof(bool), typeof(Action<bool>), typeof(int), typeof(string) });
            var addSlider = reg.GetMethod("AddSlider", new[] { catType, typeof(string), typeof(string), typeof(float), typeof(float), typeof(float), typeof(float), typeof(bool), typeof(Action<float>), typeof(int), typeof(string) });
            var addButton = reg.GetMethod("AddButton", new[] { catType, typeof(string), typeof(string), typeof(Action), typeof(string), typeof(int), typeof(string) });
            var addInfo = reg.GetMethod("AddInfo", new[] { catType, typeof(string), typeof(string), typeof(int), typeof(string) });
            var addAlternative = reg.GetMethod("AddAlternative", new[] { catType, typeof(string), typeof(string), typeof(string[]), typeof(int), typeof(Action<int>), typeof(int), typeof(string) });
            var enabledSetting = addBool.Invoke(null, new object[] { cat, "Karambit_Enabled", "启用传家宝", true, (Action<bool>)(v => Enabled = v), 100, "关闭后不显示传家宝模型" }) as PlayerSetting;
            if (enabledSetting != null) enabledSetting.hiddenOption = true;
            var autoEquipSetting = addBool.Invoke(null, new object[] { cat, "Karambit_AutoEquip", "进游戏自动切出", true, (Action<bool>)(v => AutoEquip = v), 110, "进入存档后自动切出猛禽之爪" }) as PlayerSetting;
            if (autoEquipSetting != null) autoEquipSetting.hiddenOption = true;
            addInfo.Invoke(null, new object[] { cat, ModSettingsDrawer.HeaderHeirloom, "传家宝", 145, "点击展开/收起" });
            categorySetting = addAlternative.Invoke(null, new object[] { cat, "Karambit_Category", "总分类", HeirloomDatabase.Categories, HeirloomDatabase.CurrentCategoryIndex, (Action<int>)(idx => SelectCategory(idx)), 147, "传家宝总分类：专属 / 通用；切换后当前启用只显示该类传家宝" }) as PlayerSetting;
            heirloomSetting = addAlternative.Invoke(null, new object[] { cat, "Karambit_Heirloom", "当前启用", HeirloomDatabase.HeirloomLabels(), HeirloomDatabase.CategoryLocalIndex(HeirloomDatabase.CurrentHeirloomIndex), (Action<int>)(idx => SelectHeirloom(idx)), 150, "选择当前分类下启用的传家宝；下方换色跟随所选传家宝" }) as PlayerSetting;
            HeirloomDatabase.RebuildHeirloomAlternatives(heirloomSetting);
            var armSetting = addAlternative.Invoke(null, new object[] { cat, "Karambit_ArmV2", "手臂", ArmDatabase.Labels, 0, (Action<int>)(idx => SelectArm(idx)), 155, "所有传家宝共用同一套手臂" }) as PlayerSetting;
            if (armSetting != null)
            {
                armSetting.maxValue = ArmDatabase.Labels.Length - 1;
                armSetting.currentValue = 0f;
                PlayerPrefs.SetFloat("PlayerSetting_Karambit_ArmV2", 0f);
            }
            // AddAlternative captures the initial length for all later callback clamps.
            var longest = HeirloomDatabase.Current;
            foreach (var item in HeirloomDatabase.All)
                if (item.Skins.Length > longest.Skins.Length) longest = item;
            skinSetting = addAlternative.Invoke(null, new object[] { cat, "Karambit_Skin", "换色", longest.SkinLabels(), 0, (Action<int>)(idx => SelectSkin(idx)), 160, "当前传家宝的换色方案；无换色时显示 null" }) as PlayerSetting;
            HeirloomDatabase.RebuildSkinAlternatives(skinSetting);
            // Capture old values before the registry can create defaults for the new settings.
            var oldBlade = Mathf.RoundToInt(PlayerPrefs.GetFloat("PlayerSetting_" + KatarDatabase.KeyBase, 0));
            var oldTheme = Mathf.RoundToInt(PlayerPrefs.GetFloat("PlayerSetting_" + KatarDatabase.KeyTheme, 1));
            int grip = KatarDatabase.LegacyGrip(oldBlade, oldTheme);
            int finish = oldTheme == 0 ? 0 : 1;
            string gripKey = "PlayerSetting_" + KatarDatabase.KeyGrip;
            string finishKey = "PlayerSetting_" + KatarDatabase.KeyGripColor;
            if (!PlayerPrefs.HasKey(gripKey) || !PlayerPrefs.HasKey(finishKey))
            {
                if (!PlayerPrefs.HasKey(gripKey)) PlayerPrefs.SetFloat(gripKey, grip);
                if (!PlayerPrefs.HasKey(finishKey)) PlayerPrefs.SetFloat(finishKey, finish);
                PlayerPrefs.Save();
            }
            PlayerSetting Part(string key, string label, int initial, int order, string hint)
            {
                return addAlternative.Invoke(null, new object[] { cat, key, label, KatarDatabase.LabelsFor(key), initial,
                    (Action<int>)(idx => SelectKatarPart(key, idx)), order, hint }) as PlayerSetting;
            }
            katarBaseSetting = Part(KatarDatabase.KeyBase, "刀身模型", 0, 161, "只改变刀身形状，保留配色和刀柄");
            katarGripSetting = Part(KatarDatabase.KeyGrip, "刀柄模型", grip, 162, "只切换刀柄款式，专属色随款式变化");
            katarThemeSetting = Part(KatarDatabase.KeyTheme, "刀身配色", 1, 163, "基础色或六套刀身涂装，不改变刀柄");
            katarGripColorSetting = Part(KatarDatabase.KeyGripColor, "刀柄配色", finish, 164, "当前刀柄的基础色或专属色，不改变刀身");
            katarPowerSetting = Part(KatarDatabase.KeyPower, "能量源（常驻）", 1, 165, "切换核心模型、常驻刃光与拖尾。亮度由刀刃自发光强度控制");
            katarEffectSetting = Part(KatarDatabase.KeyEffect, "激活特效（瞬时）", 1, 166, "返回游戏持有时预览一次。左 Alt + 检视键重播，关闭不影响常驻光");
            addInfo.Invoke(null, new object[] { cat, ModSettingsDrawer.HeaderModel, "模型", 195, "点击展开/收起" });
            addInfo.Invoke(null, new object[] { cat, ModSettingsDrawer.HeaderLens, "镜头", 245, "点击展开/收起" });
            addInfo.Invoke(null, new object[] { cat, ModSettingsDrawer.HeaderFx, "特效", 285, "点击展开/收起" });
            addInfo.Invoke(null, new object[] { cat, ModSettingsDrawer.HeaderKeys, "快捷键", 395, "点击展开/收起" });
            RegisterInlineKeyBind(reg, cat, "Karambit_ToggleKey", "切出/收起传家宝", KeyCode.Alpha3, (Action<KeyCode>)(k => ToggleKey = k), 400, "默认3；请把游戏内道具快捷键改到其他键避免冲突");
            RegisterInlineKeyBind(reg, cat, "Karambit_InspectKey", "检视", KeyCode.F, (Action<KeyCode>)(k => InspectKey = k), 410, "钴蓝匕首 左Alt+检视=激活；长按=静止检视；短按=站立/行走静止检视，奔跑中=奔跑时检视");
            addButton.Invoke(null, new object[] { cat, "Karambit_InspectTest", "动画测试面板", (Action)RequestTestPanelFromOptions, "打开面板", 420, "关闭设置并回到游戏，直接显示测试面板；Esc 先关面板再暂停游戏" });
            scaleSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_Scale", "模型缩放", 1f, 0.2f, 3f, 0.05f, true, (Action<float>)(v => { ModelScale = v; SaveHeirloomSetting("Karambit_Scale", v); }), 200, null }) as PlayerSetting;
            offsetXSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_OffsetX", "模型位置X", 0f, -1f, 1f, 0.01f, true, (Action<float>)(v => { OffX = v; SaveHeirloomSetting("Karambit_OffsetX", v); }), 210, null }) as PlayerSetting;
            offsetYSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_OffsetY", "模型位置Y", 0f, -1f, 1f, 0.01f, true, (Action<float>)(v => { OffY = v; SaveHeirloomSetting("Karambit_OffsetY", v); }), 220, null }) as PlayerSetting;
            offsetZSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_OffsetZ", "模型位置Z", 0f, -1f, 1f, 0.01f, true, (Action<float>)(v => { OffZ = v; SaveHeirloomSetting("Karambit_OffsetZ", v); }), 230, null }) as PlayerSetting;
            fadeSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_FadeTime", "动作平滑时长", 0.15f, 0f, 0.5f, 0.01f, true, (Action<float>)(v => { FadeTime = v; SaveHeirloomSetting("Karambit_FadeTime", v); }), 240, "动画切换过渡时间（秒），0=关闭过渡" }) as PlayerSetting;
            addSlider.Invoke(null, new object[] { cat, "Karambit_ShakeMagnitude", "镜头震动幅度", 0.35f, 0f, 3f, 0.01f, true, (Action<float>)(v => ShakeMagnitude = v), 250, "近战命中时的镜头震动强度，0=关闭" });
            addSlider.Invoke(null, new object[] { cat, "Karambit_ShakeRoughness", "镜头震动粗糙度", 3f, 0f, 20f, 0.1f, true, (Action<float>)(v => ShakeRoughness = v), 260, "近战命中时的镜头震动频率/粗糙度" });
            addSlider.Invoke(null, new object[] { cat, "Karambit_ShakeFadeIn", "镜头震动淡入", 0.02f, 0f, 1f, 0.01f, true, (Action<float>)(v => ShakeFadeIn = v), 270, "镜头震动淡入时间（秒）" });
            addSlider.Invoke(null, new object[] { cat, "Karambit_ShakeFadeOut", "镜头震动淡出", 0.12f, 0f, 2f, 0.01f, true, (Action<float>)(v => ShakeFadeOut = v), 280, "镜头震动淡出时间（秒）" });
            glowSetting = addSlider.Invoke(null, new object[] { cat, "Karambit_BladeGlow", "刀刃自发光强度", 1f, 0f, 5f, 0.05f, true, (Action<float>)(v => { BladeGlow = v; Assets.GlowDirty = true; SaveHeirloomSetting("Karambit_BladeGlow", v); }), 290, "刀刃 ilm 掩码叠加到刀面的强度，0=关闭；改动即时刷新刀面贴图" }) as PlayerSetting;
            addBool.Invoke(null, new object[] { cat, "Karambit_KatarBladeFx", "Katar 刀身原版辉光", true, (Action<bool>)(v => { KatarBladeFx = v; }), 291, "开启：使用原版 rope_glow 贴图绘制刀身能量；关闭：回退 KatarLight 程序化刀身作对照" });
            int testRoomColor = Mathf.Clamp(Mathf.RoundToInt(PlayerPrefs.GetFloat("PlayerSetting_" + TestRoom.ColorSettingName, 0f)), 0, TestRoom.ColorLabels.Length - 1);
            TestRoom.SelectColor(testRoomColor);
            addAlternative.Invoke(null, new object[] { cat, TestRoom.ColorSettingName, "测试房颜色", TestRoom.ColorLabels, testRoomColor,
                (Action<int>)(idx => { TestRoom.SelectColor(idx); PlayerPrefs.SetFloat("PlayerSetting_" + TestRoom.ColorSettingName, idx); PlayerPrefs.Save(); }),
                292, "TestRoom.txt 启用时生效；黑=关闭补光，其余颜色为测试房墙面/地板补光色" });
            Logger.LogInfo("OptionsScreen settings tab registered");
        }
        catch (Exception e)
        {
            Logger.LogWarning("RegisterSettings failed: " + e);
        }
    }

    static void SelectCategory(int idx)
    {
        previewActivation = false;
        idx = Mathf.Clamp(idx, 0, HeirloomDatabase.Categories.Length - 1);
        SaveCurrentHeirloomSet();
        HeirloomDatabase.CurrentCategoryIndex = idx;
        bool sameHeirloom = HeirloomDatabase.CategoryOf(HeirloomDatabase.Current.Id) == idx;
        if (!sameHeirloom)
        {
            HeirloomDatabase.CurrentHeirloomIndex = HeirloomDatabase.CategoryGlobalIndex(idx, 0);
            HeirloomDatabase.CurrentSkinIndex = 0;
            HeirloomDatabase.RebuildSkinAlternatives(skinSetting);
            if (skinSetting != null) skinSetting.currentValue = 0f;
            Assets.UseHeirloom(HeirloomDatabase.Current.Id);
            ApplyHeirloomSet(HeirloomDatabase.Current.Id);
            TestPanel.Instance?.ReloadForHeirloom();
            if (KarambitView.Instance != null) KarambitView.Instance.ReloadForHeirloom();
            else Assets.ClearMaterialCache();
            ModSettingsDrawer.RefreshSkinRow();
        }
        HeirloomDatabase.RebuildHeirloomAlternatives(heirloomSetting);
        int local = HeirloomDatabase.CategoryLocalIndex(HeirloomDatabase.CurrentHeirloomIndex);
        if (heirloomSetting != null) heirloomSetting.currentValue = local;
        if (categorySetting != null) categorySetting.currentValue = idx;
        PlayerPrefs.SetFloat("PlayerSetting_Karambit_Category", idx);
        PlayerPrefs.SetFloat("PlayerSetting_Karambit_Heirloom", local);
        ModSettingsDrawer.RefreshHeirloomRow();
        ModSettingsDrawer.RefreshValueRows();
        PlayerPrefs.Save();
    }

    static void SelectHeirloom(int idx)
    {
        previewActivation = false;
        SaveCurrentHeirloomSet();
        int local = Mathf.Clamp(idx, 0, Mathf.Max(0, HeirloomDatabase.CategoryCount(HeirloomDatabase.CurrentCategoryIndex) - 1));
        HeirloomDatabase.CurrentHeirloomIndex = HeirloomDatabase.CategoryGlobalIndex(HeirloomDatabase.CurrentCategoryIndex, local);
        HeirloomDatabase.CurrentSkinIndex = 0;
        HeirloomDatabase.RebuildSkinAlternatives(skinSetting);
        if (skinSetting != null) skinSetting.currentValue = 0f;
        if (heirloomSetting != null) heirloomSetting.currentValue = local;
        Assets.UseHeirloom(HeirloomDatabase.Current.Id);
        ApplyHeirloomSet(HeirloomDatabase.Current.Id);
        TestPanel.Instance?.ReloadForHeirloom();
        if (KarambitView.Instance != null) KarambitView.Instance.ReloadForHeirloom();
        else Assets.ClearMaterialCache();
        PlayerPrefs.SetFloat("PlayerSetting_Karambit_Category", HeirloomDatabase.CurrentCategoryIndex);
        PlayerPrefs.SetFloat("PlayerSetting_Karambit_Heirloom", local);
        ModSettingsDrawer.RefreshHeirloomRow();
        ModSettingsDrawer.RefreshSkinRow();
        ModSettingsDrawer.RefreshValueRows();
        PlayerPrefs.Save();
    }

    static void SelectSkin(int idx)
    {
        var h = HeirloomDatabase.Current;
        if (h.Skins.Length == 0)
        {
            HeirloomDatabase.CurrentSkinIndex = 0;
            ModSettingsDrawer.RefreshSkinRow();
            return;
        }
        int clamped = Mathf.Clamp(idx, 0, h.Skins.Length - 1);
        HeirloomDatabase.CurrentSkinIndex = clamped;
        Log?.LogInfo($"[Karambit] skin {h.Id} index={clamped} id={h.Skins[clamped].Id}");
        if (skinSetting != null && Mathf.RoundToInt(skinSetting.currentValue) != clamped)
            skinSetting.currentValue = clamped;
        if (KarambitView.Instance != null) KarambitView.Instance.ReloadForHeirloom();
        else Assets.ApplySkin();
    }

    static void SelectArm(int idx)
    {
        ArmDatabase.CurrentIndex = Mathf.Clamp(idx, 0, ArmDatabase.Ids.Length - 1);
        if (KarambitView.Instance != null) KarambitView.Instance.ReloadForHeirloom();
        else Assets.ClearMaterialCache();
    }

    internal static void RefreshDynamicOptions()
    {
        HeirloomDatabase.RebuildHeirloomAlternatives(heirloomSetting);
        HeirloomDatabase.RebuildSkinAlternatives(skinSetting);
    }

    static void InitHeirloomSettings()
    {
        EnsureWraithSet();
        ApplyHeirloomSet(HeirloomDatabase.Current.Id);
    }

    static void InitKatarSettings()
    {
        InitKatarSetting(katarBaseSetting, KatarDatabase.KeyBase, 0);
        InitKatarSetting(katarThemeSetting, KatarDatabase.KeyTheme, 1);
        InitKatarSetting(katarGripSetting, KatarDatabase.KeyGrip, KatarDatabase.LegacyGrip(KatarDatabase.BaseIndex, KatarDatabase.ThemeIndex));
        InitKatarSetting(katarGripColorSetting, KatarDatabase.KeyGripColor, KatarDatabase.ThemeIndex == 0 ? 0 : 1);
        InitKatarSetting(katarPowerSetting, KatarDatabase.KeyPower, 1);
        InitKatarSetting(katarEffectSetting, KatarDatabase.KeyEffect, 1);
    }

    static void InitKatarSetting(PlayerSetting setting, string key, int fallback)
    {
        int value = Mathf.RoundToInt(PlayerPrefs.GetFloat("PlayerSetting_" + key, fallback));
        value = Mathf.Clamp(value, 0, KatarDatabase.LabelsFor(key).Length - 1);
        KatarDatabase.SetIndex(key, value);
        if (setting != null) setting.currentValue = value;
    }

    static PlayerSetting KatarSetting(string key)
    {
        switch (key)
        {
            case KatarDatabase.KeyBase: return katarBaseSetting;
            case KatarDatabase.KeyGrip: return katarGripSetting;
            case KatarDatabase.KeyGripColor: return katarGripColorSetting;
            case KatarDatabase.KeyTheme: return katarThemeSetting;
            case KatarDatabase.KeyPower: return katarPowerSetting;
            case KatarDatabase.KeyEffect: return katarEffectSetting;
            default: return null;
        }
    }

    static void SelectKatarPart(string key, int idx)
    {
        int clamped = Mathf.Clamp(idx, 0, KatarDatabase.LabelsFor(key).Length - 1);
        bool changed = KatarDatabase.IndexFor(key) != clamped;
        KatarDatabase.SetIndex(key, clamped);
        var setting = KatarSetting(key);
        if (setting != null) setting.currentValue = clamped;
        PlayerPrefs.SetFloat("PlayerSetting_" + key, clamped);
        PlayerPrefs.Save();
        if (key == KatarDatabase.KeyEffect)
        {
            if (changed && HeirloomDatabase.Current.Id == KatarDatabase.Id)
                previewActivation = clamped != 0 && OptionsScreen.Instance != null && OptionsScreen.Instance.IsShown;
            return;
        }
        if (HeirloomDatabase.Current.Id == KatarDatabase.Id)
        {
            if (KarambitView.Instance != null) KarambitView.Instance.ReloadForHeirloom();
            else Assets.ClearMaterialCache();
        }
    }

    static void EnsureWraithSet()
    {
        if (PlayerPrefs.HasKey(SetKey("wraith_kunai", PerHeirloomKeys[0]))) return;
        for (int i = 0; i < PerHeirloomKeys.Length; i++)
        {
            string key = PerHeirloomKeys[i];
            PlayerPrefs.SetFloat(SetKey("wraith_kunai", key), PlayerPrefs.GetFloat("PlayerSetting_" + key, FieldValue(key)));
        }
    }

    static void EnsureHeirloomSet(string id)
    {
        EnsureWraithSet();
        if (id == "wraith_kunai" || PlayerPrefs.HasKey(SetKey(id, PerHeirloomKeys[0]))) return;
        for (int i = 0; i < PerHeirloomKeys.Length; i++)
            PlayerPrefs.SetFloat(SetKey(id, PerHeirloomKeys[i]), PlayerPrefs.GetFloat(SetKey("wraith_kunai", PerHeirloomKeys[i])));
    }

    static void ApplyHeirloomSet(string id)
    {
        EnsureHeirloomSet(id);
        applyingSettings = true;
        try
        {
            ModelScale = ApplySetValue(id, "Karambit_Scale", scaleSetting);
            OffX = ApplySetValue(id, "Karambit_OffsetX", offsetXSetting);
            OffY = ApplySetValue(id, "Karambit_OffsetY", offsetYSetting);
            OffZ = ApplySetValue(id, "Karambit_OffsetZ", offsetZSetting);
            FadeTime = ApplySetValue(id, "Karambit_FadeTime", fadeSetting);
            BladeGlow = ApplySetValue(id, "Karambit_BladeGlow", glowSetting);
            Assets.GlowDirty = true;
            activeSetId = id;
        }
        finally { applyingSettings = false; }
    }

    static float ApplySetValue(string id, string key, PlayerSetting setting)
    {
        float v = PlayerPrefs.GetFloat(SetKey(id, key));
        if (setting != null) setting.currentValue = v;
        PlayerPrefs.SetFloat("PlayerSetting_" + key, v);
        return v;
    }

    static void SaveHeirloomSetting(string key, float value)
    {
        if (applyingSettings) return;
        string id = activeSetId ?? "wraith_kunai";
        EnsureHeirloomSet(id);
        PlayerPrefs.SetFloat(SetKey(id, key), value);
        PlayerPrefs.SetFloat("PlayerSetting_" + key, value);
    }

    static void SaveCurrentHeirloomSet()
    {
        if (string.IsNullOrEmpty(activeSetId)) return;
        EnsureHeirloomSet(activeSetId);
        for (int i = 0; i < PerHeirloomKeys.Length; i++)
            PlayerPrefs.SetFloat(SetKey(activeSetId, PerHeirloomKeys[i]), FieldValue(PerHeirloomKeys[i]));
    }

    static string SetKey(string id, string key)
    {
        return SetPrefix + id + "." + key;
    }

    static float FieldValue(string key)
    {
        switch (key)
        {
            case "Karambit_Scale": return ModelScale;
            case "Karambit_OffsetX": return OffX;
            case "Karambit_OffsetY": return OffY;
            case "Karambit_OffsetZ": return OffZ;
            case "Karambit_FadeTime": return FadeTime;
            case "Karambit_BladeGlow": return BladeGlow;
            default: return 0f;
        }
    }

    void RegisterInlineKeyBind(Type reg, object cat, string name, string label, KeyCode defaultKey, Action<KeyCode> onChanged, int order, string tooltip)
    {
        var asm = reg.Assembly;
        var mgr = asm.GetType("SulfurOptionsScreenSettings.ModKeyBindingManager", false);
        var register = mgr?.GetMethod("Register", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string), typeof(string), typeof(string), typeof(KeyCode), typeof(Action<KeyCode>) }, null);
        if (register == null) throw new MissingMethodException("ModKeyBindingManager.Register");
        register.Invoke(null, new object[] { "SulfurKarambit", name, label, defaultKey, onChanged });

        var defType = reg.GetNestedType("OptionDefinition", BindingFlags.NonPublic | BindingFlags.Public);
        if (defType == null) throw new MissingMemberException("OptionDefinition");
        var def = Activator.CreateInstance(defType, true);
        defType.GetField("Name").SetValue(def, name);
        defType.GetField("Category").SetValue(def, cat);
        defType.GetField("HasCategory").SetValue(def, true);
        defType.GetField("Label").SetValue(def, label);
        defType.GetField("Tooltip").SetValue(def, tooltip);
        defType.GetField("OwnerMod").SetValue(def, "SulfurKarambit");
        defType.GetField("Kind").SetValue(def, Enum.Parse(defType.GetField("Kind").FieldType, "KeyBind"));
        defType.GetField("Type").SetValue(def, Enum.Parse(defType.GetField("Type").FieldType, "Button"));
        defType.GetField("OrderPriority").SetValue(def, order);
        var add = reg.GetMethod("AddDefinition", BindingFlags.NonPublic | BindingFlags.Static);
        if (add == null) throw new MissingMethodException("AddDefinition");
        add.Invoke(null, new[] { def });
    }
}

[HarmonyPatch(typeof(InputReader), "Configure")]
static class PatchInputReaderConfigure
{
    static void Postfix(InputReader __instance, int playerIndex)
    {
        try
        {
            var prop = typeof(InputReader).GetProperty("inputActions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var asset = prop?.GetValue(__instance) as PerfectRandom.Sulfur.Gameplay.Input.PlayerInputActions;
            if (asset == null) return;
            var onFoot = asset.OnFoot;
            string[] oldKeys = { "3", "4", "5" };
            string[] newKeys = { "4", "5", "6" };
            var actions = new[] { onFoot.Slot3, onFoot.Slot4, onFoot.Slot5 };
            bool changed = false;
            for (int a = 0; a < actions.Length; a++)
            {
                var act = actions[a];
                for (int b = 0; b < act.bindings.Count; b++)
                {
                    var binding = act.bindings[b];
                    if (binding.isComposite) continue;
                    if (binding.effectivePath == "<Keyboard>/" + oldKeys[a])
                    {
                        act.ApplyBindingOverride(b, "<Keyboard>/" + newKeys[a]);
                        changed = true;
                    }
                }
            }
            if (changed)
            {
                PlayerPrefs.SetString(InputReader.GetRebindsKey(playerIndex), asset.asset.SaveBindingOverridesAsJson());
                PlayerPrefs.Save();
                Plugin.Log?.LogInfo("[Karambit] remapped item hotkeys Slot3/4/5 -> 4/5/6");
            }
        }
        catch (Exception e)
        {
            Plugin.Log?.LogWarning("[Karambit] remap hotkeys failed: " + e);
        }
    }
}

[HarmonyPatch(typeof(GameManager), "LoadEquipmentData")]
static class PatchLoadEquipmentData
{
    static void Postfix()
    {
        Plugin.PendingAutoEquip = true;
        Plugin.EquipmentLoaded = true;
        var gm = GameManager.Instance;
        if (gm != null && gm.EquipmentManager != null)
        {
            var slot = gm.EquipmentManager.weaponCurrentSlot;
            if (slot != InventorySlot.None && slot != InventorySlot.Gadget0) Plugin.lastSlot = slot;
        }
    }
}

[HarmonyPatch(typeof(EquipmentManager), "SelectLastUsedWeapon")]
static class PatchSelectLastUsedWeapon
{
    static bool Prefix()
    {
        try
        {
            var gm = GameManager.Instance;
            var view = KarambitView.Instance;
            if (!Plugin.Enabled || gm == null || view == null) return true;
            if (MeleeBridge.Active) return false;
            if (gm.gameState != GameState.Running || Cursor.visible) return true;
            if (view.Active)
            {
                if (!view.IsAttacking)
                {
                    Plugin.Deactivate(gm, view);
                    var eq = gm.EquipmentManager;
                    return eq == null || eq.weaponCurrentSlot == InventorySlot.None;
                }
                return false;
            }
            if (Plugin.KnifeLast) { Plugin.Activate(gm, view); return false; }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("SelectLastUsedWeapon: " + e); }
        return true;
    }
}

[HarmonyPatch(typeof(EquipmentManager), "PreviousWeapon")]
static class PatchPreviousWeapon
{
    static bool Prefix()
    {
        try
        {
            var gm = GameManager.Instance;
            var view = KarambitView.Instance;
            if (!Plugin.Enabled || gm == null || view == null) return true;
            if (gm.gameState != GameState.Running || Cursor.visible) return true;
            if (view.Active)
            {
                if (!view.IsAttacking)
                {
                    Plugin.Deactivate(gm, view);
                    var eq = gm.EquipmentManager;
                    return eq == null || eq.weaponCurrentSlot == InventorySlot.None;
                }
                return false;
            }
            if (Plugin.KnifeLast) { Plugin.Activate(gm, view); return false; }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("PreviousWeapon: " + e); }
        return true;
    }
}

[HarmonyPatch(typeof(EquipmentManager), "ChangeWeapon")]
static class PatchChangeWeapon
{
    static bool Prefix(InventorySlot inventorySlot)
    {
        var view = KarambitView.Instance;
        if (view != null && view.Active && inventorySlot != InventorySlot.None)
        {
            // ChargeBasicMeleeRoutine switches to the native basic-melee
            // weapon while our view is active.  OnMeleeDone needs to restore
            // the cached slot while the bridge is still marked active.
            if (inventorySlot == InventorySlot.BasicMelee || MeleeBridge.Active) return true;
            return false;
        }
        return true;
    }
}

[HarmonyPatch]
static class PatchInputWeaponSwitch
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        var t = typeof(InputReader);
        foreach (var n in new[] { "SelectSlot1", "SelectSlot2", "SelectSlot3", "SelectSlot4", "SelectSlot5", "SelectNextSlot", "SelectByScroll" })
        {
            var m = AccessTools.Method(t, n);
            if (m != null) yield return m;
        }
    }

    static bool Prefix()
    {
        if (Plugin.TestMode) return false;
        if (Plugin.KeyPressed(Plugin.ToggleKey)) return false;
        if (MeleeBridge.Active) return false;
        var v = KarambitView.Instance;
        if (v != null && v.Active)
        {
            var gm = GameManager.Instance;
            if (gm != null && !v.IsAttacking)
            {
                Plugin.Deactivate(gm, v);
                var eq = gm.EquipmentManager;
                return eq == null || eq.weaponCurrentSlot == InventorySlot.None;
            }
            return false;
        }
        return true;
    }
}

[HarmonyPatch(typeof(EquipmentManager), "PullTrigger")]
static class PatchPullTrigger
{
    static bool Prefix()
    {
        var v = KarambitView.Instance;
        return v == null || !v.Active;
    }
}

[HarmonyPatch(typeof(EquipmentManager), "HandleAimInput")]
static class PatchHandleAimInput
{
    static bool Prefix()
    {
        var v = KarambitView.Instance;
        return v == null || !v.Active;
    }
}

[HarmonyPatch(typeof(EquipmentManager), "HandleMeleeInput")]
static class PatchHandleMeleeInput
{
    static bool Prefix(EquipmentManager __instance, bool holdingMeleeAction)
    {
        var v = KarambitView.Instance;
        if (!Plugin.Enabled || v == null)
        {
            MeleeBridge.ResetInput(holdingMeleeAction);
            return true;
        }
        MeleeBridge.HandleInput(__instance, holdingMeleeAction);
        return false;
    }
}
