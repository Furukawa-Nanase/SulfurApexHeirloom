using PerfectRandom.Sulfur.Core;
using UnityEngine;

namespace SulfurKarambit
{
    // 各特效材质在换色方案下的无光照颜色系数（对应 GMod VMT 的 $color2）。
    public sealed class HeirloomFx
    {
        public Color HoloCore;
        public Color HoloTech;
        public Color Plasma;
        public Color Smear;
    }

    // 一个传家宝的单个换色方案。
    public sealed class HeirloomSkin
    {
        public readonly string Id;
        public readonly string Label;
        public readonly string ColTex;
        public readonly string IlmTex;
        public readonly string HoloTex;
        // ilm 自发光叠加系数，对应 GMod VMT 的 selfillumtint。
        public readonly Color GlowTint;
        // 全息/能量特效的基础色（0..1）。
        public readonly Color Accent;
        public readonly HeirloomFx Fx;

        public HeirloomSkin(string id, string label, string colTex, string ilmTex, string holoTex, Color glowTint, Color accent, HeirloomFx fx)
        {
            Id = id;
            Label = label;
            ColTex = colTex;
            IlmTex = ilmTex;
            HoloTex = holoTex;
            GlowTint = glowTint;
            Accent = accent;
            Fx = fx;
        }
    }

    // 一个传家宝；Skins 为空表示该传家宝没有换色选项。
    public sealed class HeirloomDef
    {
        public readonly string Id;
        public readonly string Label;
        public readonly HeirloomSkin[] Skins;

        public HeirloomDef(string id, string label, HeirloomSkin[] skins)
        {
            Id = id;
            Label = label;
            Skins = skins ?? new HeirloomSkin[0];
        }

        public bool HasSkins => Skins.Length > 0;

        public string[] SkinLabels()
        {
            if (Skins.Length == 0) return new[] { "null" };
            var labels = new string[Skins.Length];
            for (int i = 0; i < Skins.Length; i++) labels[i] = Skins[i].Label;
            return labels;
        }
    }

    public static class HeirloomDatabase
    {
        static float C255(float v) => v / 255f;

        static HeirloomFx Fx(float cr, float cg, float cb, float tr, float tg, float tb,
            float pr, float pg, float pb, float sr, float sg, float sb)
        {
            return new HeirloomFx
            {
                HoloCore = new Color(cr, cg, cb),
                HoloTech = new Color(tr, tg, tb),
                Plasma = new Color(pr, pg, pb),
                Smear = new Color(sr, sg, sb)
            };
        }

        public static readonly HeirloomDef[] All =
        {
            new HeirloomDef("raptors_claw", "猛禽之爪", new[]
            {
                new HeirloomSkin("base", "原版粉红",
                    "karambit_main_col", "karambit_main_ilm", "karambit_holo_ilm",
                    new Color(2.20f, 0.39f, 0.79f), new Color(C255(255f), C255(45f), C255(92f)),
                    Fx(2.00f, 0.09f, 0.32f, 2.60f, 0.11f, 0.41f, 2.20f, 0.10f, 0.35f, 1.00f, 0.18f, 0.36f)),
                new HeirloomSkin("rt01", "黄金",
                    "karambit_main_rt01_col", "karambit_main_rt01_ilm", "karambit_holo_rt01_ilm",
                    new Color(2.20f, 1.65f, 0.00f), new Color(C255(255f), C255(191f), C255(0f)),
                    Fx(2.00f, 1.19f, 0.00f, 2.60f, 1.55f, 0.00f, 2.20f, 1.31f, 0.00f, 1.00f, 0.75f, 0.00f)),
                new HeirloomSkin("rt02", "橙色",
                    "karambit_main_rt02_col", "karambit_main_rt02_ilm", "karambit_holo_rt02_ilm",
                    new Color(2.20f, 0.80f, 0.00f), new Color(C255(255f), C255(93f), C255(0f)),
                    Fx(2.00f, 0.33f, 0.00f, 2.60f, 0.42f, 0.00f, 2.20f, 0.36f, 0.00f, 1.00f, 0.36f, 0.00f)),
                new HeirloomSkin("rt03", "洋红",
                    "karambit_main_rt03_col", "karambit_main_rt03_ilm", "karambit_holo_rt03_ilm",
                    new Color(2.20f, 0.00f, 1.48f), new Color(C255(255f), C255(0f), C255(172f)),
                    Fx(2.00f, 0.00f, 0.98f, 2.60f, 0.00f, 1.28f, 2.20f, 0.00f, 1.08f, 1.00f, 0.00f, 0.67f)),
                new HeirloomSkin("rt04", "冰蓝",
                    "karambit_main_rt04_col", "karambit_main_rt04_ilm", "karambit_holo_rt04_ilm",
                    new Color(1.64f, 1.91f, 2.20f), new Color(C255(190f), C255(221f), C255(255f)),
                    Fx(1.18f, 1.55f, 2.00f, 1.53f, 2.01f, 2.60f, 1.30f, 1.70f, 2.20f, 0.75f, 0.87f, 1.00f)),
                new HeirloomSkin("rt05", "青绿",
                    "karambit_main_rt05_col", "karambit_main_rt05_ilm", "karambit_holo_rt05_ilm",
                    new Color(0.00f, 2.20f, 1.80f), new Color(C255(0f), C255(255f), C255(209f)),
                    Fx(0.00f, 2.00f, 1.40f, 0.00f, 2.60f, 1.82f, 0.00f, 2.20f, 1.54f, 0.00f, 1.00f, 0.82f)),
                new HeirloomSkin("ws_violet", "紫红",
                    "karambit_main_ws_violet_col", "karambit_main_ws_violet_ilm", "karambit_holo_ws_violet_ilm",
                    new Color(2.20f, 0.69f, 0.97f), new Color(C255(255f), C255(80f), C255(113f)),
                    Fx(2.00f, 0.25f, 0.46f, 2.60f, 0.32f, 0.60f, 2.20f, 0.27f, 0.51f, 1.00f, 0.31f, 0.44f)),
                new HeirloomSkin("ws_crimson", "深红",
                    "karambit_main_ws_crimson_col", "karambit_main_ws_crimson_ilm", "karambit_holo_ws_crimson_ilm",
                    new Color(2.20f, 0.00f, 0.28f), new Color(C255(255f), C255(0f), C255(33f)),
                    Fx(2.00f, 0.00f, 0.05f, 2.60f, 0.00f, 0.07f, 2.20f, 0.00f, 0.06f, 1.00f, 0.00f, 0.13f))
            }),
            new HeirloomDef("wraith_kunai", "恶灵苦无", new[] {
                S("base", "虚空紫", 1.1f, 0.45f, 2.6f), S("rt01", "黄金", 2.2f, 1.1f, 0.35f), S("blue", "冰蓝", 0.5f, 1.2f, 2.6f) }),
            new HeirloomDef("octane_knife", "动力小子蝴蝶刀", new[] {
                S("base", "原版", 0.8f, 1.3f, 0.6f), S("rt01", "黄金", 0.35f, 0.65f, 2.2f), S("ps", "印花集", 0.9f, 0.9f, 1.1f) }),
            new HeirloomDef("revenant_scythe", "亡灵死神镰刀", new[] {
                S("base", "原版", 1.25f, 1.1f, 1.35f), S("rt01", "黄金", 2.2f, 1.6f, 0.3f) }),
            new HeirloomDef("razors_edge", "冷钢武士刀", new[] {
                S("base", "原版", 3f, 3f, 3f), S("rt01", "血月", 2.4f, 0.35f, 0.25f),
                S("rt02", "樱花", 2.4f, 1.3f, 1.8f), S("rt03", "毒液", 0.5f, 2.2f, 0.6f) }),
            new HeirloomDef("ash_nunchuck", "艾许双节棍", new HeirloomSkin[0]),
            new HeirloomDef("gibraltar_bat", "棒球棍", new[] {
                S("base", "原版", 1.5f, 1.2f, 0.8f), S("rt01", "换色1", 2.2f, 0.5f, 0.3f),
                S("rt02", "换色2", 2.2f, 1.6f, 0.4f), S("rt03", "换色3", 1.3f, 0.6f, 2.2f) }),
            new HeirloomDef("pathfinder_gloves", "探路者拳套", new[] {
                S("base", "原版", 1.2f, 1.2f, 1.2f), S("rt01", "换色1", 2.2f, 1.0f, 0.4f) }),
            new HeirloomDef("kobalt_katar", "钴蓝匕首", new HeirloomSkin[0])
        };

        static HeirloomSkin S(string id, string label, float r, float g, float b)
        {
            float m = Mathf.Max(r, Mathf.Max(g, b));
            if (m <= 0.001f) m = 1f;
            var glow = new Color(r, g, b);
            var acc = new Color(r / m, g / m, b / m, 1f);
            return new HeirloomSkin(id, label, null, null, null, glow, acc,
                new HeirloomFx { HoloCore = glow, HoloTech = glow, Plasma = glow, Smear = glow });
        }

        public static int CurrentHeirloomIndex;
        public static int CurrentSkinIndex;
        public static readonly string[] Categories = { "专属", "通用" };
        public static int CurrentCategoryIndex = 1;
        const string CategoryKey = "PlayerSetting_Karambit_Category";
        const string HeirloomKey = "PlayerSetting_Karambit_Heirloom";
        const string CategoryMigrationKey = "SulfurKarambit.HeirloomCategoryV1";

        public static HeirloomDef Current =>
            All[Mathf.Clamp(CurrentHeirloomIndex, 0, All.Length - 1)];

        public static HeirloomSkin CurrentSkin
        {
            get
            {
                var h = Current;
                if (h.Skins.Length == 0) return null;
                return h.Skins[Mathf.Clamp(CurrentSkinIndex, 0, h.Skins.Length - 1)];
            }
        }

        public static string[] HeirloomLabels()
        {
            var labels = new string[All.Length];
            for (int i = 0; i < All.Length; i++) labels[i] = All[i].Label;
            return labels;
        }

        public static bool IsUniversalId(string id)
        {
            switch (id)
            {
                case "raptors_claw":
                case "razors_edge":
                case "gibraltar_bat":
                case "kobalt_katar":
                    return true;
                default:
                    return false;
            }
        }

        public static int CategoryOf(string id) => IsUniversalId(id) ? 1 : 0;

        public static int CategoryCount(int category)
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++)
                if (CategoryOf(All[i].Id) == category) n++;
            return n;
        }

        public static int CategoryGlobalIndex(int category, int local)
        {
            int count = 0, last = -1;
            for (int i = 0; i < All.Length; i++)
            {
                if (CategoryOf(All[i].Id) != category) continue;
                last = i;
                if (count == local) return i;
                count++;
            }
            return last;
        }

        public static int CategoryLocalIndex(int globalIndex)
        {
            globalIndex = Mathf.Clamp(globalIndex, 0, All.Length - 1);
            int category = CategoryOf(All[globalIndex].Id);
            int local = 0;
            for (int i = 0; i < globalIndex; i++)
                if (CategoryOf(All[i].Id) == category) local++;
            return local;
        }

        public static string[] CurrentCategoryHeirloomLabels()
        {
            int n = CategoryCount(CurrentCategoryIndex);
            var labels = new string[n];
            int p = 0;
            for (int i = 0; i < All.Length; i++)
                if (CategoryOf(All[i].Id) == CurrentCategoryIndex) labels[p++] = All[i].Label;
            return labels;
        }

        // 把旧版“全量传家宝索引”迁移到“总分类 + 分类内索引”。
        public static void InitCategorySelection()
        {
            int saved = Mathf.RoundToInt(PlayerPrefs.GetFloat(HeirloomKey, 0f));
            int version = PlayerPrefs.GetInt(CategoryMigrationKey, 0);
            if (version == 0)
            {
                // 旧全局 7–10 已下架，11、12 分别是探路者和钴蓝匕首。
                if (saved >= 7) saved = saved == 11 || saved == 12 ? saved - 4 : 0;
                saved = Mathf.Clamp(saved, 0, All.Length - 1);
                CurrentHeirloomIndex = saved;
                CurrentCategoryIndex = CategoryOf(All[saved].Id);
                PlayerPrefs.SetInt(CategoryMigrationKey, 2);
                PlayerPrefs.SetFloat(CategoryKey, CurrentCategoryIndex);
                PlayerPrefs.SetFloat(HeirloomKey, CategoryLocalIndex(saved));
                PlayerPrefs.Save();
                return;
            }
            int category = Mathf.RoundToInt(PlayerPrefs.GetFloat(CategoryKey, 1f));
            category = Mathf.Clamp(category, 0, Categories.Length - 1);
            if (version == 1)
            {
                // 旧通用索引 3–6 回到猛禽之爪，钴蓝匕首从 7 前移到 3。
                if (category == 1 && saved >= 3)
                {
                    saved = saved == 7 ? 3 : 0;
                    PlayerPrefs.SetFloat(HeirloomKey, saved);
                }
                PlayerPrefs.SetInt(CategoryMigrationKey, 2);
                PlayerPrefs.Save();
            }
            int count = CategoryCount(category);
            CurrentCategoryIndex = category;
            CurrentHeirloomIndex = CategoryGlobalIndex(category, Mathf.Clamp(saved, 0, Mathf.Max(0, count - 1)));
        }

        // 让皮肤下拉的可选项跟随当前传家宝；无皮肤时保留一个 “null” 占位。
        public static void RebuildSkinAlternatives(PlayerSetting setting)
        {
            RebuildAlternatives(setting, Current.SkinLabels());
        }

        public static void RebuildHeirloomAlternatives(PlayerSetting setting)
        {
            RebuildAlternatives(setting, CurrentCategoryHeirloomLabels());
        }

        static void RebuildAlternatives(PlayerSetting setting, string[] labels)
        {
            if (setting == null) return;
            if (setting.alternatives == null) setting.alternatives = new System.Collections.Generic.List<PlayerSettingAlternative>();
            var alts = setting.alternatives;
            while (alts.Count > labels.Length)
            {
                var old = alts[alts.Count - 1];
                alts.RemoveAt(alts.Count - 1);
                if (old != null) Object.Destroy(old);
            }
            while (alts.Count < labels.Length)
            {
                alts.Add(ScriptableObject.CreateInstance<PlayerSettingAlternative>());
            }
            for (int i = 0; i < labels.Length; i++)
            {
                if (alts[i] == null) alts[i] = ScriptableObject.CreateInstance<PlayerSettingAlternative>();
                alts[i].name = setting.name + "_Alternative_" + i;
                alts[i].label = labels[i];
                alts[i].valueOverride = i;
            }
            setting.maxValue = labels.Length - 1;
            if (setting.currentValue > setting.maxValue) setting.currentValue = setting.maxValue;
        }
    }

    // 全局手臂选择：所有传家宝共用同一套手臂。
    public static class ArmDatabase
    {
        public static readonly string[] Ids = { "voidwalker" };
        public static readonly string[] Labels = { "虚空行者" };
        public static int CurrentIndex;

        public static string CurrentId => Ids[Mathf.Clamp(CurrentIndex, 0, Ids.Length - 1)];
        public static string CurrentLabel => Labels[Mathf.Clamp(CurrentIndex, 0, Labels.Length - 1)];
    }

    // 旧 Theme 存档继续用于刀身配色。刀柄只有基础和专属两套贴图。
    public static class KatarDatabase
    {
        public const string Id = "kobalt_katar";
        public const string KeyBase = "Karambit_KatarBase";
        public const string KeyTheme = "Karambit_KatarTheme";
        public const string KeyGrip = "Karambit_KatarGrip";
        public const string KeyGripColor = "Karambit_KatarGripColor";
        public const string KeyPower = "Karambit_KatarPower";
        public const string KeyEffect = "Karambit_KatarEffect";

        public static readonly string[] BaseLabels = { "Cobalt", "Electrum", "Gladius", "Rhodium", "Molten", "Nitride" };
        public static readonly string[] ThemeLabels = { "基础色", "Cobalt", "Electrum", "Gladius", "Rhodium", "Molten", "Nitride" };
        public static readonly string[] GripColors = { "基础色", "专属色" };
        public static readonly string[] PowerLabels = { "无光源", "钴蓝", "青绿", "金黄", "白金", "熔橙", "紫色" };
        public static readonly string[] EffectLabels = { "关闭", "蓝色电弧", "青绿双环", "金色星芒", "白金光轮", "熔火喷流", "紫色旋涡" };
        public static readonly string[] Keys = { KeyBase, KeyGrip, KeyTheme, KeyGripColor, KeyPower, KeyEffect };
        public static readonly string[] SetIds = { "mob", "stech", "hisoc", "steam", "death", "celes" };
        public static string BaseSetId => SetIds[Mathf.Clamp(BaseIndex, 0, SetIds.Length - 1)];
        public static string GripSetId => SetIds[GripIndex];
        public static int GripTheme => GripColorIndex == 0 ? 0 : GripIndex + 1;
        public static int LegacyGrip(int blade, int theme) => Mathf.Clamp(theme > 0 ? theme - 1 : blade, 0, SetIds.Length - 1);
        public static string PowerSetId => PowerIndex == 0 ? "base" : SetIds[Mathf.Clamp(PowerIndex - 1, 0, SetIds.Length - 1)];

        public static int BaseIndex;
        public static int GripIndex;
        public static int GripColorIndex = 1;
        public static int ThemeIndex = 1;
        public static int PowerIndex = 1;
        public static int EffectIndex = 1;

        public static bool IsKey(string key) => System.Array.IndexOf(Keys, key) >= 0;

        public static string[] LabelsFor(string key)
        {
            switch (key)
            {
                case KeyBase: return BaseLabels;
                case KeyGrip: return BaseLabels;
                case KeyGripColor: return GripColors;
                case KeyTheme: return ThemeLabels;
                case KeyPower: return PowerLabels;
                case KeyEffect: return EffectLabels;
                default: return BaseLabels;
            }
        }

        public static int IndexFor(string key)
        {
            switch (key)
            {
                case KeyBase: return BaseIndex;
                case KeyGrip: return GripIndex;
                case KeyGripColor: return GripColorIndex;
                case KeyTheme: return ThemeIndex;
                case KeyPower: return PowerIndex;
                case KeyEffect: return EffectIndex;
                default: return 0;
            }
        }

        public static void SetIndex(string key, int index)
        {
            switch (key)
            {
                case KeyBase: BaseIndex = Mathf.Clamp(index, 0, BaseLabels.Length - 1); break;
                case KeyGrip: GripIndex = Mathf.Clamp(index, 0, BaseLabels.Length - 1); break;
                case KeyGripColor: GripColorIndex = Mathf.Clamp(index, 0, GripColors.Length - 1); break;
                case KeyTheme: ThemeIndex = Mathf.Clamp(index, 0, ThemeLabels.Length - 1); break;
                case KeyPower: PowerIndex = Mathf.Clamp(index, 0, PowerLabels.Length - 1); break;
                case KeyEffect: EffectIndex = Mathf.Clamp(index, 0, EffectLabels.Length - 1); break;
            }
        }
    }
}
