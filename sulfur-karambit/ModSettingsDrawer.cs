using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using PerfectRandom.Sulfur.Core;
using TMPro;
using UnityEngine;

namespace SulfurKarambit
{
    public static class ModSettingsDrawer
    {
        public const string HeaderHeirloom = "Karambit_GroupHeirloom";
        public const string HeaderModel = "Karambit_GroupModel";
        public const string HeaderLens = "Karambit_GroupLens";
        public const string HeaderFx = "Karambit_GroupFx";
        public const string HeaderKeys = "Karambit_GroupKeys";

        static readonly Dictionary<string, string> HeaderLabels = new Dictionary<string, string>
        {
            { HeaderHeirloom, "传家宝" },
            { HeaderModel, "模型" },
            { HeaderLens, "镜头" },
            { HeaderFx, "特效" },
            { HeaderKeys, "快捷键" }
        };

        static readonly Dictionary<string, string[]> Members = new Dictionary<string, string[]>
        {
            { HeaderHeirloom, new[] { "Karambit_Category", "Karambit_Heirloom", "Karambit_ArmV2", "Karambit_Skin", KatarDatabase.KeyBase, KatarDatabase.KeyGrip, KatarDatabase.KeyTheme, KatarDatabase.KeyGripColor, KatarDatabase.KeyPower, KatarDatabase.KeyEffect } },
            { HeaderModel, new[] { "Karambit_Scale", "Karambit_OffsetX", "Karambit_OffsetY", "Karambit_OffsetZ", "Karambit_FadeTime" } },
            { HeaderLens, new[] { "Karambit_ShakeMagnitude", "Karambit_ShakeRoughness", "Karambit_ShakeFadeIn", "Karambit_ShakeFadeOut" } },
            { HeaderFx, new[] { "Karambit_BladeGlow", TestRoom.ColorSettingName } },
            { HeaderKeys, new[] { "Karambit_ToggleKey", "Karambit_InspectKey" } }
        };

        static readonly Dictionary<string, bool> collapsed = new Dictionary<string, bool>();
        static readonly FieldInfo optionsField = typeof(OptionsScreen).GetField("options", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo settingField = typeof(OptionsScreenOption).GetField("setting", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo altTextField = typeof(OptionsScreenOption).GetField("alternativeLabelText", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly MethodInfo externalValueMethod = typeof(OptionsScreenOption).GetMethod("OnSettingValueChangedExternally", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(float) }, null);

        static OptionsScreen currentScreen;

        static bool IsCounter(string name)
        {
            return name == "Karambit_Category" || name == "Karambit_Heirloom" || name == "Karambit_ArmV2"
                || name == "Karambit_Skin" || KatarDatabase.IsKey(name) || name == TestRoom.ColorSettingName;
        }

        public static void OnOptionSet(OptionsScreenOption option, PlayerSetting setting)
        {
            if (option == null || setting == null) return;
            string name = setting.name;
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (name == "Karambit_Enabled" || name == "Karambit_AutoEquip")
            {
                if (option.gameObject.activeSelf) option.gameObject.SetActive(false);
                return;
            }
            if (HeaderLabels.ContainsKey(name))
            {
                var driver = option.GetComponent<HeaderDriver>();
                if (driver == null) driver = option.gameObject.AddComponent<HeaderDriver>();
                driver.header = name;
                return;
            }
            if (IsCounter(name))
            {
                var counter = option.GetComponent<AlternativeCounter>();
                if (counter == null) counter = option.gameObject.AddComponent<AlternativeCounter>();
                counter.Configure(option, setting);
            }
            foreach (var pair in Members)
            {
                if (Array.IndexOf(pair.Value, name) < 0) continue;
                bool isCollapsed;
                collapsed.TryGetValue(pair.Key, out isCollapsed);
                if (option.gameObject.activeSelf == isCollapsed)
                    option.gameObject.SetActive(!isCollapsed);
                break;
            }
            RefreshKatarRows();
        }

        public static void Toggle(string header)
        {
            if (!HeaderLabels.ContainsKey(header)) return;
            bool c;
            collapsed.TryGetValue(header, out c);
            collapsed[header] = !c;
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            Refresh(currentScreen);
        }

        public static void Refresh(OptionsScreen screen)
        {
            if (screen == null) return;
            currentScreen = screen;
            var options = optionsField?.GetValue(screen) as List<OptionsScreenOption>;
            if (options == null) return;

            foreach (var pair in Members)
            {
                string header = pair.Key;
                bool isCollapsed;
                collapsed.TryGetValue(header, out isCollapsed);

                OptionsScreenOption headerOption = null;
                var members = pair.Value;
                foreach (var option in options)
                {
                    if (option == null) continue;
                    var setting = settingField?.GetValue(option) as PlayerSetting;
                    string name = setting != null ? setting.name : null;
                    if (name == "Karambit_Enabled" || name == "Karambit_AutoEquip")
                    {
                        if (option.gameObject.activeSelf) option.gameObject.SetActive(false);
                        continue;
                    }
                    if (name == header)
                    {
                        headerOption = option;
                        continue;
                    }
                    if (IsCounter(name))
                    {
                        var counter = option.GetComponent<AlternativeCounter>();
                        if (counter == null) counter = option.gameObject.AddComponent<AlternativeCounter>();
                        counter.Configure(option, setting);
                    }
                    if (name == null) continue;
                    for (int i = 0; i < members.Length; i++)
                    {
                        if (members[i] == name)
                        {
                            if (option.gameObject.activeSelf == isCollapsed)
                                option.gameObject.SetActive(!isCollapsed);
                            break;
                        }
                    }
                }
                if (headerOption != null)
                {
                    headerOption.onButtonPressed = () => Toggle(header);
                    headerOption.SetLabel(HeaderLabels[header] + "  ⇅");
                }
            }
            Plugin.RefreshDynamicOptions();
            RefreshHeirloomRow();
            RefreshSkinRow();
            RefreshValueRows();
        }

        public static void RefreshSettingRow(string settingName)
        {
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (currentScreen == null) return;
            var options = optionsField?.GetValue(currentScreen) as List<OptionsScreenOption>;
            if (options == null) return;
            foreach (var option in options)
            {
                if (option == null) continue;
                var setting = settingField?.GetValue(option) as PlayerSetting;
                if (setting == null || setting.name != settingName) continue;
                externalValueMethod?.Invoke(option, new object[] { setting.currentValue });
            }
        }

        public static void RefreshHeirloomRow()
        {
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (currentScreen == null) return;
            var options = optionsField?.GetValue(currentScreen) as List<OptionsScreenOption>;
            if (options == null) return;
            foreach (var option in options)
            {
                if (option == null) continue;
                var setting = settingField?.GetValue(option) as PlayerSetting;
                if (setting == null || setting.name != "Karambit_Heirloom") continue;
                externalValueMethod?.Invoke(option, new object[] { setting.currentValue });
            }
        }

        public static void RefreshValueRows()
        {
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (currentScreen == null) return;
            var options = optionsField?.GetValue(currentScreen) as List<OptionsScreenOption>;
            if (options == null) return;
            foreach (var option in options)
            {
                if (option == null) continue;
                var setting = settingField?.GetValue(option) as PlayerSetting;
                if (setting == null || Array.IndexOf(Plugin.PerHeirloomKeys, setting.name) < 0) continue;
                externalValueMethod?.Invoke(option, new object[] { setting.currentValue });
            }
        }

        // 让“换色”行跟随当前传家宝：有换色则可选，无换色则灰显并显示 null。
        public static void RefreshSkinRow()
        {
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (currentScreen == null) return;
            var options = optionsField?.GetValue(currentScreen) as List<OptionsScreenOption>;
            if (options == null) return;
            var h = HeirloomDatabase.Current;
            bool has = h.HasSkins;
            int index = has ? Mathf.Clamp((int)HeirloomDatabase.CurrentSkinIndex, 0, h.Skins.Length - 1) : 0;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var inactiveField = typeof(OptionsScreenOption).GetField("isInactive", flags);
            var canvasField = typeof(OptionsScreenOption).GetField("canvasGroup", flags);
            var currentField = typeof(OptionsScreenOption).GetField("currentValueFloat", flags);
            foreach (var option in options)
            {
                if (option == null) continue;
                var setting = settingField?.GetValue(option) as PlayerSetting;
                if (setting == null || setting.name != "Karambit_Skin") continue;
                if (inactiveField != null) inactiveField.SetValue(option, !has);
                var canvas = canvasField?.GetValue(option) as CanvasGroup;
                if (canvas != null) canvas.alpha = has ? 1f : 0.5f;
                if (currentField != null) currentField.SetValue(option, (float)index);
            }
            RefreshKatarRows();
        }

        // 选中钴蓝匕首时显示零件行并隐藏换色行；其他传家宝反之。
        public static void RefreshKatarRows()
        {
            if (currentScreen == null) currentScreen = OptionsScreen.Instance;
            if (currentScreen == null) return;
            var options = optionsField?.GetValue(currentScreen) as List<OptionsScreenOption>;
            if (options == null) return;
            bool katar = HeirloomDatabase.Current.Id == KatarDatabase.Id;
            bool isCollapsed;
            collapsed.TryGetValue(HeaderHeirloom, out isCollapsed);
            foreach (var option in options)
            {
                if (option == null) continue;
                var setting = settingField?.GetValue(option) as PlayerSetting;
                if (setting == null) continue;
                bool isSkin = setting.name == "Karambit_Skin";
                bool isKatar = KatarDatabase.IsKey(setting.name);
                if (!isSkin && !isKatar) continue;
                bool shouldShow = !isCollapsed && (isSkin ? !katar : katar);
                if (option.gameObject.activeSelf != shouldShow) option.gameObject.SetActive(shouldShow);
                if (shouldShow) externalValueMethod?.Invoke(option, new object[] { setting.currentValue });
            }
        }

        public static TextMeshProUGUI GetAlternativeText(OptionsScreenOption option)
        {
            return altTextField?.GetValue(option) as TextMeshProUGUI;
        }

        public static string GetHeaderLabel(string header)
        {
            return HeaderLabels.TryGetValue(header, out var label) ? label + "  ⇅" : header;
        }
    }

    internal sealed class HeaderDriver : MonoBehaviour
    {
        static readonly FieldInfo labelField = typeof(OptionsScreenOption).GetField("optionLabelText", BindingFlags.Instance | BindingFlags.NonPublic);
        public string header;
        OptionsScreenOption option;
        TextMeshProUGUI label;

        void Awake()
        {
            option = GetComponent<OptionsScreenOption>();
            label = labelField != null ? labelField.GetValue(option) as TextMeshProUGUI : null;
            if (label == null) label = GetComponentInChildren<TextMeshProUGUI>();
            if (option != null) option.onButtonPressed = () => ModSettingsDrawer.Toggle(header);
        }

        void LateUpdate()
        {
            if (option == null || label == null || header == null) return;
            string target = ModSettingsDrawer.GetHeaderLabel(header);
            if (label.text != target) label.text = target;
            if (option.onButtonPressed == null) option.onButtonPressed = () => ModSettingsDrawer.Toggle(header);
        }
    }

    internal sealed class AlternativeCounter : MonoBehaviour
    {
        OptionsScreenOption option;
        string settingName;

        public void Configure(OptionsScreenOption opt, PlayerSetting setting)
        {
            option = opt;
            settingName = setting != null ? setting.name : null;
        }

        void LateUpdate()
        {
            if (option == null || settingName == null) return;
            var altText = ModSettingsDrawer.GetAlternativeText(option);
            if (altText == null) return;
            string label;
            int index, total;
            if (settingName == "Karambit_Category")
            {
                total = HeirloomDatabase.Categories.Length;
                index = Mathf.Clamp(HeirloomDatabase.CurrentCategoryIndex, 0, total - 1);
                label = HeirloomDatabase.Categories[index];
            }
            else if (settingName == "Karambit_ArmV2")
            {
                total = ArmDatabase.Ids.Length;
                index = Mathf.Clamp(ArmDatabase.CurrentIndex, 0, total - 1);
                label = ArmDatabase.Labels[index];
            }
            else if (settingName == "Karambit_Heirloom")
            {
                total = HeirloomDatabase.CategoryCount(HeirloomDatabase.CurrentCategoryIndex);
                index = Mathf.Clamp(HeirloomDatabase.CategoryLocalIndex(HeirloomDatabase.CurrentHeirloomIndex), 0, Mathf.Max(0, total - 1));
                label = HeirloomDatabase.Current.Label;
            }
            else if (KatarDatabase.IsKey(settingName))
            {
                var labels = KatarDatabase.LabelsFor(settingName);
                total = labels.Length;
                index = Mathf.Clamp(KatarDatabase.IndexFor(settingName), 0, total - 1);
                label = labels[index];
            }
            else if (settingName == TestRoom.ColorSettingName)
            {
                total = TestRoom.ColorLabels.Length;
                index = Mathf.Clamp(TestRoom.SelectedColorIndex, 0, total - 1);
                label = TestRoom.ColorLabels[index];
            }
            else
            {
                var h = HeirloomDatabase.Current;
                if (!h.HasSkins)
                {
                    label = "null";
                    index = 0;
                    total = 1;
                }
                else
                {
                    total = h.Skins.Length;
                    index = Mathf.Clamp(HeirloomDatabase.CurrentSkinIndex, 0, total - 1);
                    label = h.Skins[index].Label;
                }
            }
            string text = (settingName == "Karambit_Skin" && !HeirloomDatabase.Current.HasSkins)
                ? "null"
                : label + "  " + (index + 1) + "/" + total;
            if (altText.text != text) altText.text = text;
        }
    }

    [HarmonyPatch(typeof(OptionsScreen), nameof(OptionsScreen.SetCategory))]
    internal static class PatchOptionsSetCategory
    {
        static void Postfix(OptionsScreen __instance)
        {
            try
            {
                ModSettingsDrawer.Refresh(__instance);
            }
            catch (Exception)
            {
            }
        }
    }
}
