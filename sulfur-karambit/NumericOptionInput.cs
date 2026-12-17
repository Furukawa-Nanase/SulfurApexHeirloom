using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using PerfectRandom.Sulfur.Core;
using PerfectRandom.Sulfur.Core.Input;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SulfurKarambit;

public class NumericOptionInput : MonoBehaviour
{
    static readonly FieldInfo SliderField = typeof(OptionsScreenOption).GetField("slider", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo ValueField = typeof(OptionsScreenOption).GetField("sliderValueText", BindingFlags.Instance | BindingFlags.NonPublic);

    Slider slider;
    TextMeshProUGUI valueText;
    PlayerSetting setting;
    bool editing;
    string buffer;
    InputActionMap uiMap;
    bool uiWasEnabled;

    public void Setup(OptionsScreenOption opt, PlayerSetting s)
    {
        if (editing) EndEdit(false);
        setting = s;
        slider = SliderField != null ? SliderField.GetValue(opt) as Slider : null;
        valueText = ValueField != null ? ValueField.GetValue(opt) as TextMeshProUGUI : null;
    }

    void OnDisable() { if (editing) EndEdit(false); }
    void OnDestroy() { if (editing) EndEdit(false); }

    void Update()
    {
        if (slider == null || valueText == null || setting == null) return;
        var mouse = Mouse.current;
        if (!editing)
        {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                var canvas = valueText.GetComponentInParent<Canvas>();
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(valueText.rectTransform, mouse.position.ReadValue(), cam))
                    Begin();
            }
            return;
        }
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) { EndEdit(true); return; }
        if (kb.escapeKey.wasPressedThisFrame) { EndEdit(false); return; }
        if (kb.backspaceKey.wasPressedThisFrame)
        {
            if (buffer.Length > 0) buffer = buffer.Substring(0, buffer.Length - 1);
            Show();
        }
    }

    void Begin()
    {
        editing = true;
        buffer = slider.value.ToString(setting.showDecimals ? "0.##" : "0", CultureInfo.InvariantCulture);
        var kb = Keyboard.current;
        if (kb != null) kb.onTextInput += OnText;
        try
        {
            var gm = GameManager.Instance;
            var reader = gm != null ? gm.InputReader : null;
            var acts = reader != null ? reader.inputActions : null;
            if (acts != null)
            {
                uiMap = acts.UI.Get();
                if (uiMap != null)
                {
                    uiWasEnabled = uiMap.enabled;
                    uiMap.Disable();
                }
            }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("NumericOptionInput: " + e.Message); }
        Show();
    }

    void EndEdit(bool commit)
    {
        if (!editing) return;
        editing = false;
        var kb = Keyboard.current;
        if (kb != null) kb.onTextInput -= OnText;
        try { if (uiMap != null && uiWasEnabled) uiMap.Enable(); } catch { }
        uiMap = null;
        if (slider == null || valueText == null)
        {
            buffer = null;
            return;
        }
        if (commit && float.TryParse(buffer, NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
        {
            float inc = setting.increments > 0f ? setting.increments : 0f;
            if (inc > 0f) v = Mathf.Round(v / inc) * inc;
            v = Mathf.Clamp(v, slider.minValue, slider.maxValue);
            slider.value = v;
        }
        valueText.text = slider.value.ToString(setting.showDecimals ? "0.##" : "0", CultureInfo.InvariantCulture);
        buffer = null;
    }

    void OnText(char c)
    {
        if (!editing || buffer == null || buffer.Length >= 12) return;
        if (char.IsDigit(c)) buffer += c;
        else if (c == '.' && !buffer.Contains(".")) buffer += buffer.Length == 0 || buffer == "-" ? "0." : ".";
        else if (c == '-' && buffer.Length == 0) buffer += "-";
        else return;
        Show();
    }

    void Show()
    {
        if (valueText != null) valueText.text = buffer + "_";
    }
}

[HarmonyPatch(typeof(OptionsScreenOption), "SetSetting")]
static class PatchOptionsScreenOptionSetSetting
{
    static void Postfix(OptionsScreenOption __instance, PlayerSetting setting)
    {
        try
        {
            if (setting == null || (int)setting.settingCategory < 9000) return;
            ModSettingsDrawer.OnOptionSet(__instance, setting);
            if (setting.settingType != PlayerSetting.SettingType.Slider) return;
            var c = __instance.GetComponent<NumericOptionInput>();
            if (c == null) c = __instance.gameObject.AddComponent<NumericOptionInput>();
            c.Setup(__instance, setting);
        }
        catch (Exception e) { Plugin.Log?.LogWarning("NumericOptionInput patch: " + e.Message); }
    }
}
