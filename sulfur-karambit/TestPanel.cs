using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using PerfectRandom.Sulfur.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SulfurKarambit;

public class TestPanel : MonoBehaviour
{
    public static TestPanel Instance;
    public bool Open;

    static class Col
    {
        public static readonly Color Gray = new Color(0.18f, 0.20f, 0.23f, 0.95f);
        public static readonly Color DarkBlue = new Color(0.11f, 0.15f, 0.22f, 0.95f);
        public static readonly Color Blue = new Color(0.16f, 0.32f, 0.55f, 0.95f);
        public static readonly Color Red = new Color(0.45f, 0.13f, 0.13f, 0.95f);
        public static readonly Color Gold = new Color(0.42f, 0.32f, 0.10f, 0.95f);
        public static readonly Color Green = new Color(0.15f, 0.35f, 0.20f, 0.95f);
        public static readonly Color Selected = new Color(0.20f, 0.48f, 0.28f, 0.98f);
    }

    static readonly string[] Cats = { "已绑定", "检视", "切出", "收起", "攻击", "待机", "抬起", "蹲伏", "跳跃", "落地", "奔跑", "换双手", "拉索", "单手技能", "其他" };
    static readonly string[] Presets = { "转刀", "静止检视", "奔跑检视", "切出", "收起", "攻击", "待机", "其他" };

    struct Entry { public string name; public float dur; }
    readonly Dictionary<string, List<Entry>> groups = new Dictionary<string, List<Entry>>();
    readonly Dictionary<string, string> tags = new Dictionary<string, string>();
    readonly List<string> customTags = new List<string>();
    readonly List<KeyValuePair<Rect, Action>> rects = new List<KeyValuePair<Rect, Action>>();
    readonly List<KeyValuePair<Rect, string>> animRects = new List<KeyValuePair<Rect, string>>();
    readonly List<KeyValuePair<Rect, string>> tagRects = new List<KeyValuePair<Rect, string>>();
    readonly Dictionary<InputActionMap, bool> savedMaps = new Dictionary<InputActionMap, bool>();
    readonly HashSet<string> selectedClips = new HashSet<string>();
    bool loop;
    string curCat;
    float scroll;
    string selectedTag = "";
    string selectedClip = "";
    string anchorClip = "";
    string boundFilter = "";
    string consoleMsg = "就绪：先在下方点选标签，再点击右侧动画。";
    bool confirmOpen;
    bool confirmUnbind;
    readonly List<string> confirmClips = new List<string>();
    string confirmTag = "";
    bool clearConfirmOpen;
    string clearConfirmLabel = "";
    readonly List<string> clearTargets = new List<string>();
    bool addOpen;
    string addText = "";
    bool renameOpen;
    string renameFrom = "";
    string renameText = "";
    bool tagMenuOpen;
    string tagMenuTag = "";
    Vector2 tagMenuPos;
    Rect tagMenuRect;
    bool imeOn;
    int openFrame;
    Rect panelRect;
    bool dragging;
    bool resizing;
    Vector2 dragOff;
    Vector2 resizeOff;
    Rect listRect;
    Font font;
    GUIStyle stText, stSmall, stHeader, stWrap, stInput;
    Vector2 mouse;

    static string FileSuffix => HeirloomDatabase.Current.Id == "raptors_claw" ? "" : "_" + HeirloomDatabase.Current.Id;
    static string TagsPath => Path.Combine(Plugin.PluginDir ?? ".", "tags" + FileSuffix + ".txt");
    static string CustomTagsPath => Path.Combine(Plugin.PluginDir ?? ".", "custom_tags" + FileSuffix + ".txt");
    static string DefaultMarkerPath => Path.Combine(Plugin.PluginDir ?? ".", "tags_default_v1" + FileSuffix + ".txt");

    public void ReloadForHeirloom()
    {
        EnsureFont();
        tags.Clear();
        customTags.Clear();
        selectedClips.Clear();
        selectedClip = "";
        anchorClip = "";
        boundFilter = "";
        curCat = null;
        LoadTags();
        LoadCustomTags();
        BuildGroups();
        ApplyDefaultTags();
        Plugin.Log?.LogInfo("[Karambit] test panel reloaded for " + HeirloomDatabase.Current.Id + ", clips=" + Assets.Clips.Count + ", tags=" + tags.Count);
    }

    public static void Ensure()
    {
        if (Instance != null) return;
        var go = new GameObject("SulfurKarambitTestPanel");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<TestPanel>();
    }

    void Awake()
    {
        Instance = this;
        EnsureFont();
        LoadTags();
        LoadCustomTags();
        BuildGroups();
        ApplyDefaultTags();
    }

    void EnsureFont()
    {
        if (font != null) return;
        try { font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" }, 14); }
        catch { }
    }

    void BuildGroups()
    {
        groups.Clear();
        Assets.EnsureLoaded();
        var names = new List<string>(Assets.Clips.Keys);
        names.Sort(StringComparer.Ordinal);
        foreach (var n in names)
        {
            string c = Classify(n);
            if (!groups.TryGetValue(c, out var list))
            {
                list = new List<Entry>();
                groups[c] = list;
            }
            list.Add(new Entry { name = n, dur = Assets.Clips[n].dur });
        }
        foreach (var cat in Cats)
        {
            if (groups.ContainsKey(cat)) { curCat = cat; break; }
        }
    }

    static string Classify(string n)
    {
        if (n.Contains("attack_idle")) return "待机";
        if (n.StartsWith("apex_inspect_")) return "检视";
        if (n == "draw" || n.StartsWith("apex_draw") || n == "apex_onehanded_draw_to_idle") return "切出";
        if (n == "holster" || n.StartsWith("apex_holster_") || n == "apex_lower" || n.StartsWith("apex_lower_")) return "收起";
        if (n.StartsWith("apex_melee") || n.StartsWith("attack_") || n == "shove") return "攻击";
        if (n == "idle" || n == "apex_menu_idle" || n.StartsWith("apex_idle")) return "待机";
        if (n.StartsWith("apex_raise")) return "抬起";
        if (n.StartsWith("apex_crouch")) return "蹲伏";
        if (n.StartsWith("apex_jump")) return "跳跃";
        if (n.StartsWith("apex_land")) return "落地";
        if (n == "sprint" || n.StartsWith("apex_sprint") || n.StartsWith("apex_onehand_sprint")) return "奔跑";
        if (n.StartsWith("apex_switch_to_twohanded")) return "换双手";
        if (n.StartsWith("apex_zipline")) return "拉索";
        if (n == "apex_onehand_ability_fire") return "单手技能";
        return "其他";
    }

    void LoadTags()
    {
        try
        {
            if (!File.Exists(TagsPath)) return;
            foreach (var line in File.ReadAllLines(TagsPath, Encoding.UTF8))
            {
                int i = line.IndexOf('\t');
                if (i > 0) tags[line.Substring(0, i)] = line.Substring(i + 1);
            }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("load tags: " + e.Message); }
    }

    static string GenericTagOf(string n)
    {
        string l = n.ToLowerInvariant();
        if (l.Contains("attack_idle")) return "待机";
        if (l.Contains("meleeraise")) return "近战后摇";
        if (l.Contains("melee") && l.Contains("jump")) return "跳跃近战";
        if (l.Contains("inspect")) return "静止检视";
        if (l.StartsWith("draw") || l.Contains("_draw") || l.Contains("onehanded_draw")) return "切出";
        if (l.Contains("holster") || l.Contains("lower")) return "收起";
        if (l.StartsWith("apex_melee") || l.StartsWith("attack") || l == "shove") return "攻击";
        if (l.Contains("land")) return "落地";
        if (l.Contains("jump")) return l.Contains("sprint") ? "奔跑跳跃" : "原地跳跃/行走跳跃";
        if (l == "idle" || l.Contains("menu_idle")) return "待机";
        if (l == "sprint" || l.Contains("sprint")) return "奔跑";
        return "其他";
    }

    static string DefaultTagOf(string n)
    {
        if (HeirloomDatabase.Current.Id != "raptors_claw") return GenericTagOf(n);
        if (n.StartsWith("apex_inspect_")) return "静止检视";
        if (n.StartsWith("apex_idle_01") || n.StartsWith("apex_idle_02") || n == "apex_idle_holo") return "转刀";
        if (n == "draw" || n.StartsWith("apex_draw") || n == "apex_onehanded_draw_to_idle") return "切出";
        if (n == "holster" || n.StartsWith("apex_holster_") || n == "apex_lower" || n.StartsWith("apex_lower_")) return "收起";
        if (n.StartsWith("apex_melee") || n.StartsWith("attack_") || n == "shove") return "攻击";
        if (n == "sprint" || n.StartsWith("apex_sprint") || n.StartsWith("apex_onehand_sprint")) return "奔跑检视";
        if (n == "idle" || n == "apex_menu_idle" || n.StartsWith("apex_idle")) return "待机";
        return "其他";
    }

    void ApplyDefaultTags()
    {
        try
        {
            if (File.Exists(DefaultMarkerPath)) return;
            bool changed = false;
            foreach (var clip in Assets.Clips.Keys)
            {
                if (!tags.ContainsKey(clip))
                {
                    tags[clip] = DefaultTagOf(clip);
                    changed = true;
                }
            }
            if (changed) SaveTags();
            File.WriteAllText(DefaultMarkerPath, "1", new UTF8Encoding(false));
            Plugin.Log?.LogInfo("[Karambit] default tags applied: " + tags.Count + " clips");
        }
        catch (Exception e) { Plugin.Log?.LogWarning("apply default tags: " + e.Message); }
    }

    List<string> BoundTags()
    {
        var result = new List<string>();
        foreach (var t in Presets) if (HasTag(t)) result.Add(t);
        foreach (var t in customTags) if (HasTag(t) && !result.Contains(t)) result.Add(t);
        foreach (var kv in tags)
            if (!result.Contains(kv.Value) && !string.IsNullOrEmpty(kv.Value)) result.Add(kv.Value);
        return result;
    }

    bool HasTag(string tag)
    {
        foreach (var kv in tags) if (kv.Value == tag) return true;
        return false;
    }

    int TagRank(string t)
    {
        int i = Array.IndexOf(Presets, t);
        if (i >= 0) return i;
        int c = customTags.IndexOf(t);
        return c >= 0 ? 100 + c : 1000;
    }

    void SaveTags()
    {
        try
        {
            var sb = new StringBuilder();
            foreach (var kv in tags) sb.Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            File.WriteAllText(TagsPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception e) { Plugin.Log?.LogWarning("save tags: " + e.Message); }
    }

    void LoadCustomTags()
    {
        try
        {
            if (!File.Exists(CustomTagsPath)) return;
            foreach (var line in File.ReadAllLines(CustomTagsPath, Encoding.UTF8))
            {
                string t = line.Trim();
                if (t.Length > 0 && !customTags.Contains(t) && Array.IndexOf(Presets, t) < 0) customTags.Add(t);
            }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("load custom tags: " + e.Message); }
    }

    void SaveCustomTags()
    {
        try
        {
            var sb = new StringBuilder();
            foreach (var t in customTags) sb.Append(t).Append('\n');
            File.WriteAllText(CustomTagsPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception e) { Plugin.Log?.LogWarning("save custom tags: " + e.Message); }
    }

    List<string> TagOptions()
    {
        var list = new List<string>(Presets);
        list.AddRange(customTags);
        return list;
    }

    void SetTag(string clip, string tag)
    {
        tag = (tag ?? "").Trim();
        if (tag.Length == 0) tags.Remove(clip);
        else tags[clip] = tag;
        SaveTags();
        Plugin.Log?.LogInfo("[Karambit] tag " + clip + " = " + tag);
    }

    string TagOf(string clip) => tags.TryGetValue(clip, out var t) ? t : "";

    List<Entry> CurrentEntries()
    {
        if (curCat == "已绑定")
        {
            var list = new List<Entry>();
            foreach (var kv in tags)
            {
                if (boundFilter.Length > 0 && kv.Value != boundFilter) continue;
                if (Assets.Clips.TryGetValue(kv.Key, out var def))
                    list.Add(new Entry { name = kv.Key, dur = def.dur });
            }
            list.Sort((a, b) =>
            {
                int c = TagRank(TagOf(a.name)).CompareTo(TagRank(TagOf(b.name)));
                return c != 0 ? c : string.Compare(a.name, b.name, StringComparison.Ordinal);
            });
            return list;
        }
        return groups.TryGetValue(curCat, out var e) ? e : new List<Entry>();
    }

    int CountOf(string cat)
    {
        if (cat == "已绑定") return tags.Count;
        return groups.TryGetValue(cat, out var e) ? e.Count : 0;
    }

    void Update()
    {
        if (!Open)
        {
            if (Plugin.TestMode && GameManager.Instance != null && GameManager.Instance.gameState == GameState.Running && !Cursor.visible)
                OpenPanel();
            return;
        }
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        bool wantIme = addOpen || renameOpen;
        if (wantIme != imeOn)
        {
            imeOn = wantIme;
            try { Keyboard.current?.SetIMEEnabled(imeOn); }
            catch (Exception e) { Plugin.Log?.LogWarning("ime: " + e.Message); }
        }
        var kb = Keyboard.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        if (addOpen)
        {
            if (esc) { CancelAddTag(); return; }
            if (enter) { SaveAddTag(); return; }
        }
        if (renameOpen)
        {
            if (esc) { CancelRenameTag(); return; }
            if (enter) { SaveRenameTag(); return; }
        }
        if (enter && clearConfirmOpen) { ConfirmClear(); return; }
        if (enter && confirmOpen) { ConfirmBinding(); return; }
        if (esc && confirmOpen) { CancelBinding(); return; }
        if (esc && clearConfirmOpen) { CancelClearConfirm(); return; }
        if (esc && tagMenuOpen) { tagMenuOpen = false; return; }
        if (esc)
        {
            Plugin.SetTestMode(false);
            return;
        }
        var m = Mouse.current;
        if (m == null) return;
        var mp = m.position.ReadValue();
        mouse = new Vector2(mp.x, Screen.height - mp.y);
        HandlePanelDrag(m);
        bool modal = addOpen || renameOpen || clearConfirmOpen || confirmOpen;
        if (!modal && Time.frameCount > openFrame && m.rightButton.wasPressedThisFrame)
        {
            string clipHit = HitAnim(mouse);
            if (clipHit != null)
            {
                tagMenuOpen = false;
                HandleAnimRightClick(clipHit);
            }
            else
            {
                string tagHit = HitTag(mouse);
                if (tagHit != null)
                {
                    tagMenuOpen = true;
                    tagMenuTag = tagHit;
                    tagMenuPos = ClampTagMenu(mouse);
                }
                else tagMenuOpen = false;
            }
            return;
        }
        float wheel = m.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f && listRect.Contains(mouse))
            scroll = Mathf.Clamp(scroll - Mathf.Sign(wheel) * 36f, 0f, MaxScroll());
        if (m.leftButton.wasPressedThisFrame && Time.frameCount > openFrame)
        {
            if (tagMenuOpen && !tagMenuRect.Contains(mouse)) tagMenuOpen = false;
            for (int i = rects.Count - 1; i >= 0; i--)
            {
                if (!rects[i].Key.Contains(mouse)) continue;
                var act = rects[i].Value;
                act?.Invoke();
                break;
            }
        }
    }

    string HitAnim(Vector2 p)
    {
        for (int i = animRects.Count - 1; i >= 0; i--)
            if (animRects[i].Key.Contains(p)) return animRects[i].Value;
        return null;
    }

    string HitTag(Vector2 p)
    {
        for (int i = tagRects.Count - 1; i >= 0; i--)
            if (tagRects[i].Key.Contains(p)) return tagRects[i].Value;
        return null;
    }

    static Vector2 ClampTagMenu(Vector2 p)
    {
        return new Vector2(Mathf.Clamp(p.x, 0f, Mathf.Max(0f, Screen.width - 124f)), Mathf.Clamp(p.y, 0f, Mathf.Max(0f, Screen.height - 70f)));
    }

    void HandleAnimRightClick(string clip)
    {
        if (!selectedClips.Contains(clip))
        {
            selectedClips.Clear();
            selectedClips.Add(clip);
            anchorClip = clip;
        }
        selectedClip = clip;
        var clips = OrderedSelection();
        if (clips.Count == 0) return;
        if (curCat == "已绑定")
        {
            OpenUnbindConfirm(clips);
        }
        else if (string.IsNullOrEmpty(selectedTag))
        {
            consoleMsg = "右键确认前需先在下方选择一个标签。";
        }
        else
        {
            OpenBindConfirm(clips);
        }
    }

    List<string> OrderedSelection()
    {
        var list = new List<string>();
        foreach (var e in CurrentEntries())
            if (selectedClips.Contains(e.name)) list.Add(e.name);
        return list;
    }

    void LateUpdate()
    {
        if (!Open) return;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    void HandlePanelDrag(Mouse mouseDevice)
    {
        if (confirmOpen || clearConfirmOpen || addOpen || renameOpen) { dragging = resizing = false; return; }
        float minH = 320f + (customTags.Count > 0 ? 16f + ((customTags.Count + 2) / 3) * 22f + 4f : 0f);
        float minW = 480f;
        if (panelRect.width < 10f || panelRect.height < 10f)
            panelRect = new Rect(10f, 10f, Mathf.Min(500f, Screen.width - 20f), Mathf.Min(Screen.height - 20f, 700f));
        panelRect.width = Mathf.Clamp(panelRect.width, minW, Mathf.Max(minW, Screen.width - panelRect.x));
        panelRect.height = Mathf.Clamp(panelRect.height, minH, Mathf.Max(minH, Screen.height - panelRect.y));
        var headerHit = new Rect(panelRect.x, panelRect.y, Mathf.Max(80f, panelRect.width - 300f), 32f);
        var gripHit = new Rect(panelRect.xMax - 18f, panelRect.yMax - 18f, 18f, 18f);
        if (mouseDevice.leftButton.wasPressedThisFrame && !addOpen)
        {
            if (gripHit.Contains(mouse))
            {
                resizing = true;
                resizeOff = mouse - new Vector2(panelRect.width, panelRect.height);
            }
            else if (headerHit.Contains(mouse))
            {
                dragging = true;
                dragOff = mouse - new Vector2(panelRect.x, panelRect.y);
            }
        }
        if (resizing)
        {
            if (!mouseDevice.leftButton.isPressed) resizing = false;
            else
            {
                panelRect.width = Mathf.Clamp(mouse.x - resizeOff.x, minW, Mathf.Max(minW, Screen.width - panelRect.x));
                panelRect.height = Mathf.Clamp(mouse.y - resizeOff.y, minH, Mathf.Max(minH, Screen.height - panelRect.y));
            }
        }
        else if (dragging)
        {
            if (!mouseDevice.leftButton.isPressed) dragging = false;
            else
            {
                panelRect.x = Mathf.Clamp(mouse.x - dragOff.x, 0f, Mathf.Max(0f, Screen.width - panelRect.width));
                panelRect.y = Mathf.Clamp(mouse.y - dragOff.y, 0f, Mathf.Max(0f, Screen.height - panelRect.height));
            }
        }
    }

    float MaxScroll()
    {
        var entries = CurrentEntries();
        return Mathf.Max(0f, entries.Count * 24f - listRect.height);
    }

    void OpenPanel()
    {
        Open = true;
        openFrame = Time.frameCount;
        scroll = 0f;
        selectedTag = "";
        selectedClip = "";
        anchorClip = "";
        selectedClips.Clear();
        confirmOpen = false;
        confirmUnbind = false;
        confirmClips.Clear();
        clearConfirmOpen = false;
        dragging = false;
        resizing = false;
        if (panelRect.width < 10f || panelRect.height < 10f)
            panelRect = new Rect(10f, 10f, Mathf.Min(500f, Screen.width - 20f), Mathf.Min(Screen.height - 20f, 700f));
        addOpen = false;
        addText = "";
        renameOpen = false;
        renameFrom = "";
        renameText = "";
        tagMenuOpen = false;
        tagMenuTag = "";
        consoleMsg = "就绪：先在下方点选标签，再点击右侧动画。";
        savedMaps.Clear();
        try
        {
            var ir = GameManager.Instance.InputReader;
            var ia = ir?.GetType().GetProperty("inputActions", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(ir);
            if (ia != null)
            {
                foreach (var mapName in new[] { "OnFoot", "Inventory", "FKeys", "DevTools" })
                {
                    var wrapper = ia.GetType().GetProperty(mapName)?.GetValue(ia);
                    var get = wrapper?.GetType().GetMethod("Get", Type.EmptyTypes);
                    var map = get?.Invoke(wrapper, null) as InputActionMap;
                    if (map == null) continue;
                    savedMaps[map] = map.enabled;
                    map.Disable();
                }
            }
        }
        catch (Exception e) { Plugin.Log?.LogWarning("panel disable input: " + e.Message); }
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        Plugin.Log?.LogInfo("[Karambit] test panel opened");
    }

    public void ForceClose()
    {
        if (!Open) return;
        Open = false;
        confirmOpen = false;
        clearConfirmOpen = false;
        dragging = false;
        resizing = false;
        addOpen = false;
        renameOpen = false;
        tagMenuOpen = false;
        if (imeOn)
        {
            imeOn = false;
            try { Keyboard.current?.SetIMEEnabled(false); }
            catch { }
        }
        foreach (var kv in savedMaps)
        {
            try
            {
                if (kv.Value) kv.Key.Enable();
                else kv.Key.Disable();
            }
            catch { }
        }
        savedMaps.Clear();
        var gm = GameManager.Instance;
        if (gm != null && gm.gameState == GameState.Running)
        {
            Cursor.visible = false;
            Cursor.lockState = CursorLockMode.Locked;
        }
        Plugin.Log?.LogInfo("[Karambit] test panel closed");
    }

    void OnGuiModal()
    {
        rects.Clear();
        Box(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        float mw = 380f, mh = 170f;
        Rect modal = new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
        Box(modal, new Color(0.10f, 0.12f, 0.15f, 1f));
        Label(new Rect(modal.x + 14f, modal.y + 8f, mw - 28f, 24f), confirmUnbind ? "确认取消绑定？" : "确认绑定标签？", stHeader);
        string info = confirmUnbind ? "将取消绑定动画" : "标签: " + confirmTag;
        Label(new Rect(modal.x + 14f, modal.y + 38f, mw - 28f, 20f), info, stText);
        string names = confirmClips.Count == 0 ? "" : confirmClips[0];
        if (confirmClips.Count > 1) names = confirmClips[0] + "、" + confirmClips[1] + (confirmClips.Count > 2 ? " 等" : "");
        Label(new Rect(modal.x + 14f, modal.y + 62f, mw - 28f, 20f), "动画 (" + confirmClips.Count + "): " + names, stText);
        Button(new Rect(modal.x + 20f, modal.y + 120f, 150f, 32f), confirmUnbind ? "确认取消" : "确认绑定", ConfirmBinding, confirmUnbind ? Col.Red : Col.Green);
        Button(new Rect(modal.x + mw - 170f, modal.y + 120f, 150f, 32f), "取消", CancelBinding, Col.Gray);
    }

    void OnGuiClearModal()
    {
        rects.Clear();
        Box(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        float mw = 360f, mh = 150f;
        Rect modal = new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
        Box(modal, new Color(0.10f, 0.12f, 0.15f, 1f));
        Label(new Rect(modal.x + 14f, modal.y + 8f, mw - 28f, 24f), "确认清空绑定？", stHeader);
        Label(new Rect(modal.x + 14f, modal.y + 38f, mw - 28f, 20f), "分类: " + clearConfirmLabel, stText);
        Label(new Rect(modal.x + 14f, modal.y + 62f, mw - 28f, 20f), "将删除 " + clearTargets.Count + " 个绑定", stText);
        Button(new Rect(modal.x + 20f, modal.y + 100f, 150f, 32f), "确认清空", ConfirmClear, Col.Red);
        Button(new Rect(modal.x + mw - 170f, modal.y + 100f, 150f, 32f), "取消", CancelClearConfirm, Col.Gray);
    }

    void OnGuiAddModal()
    {
        rects.Clear();
        Box(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        float mw = 380f, mh = 164f;
        Rect modal = new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
        Box(modal, new Color(0.10f, 0.12f, 0.15f, 1f));
        Label(new Rect(modal.x + 14f, modal.y + 8f, mw - 28f, 24f), "新增标签", stHeader);
        Rect field = new Rect(modal.x + 14f, modal.y + 40f, mw - 28f, 26f);
        GUI.SetNextControlName("KarambitAddField");
        addText = GUI.TextField(field, addText, 32, stInput);
        if (GUI.GetNameOfFocusedControl() != "KarambitAddField") GUI.FocusControl("KarambitAddField");
        Label(new Rect(modal.x + 14f, modal.y + 72f, mw - 28f, 18f), "支持输入法/粘贴中文 · Enter 保存 · Esc 取消", stSmall);
        Button(new Rect(modal.x + 14f, modal.y + 112f, 110f, 32f), "保存", SaveAddTag, Col.Green);
        Button(new Rect(modal.x + 130f, modal.y + 112f, 70f, 32f), "粘贴", PasteAddText, Col.Blue);
        Button(new Rect(modal.x + mw - 104f, modal.y + 112f, 90f, 32f), "取消", CancelAddTag, Col.Red);
    }

    void OnGuiRenameModal()
    {
        rects.Clear();
        Box(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f));
        float mw = 380f, mh = 164f;
        Rect modal = new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh);
        Box(modal, new Color(0.10f, 0.12f, 0.15f, 1f));
        Label(new Rect(modal.x + 14f, modal.y + 8f, mw - 28f, 24f), "重命名标签: " + renameFrom, stHeader);
        Rect field = new Rect(modal.x + 14f, modal.y + 40f, mw - 28f, 26f);
        GUI.SetNextControlName("KarambitRenameField");
        renameText = GUI.TextField(field, renameText, 32, stInput);
        if (GUI.GetNameOfFocusedControl() != "KarambitRenameField") GUI.FocusControl("KarambitRenameField");
        Label(new Rect(modal.x + 14f, modal.y + 72f, mw - 28f, 18f), "支持输入法/粘贴中文 · Enter 保存 · Esc 取消", stSmall);
        Button(new Rect(modal.x + 14f, modal.y + 112f, 110f, 32f), "保存", SaveRenameTag, Col.Green);
        Button(new Rect(modal.x + 130f, modal.y + 112f, 70f, 32f), "粘贴", PasteRenameText, Col.Blue);
        Button(new Rect(modal.x + mw - 104f, modal.y + 112f, 90f, 32f), "取消", CancelRenameTag, Col.Red);
    }

    void PasteAddText()
    {
        string s = GUIUtility.systemCopyBuffer ?? "";
        s = s.Replace("\r", "").Replace("\n", "").Replace("\t", "").Trim();
        if (s.Length == 0) return;
        if (addText.Length + s.Length > 32) s = s.Substring(0, Math.Max(0, 32 - addText.Length));
        addText += s;
    }

    void PasteRenameText()
    {
        string s = GUIUtility.systemCopyBuffer ?? "";
        s = s.Replace("\r", "").Replace("\n", "").Replace("\t", "").Trim();
        if (s.Length == 0) return;
        if (renameText.Length + s.Length > 32) s = s.Substring(0, Math.Max(0, 32 - renameText.Length));
        renameText += s;
    }

    void OnGUI()
    {
        if (!Open) return;
        EnsureFont();
        if (stText == null) InitStyles();
        rects.Clear();
        animRects.Clear();
        tagRects.Clear();
        var m = Mouse.current;
        if (m != null)
        {
            var mp = m.position.ReadValue();
            mouse = new Vector2(mp.x, Screen.height - mp.y);
        }
        Rect panel = panelRect;
        if (panel.width < 10f)
        {
            panel = new Rect(10f, 10f, Mathf.Min(500f, Screen.width - 20f), Mathf.Min(Screen.height - 20f, 700f));
            panelRect = panel;
        }
        Box(panel, new Color(0.04f, 0.05f, 0.06f, 0.90f));
        Label(new Rect(panel.x + 10f, panel.y + 5f, 200f, 24f), "猛禽之爪 · 动画测试面板", stHeader);
        Button(new Rect(panel.xMax - 286f, panel.y + 6f, 78f, 22f), "清除全部", () => OpenClearConfirm(true), Col.Red);
        Button(new Rect(panel.xMax - 204f, panel.y + 6f, 76f, 22f), "清除当前", () => OpenClearConfirm(false), Col.Red);
        Button(new Rect(panel.xMax - 124f, panel.y + 6f, 58f, 22f), "循环:" + (loop ? "开" : "关"), () => loop = !loop, loop ? Col.Green : Col.Gray);
        Button(new Rect(panel.xMax - 62f, panel.y + 6f, 56f, 22f), "关闭", () => Plugin.SetTestMode(false), Col.Red);
        Box(new Rect(panel.xMax - 14f, panel.yMax - 14f, 10f, 10f), new Color(0.55f, 0.60f, 0.68f, 0.9f));

        float catX = panel.x + 8f;
        float catW = 98f;
        float contentY = panel.y + 34f;
        float customExtra = customTags.Count > 0 ? 16f + ((customTags.Count + 2) / 3) * 22f + 4f : 0f;
        float footerH = 154f + customExtra;
        float listX = catX + catW + 6f;
        float listW = panel.xMax - 8f - listX;
        float listH = Mathf.Max(60f, panel.yMax - 8f - footerH - 6f - contentY);
        float filterH = 0f;
        if (curCat == "已绑定")
        {
            var ft = BoundTags();
            if (boundFilter.Length > 0 && !ft.Contains(boundFilter)) boundFilter = "";
            filterH = Mathf.CeilToInt((ft.Count + 1) / 4f) * 24f + 4f;
            float fbw = (listW - 4f - 6f) / 4f;
            for (int i = -1; i < ft.Count; i++)
            {
                int idx = i + 1;
                int col = idx % 4;
                int rw = idx / 4;
                string ftag = i < 0 ? "" : ft[i];
                string flabel = i < 0 ? "全部" : ftag;
                Rect fr = new Rect(listX + 2f + col * (fbw + 2f), contentY + rw * 24f, fbw, 22f);
                bool active = (i < 0 && boundFilter.Length == 0) || (i >= 0 && boundFilter == ftag);
                ButtonAt(fr, fr, flabel, () => { boundFilter = ftag; scroll = 0f; selectedClips.Clear(); anchorClip = ""; }, active ? Col.Selected : Col.Gray);
            }
        }
        listRect = new Rect(listX, contentY + filterH, listW, listH - filterH);

        int row = 0;
        foreach (var cat in Cats)
        {
            int count = CountOf(cat);
            if (count == 0 && cat != "已绑定") continue;
            var c = cat;
            Rect r = new Rect(catX, contentY + row * 25f, catW, 23f);
            Button(r, c + " (" + count + ")", () => { curCat = c; scroll = 0f; selectedClips.Clear(); anchorClip = ""; }, c == curCat ? Col.Blue : Col.Gray);
            row++;
        }

        Box(listRect, new Color(0.02f, 0.02f, 0.03f, 0.86f));
        var entries = CurrentEntries();
        if (entries.Count == 0)
        {
            Label(new Rect(listRect.x + 10f, listRect.y + 8f, listRect.width - 20f, 20f), curCat == "已绑定" ? "（还没有已绑定的动画）" : "（空）", stSmall);
        }
        else
        {
            float rowH = 24f;
            scroll = Mathf.Clamp(scroll, 0f, Mathf.Max(0f, entries.Count * rowH - listH));
            bool boundCat = curCat == "已绑定";
            float delW = boundCat ? 88f : 0f;
            GUI.BeginClip(listRect);
            for (int i = 0; i < entries.Count; i++)
            {
                float y = i * rowH - scroll;
                if (y + rowH < 0f || y > listH) continue;
                var e = entries[i];
                string clip = e.name;
                string tg = TagOf(clip);
                string label = clip + "   " + e.dur.ToString("0.00") + "s" + (tg.Length > 0 ? "   [" + tg + "]" : "");
                Rect playLocal = new Rect(2f, y + 1f, listW - delW - 2f, rowH - 2f);
                Rect playAbs = new Rect(listRect.x + playLocal.x, listRect.y + playLocal.y, playLocal.width, playLocal.height);
                ButtonAt(playLocal, playAbs, label, () => OnClipClicked(clip), selectedClips.Contains(clip) ? Col.Selected : Col.DarkBlue);
                animRects.Add(new KeyValuePair<Rect, string>(playAbs, clip));
                if (boundCat)
                {
                    Rect delLocal = new Rect(listW - delW, y + 1f, delW - 2f, rowH - 2f);
                    Rect delAbs = new Rect(listRect.x + delLocal.x, listRect.y + delLocal.y, delLocal.width, delLocal.height);
                    ButtonAt(delLocal, delAbs, "取消绑定", () => OpenUnbindConfirm(new List<string> { clip }), Col.Red);
                }
            }
            GUI.EndClip();
        }

        Rect foot = new Rect(panel.x + 8f, panel.yMax - footerH - 8f, panel.width - 16f, footerH);
        Box(foot, new Color(0.08f, 0.09f, 0.11f, 0.95f));
        float fy = foot.y + 3f;
        Label(new Rect(foot.x + 6f, fy, foot.width - 36f, 18f), "标签（左键选中，右键重命名/删除）", stSmall);
        Rect addR = new Rect(foot.x + foot.width - 30f, fy + 1f, 24f, 17f);
        ButtonAt(addR, addR, "+", OpenAddTag, Col.Blue);
        fy += 18f;
        float bw = (foot.width - 12f - 12f) / 4f;
        for (int p = 0; p < Presets.Length; p++)
        {
            int col = p % 4;
            int rw = p / 4;
            Rect br = new Rect(foot.x + 6f + col * (bw + 4f), fy + rw * 22f, bw, 20f);
            string ptxt = Presets[p];
            ButtonAt(br, br, ptxt, () => SelectTag(ptxt), ptxt == selectedTag ? Col.Selected : Col.Gray);
            tagRects.Add(new KeyValuePair<Rect, string>(br, ptxt));
        }
        fy += 44f;
        if (customTags.Count > 0)
        {
            Label(new Rect(foot.x + 6f, fy, foot.width - 12f, 16f), "自定义标签", stSmall);
            fy += 16f;
            float cw = (foot.width - 12f - 8f) / 3f;
            for (int i = 0; i < customTags.Count; i++)
            {
                int col = i % 3;
                int rw = i / 3;
                string ct = customTags[i];
                Rect tb = new Rect(foot.x + 6f + col * (cw + 4f), fy + rw * 22f, cw, 20f);
                ButtonAt(tb, tb, ct, () => SelectTag(ct), ct == selectedTag ? Col.Selected : Col.Gray);
                tagRects.Add(new KeyValuePair<Rect, string>(tb, ct));
            }
            fy += ((customTags.Count + 2) / 3) * 22f + 4f;
        }
        Rect con = new Rect(foot.x + 6f, fy, foot.width - 12f, foot.yMax - 4f - fy);
        Box(con, new Color(0.01f, 0.015f, 0.02f, 0.95f));
        Label(new Rect(con.x + 4f, con.y + 2f, con.width - 8f, 14f), "控制台", stSmall);
        Label(new Rect(con.x + 4f, con.y + 17f, con.width - 8f, con.height - 20f), consoleMsg, stWrap);

        if (addOpen) OnGuiAddModal();
        else if (renameOpen) OnGuiRenameModal();
        else if (clearConfirmOpen) OnGuiClearModal();
        else if (confirmOpen) OnGuiModal();
        else if (tagMenuOpen) OnGuiTagMenu();
    }

    void OnGuiTagMenu()
    {
        float mw = 120f, mh = 66f;
        tagMenuRect = new Rect(tagMenuPos.x, tagMenuPos.y, mw, mh);
        Box(tagMenuRect, new Color(0.08f, 0.09f, 0.11f, 0.98f));
        Button(new Rect(tagMenuRect.x + 2f, tagMenuRect.y + 2f, mw - 4f, 30f), "重命名", () => OpenRenameTag(tagMenuTag), Col.Gray);
        Rect del = new Rect(tagMenuRect.x + 2f, tagMenuRect.y + 34f, mw - 4f, 30f);
        if (Array.IndexOf(Presets, tagMenuTag) < 0)
        {
            Button(del, "删除", () => OnTagMenuDelete(tagMenuTag), Col.Red);
        }
        else
        {
            Box(del, new Color(0.12f, 0.13f, 0.15f, 0.95f));
            var old = GUI.contentColor;
            GUI.contentColor = new Color(0.48f, 0.48f, 0.48f, 1f);
            Label(del, "删除", stText);
            GUI.contentColor = old;
            rects.Add(new KeyValuePair<Rect, Action>(del, null));
        }
    }

    void InitStyles()
    {
        stText = new GUIStyle(GUI.skin.label)
        {
            font = font,
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(4, 4, 0, 0)
        };
        stText.normal.textColor = new Color(0.92f, 0.92f, 0.92f, 1f);
        stSmall = new GUIStyle(stText) { fontSize = 11 };
        stHeader = new GUIStyle(stText) { fontSize = 14, fontStyle = UnityEngine.FontStyle.Bold };
        stWrap = new GUIStyle(stSmall) { wordWrap = true, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Clip };
        stInput = new GUIStyle(GUI.skin.textField)
        {
            font = font,
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            clipping = TextClipping.Clip,
            padding = new RectOffset(4, 4, 0, 0)
        };
        stInput.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 1f);
        stInput.focused.textColor = new Color(1f, 1f, 1f, 1f);
        stInput.hover.textColor = new Color(1f, 1f, 1f, 1f);
    }

    void SelectTag(string tag)
    {
        if (selectedTag == tag)
        {
            selectedTag = "";
            consoleMsg = "已取消标签选择。\n请先点选一个标签，再点击动画。";
        }
        else
        {
            selectedTag = tag;
            consoleMsg = "已选标签: " + tag + "\n点击动画单选，或 Ctrl/Shift 多选后右键确认绑定。";
        }
    }

    void OnClipClicked(string clip)
    {
        var kb = Keyboard.current;
        bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
        bool shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        if (shift && !string.IsNullOrEmpty(anchorClip))
        {
            var all = CurrentEntries();
            int a = all.FindIndex(e => e.name == anchorClip);
            int b = all.FindIndex(e => e.name == clip);
            if (a >= 0 && b >= 0)
            {
                selectedClips.Clear();
                int lo = Mathf.Min(a, b), hi = Mathf.Max(a, b);
                for (int i = lo; i <= hi; i++) selectedClips.Add(all[i].name);
                selectedClip = clip;
                consoleMsg = "已选 " + selectedClips.Count + " 个（Ctrl 追加，Shift 区间，右键确认）";
                return;
            }
        }
        if (ctrl)
        {
            if (!selectedClips.Remove(clip)) selectedClips.Add(clip);
            anchorClip = clip;
            selectedClip = clip;
            consoleMsg = selectedClips.Count == 0 ? "已取消选择。" : "已选 " + selectedClips.Count + " 个（右键确认）";
            return;
        }
        selectedClips.Clear();
        selectedClips.Add(clip);
        anchorClip = clip;
        selectedClip = clip;
        PlayClip(clip);
        var sb = new StringBuilder();
        sb.Append("动画: ").Append(clip).Append('\n');
        if (Assets.Clips.TryGetValue(clip, out var def))
            sb.Append("状态: 时长 ").Append(def.dur.ToString("0.00")).Append("s | 帧 ").Append(def.frames)
                .Append(" | 循环 ").Append(def.loop ? "是" : "否")
                .Append(" | hit ").Append(def.hitS >= 0f ? def.hitS.ToString("0.00") + "-" + def.hitE.ToString("0.00") : "无").Append('\n');
        if (curCat != "已绑定" && !string.IsNullOrEmpty(selectedTag))
        {
            confirmTag = selectedTag;
            confirmClips.Clear();
            confirmClips.Add(clip);
            confirmUnbind = false;
            confirmOpen = true;
            sb.Append("待确认: 「").Append(selectedTag).Append("」→ ").Append(clip);
        }
        else
        {
            sb.Append(curCat == "已绑定" ? "已绑定页：Ctrl/Shift 多选后右键可批量取消绑定。" : "未选标签：先在下方点选一个标签。");
        }
        consoleMsg = sb.ToString();
    }

    void OpenBindConfirm(List<string> clips)
    {
        if (clips == null || clips.Count == 0) return;
        confirmUnbind = false;
        confirmTag = selectedTag;
        confirmClips.Clear();
        confirmClips.AddRange(clips);
        confirmOpen = true;
        tagMenuOpen = false;
    }

    void OpenUnbindConfirm(List<string> clips)
    {
        if (clips == null || clips.Count == 0) return;
        confirmUnbind = true;
        confirmClips.Clear();
        confirmClips.AddRange(clips);
        confirmOpen = true;
        tagMenuOpen = false;
    }

    void ConfirmBinding()
    {
        int n = confirmClips.Count;
        if (confirmUnbind)
        {
            int removed = 0;
            foreach (var clip in confirmClips) if (tags.Remove(clip)) removed++;
            if (removed > 0) SaveTags();
            selectedClips.Clear();
            anchorClip = "";
            selectedClip = "";
            consoleMsg = "已取消绑定 " + removed + " 个动画。";
        }
        else if (!string.IsNullOrEmpty(confirmTag))
        {
            foreach (var clip in confirmClips)
            {
                tags[clip] = confirmTag;
                Plugin.Log?.LogInfo("[Karambit] tag " + clip + " = " + confirmTag);
            }
            SaveTags();
            consoleMsg = "已绑定 " + n + " 个动画 → " + confirmTag + "\n可在左侧「已绑定」查看或取消。";
        }
        confirmOpen = false;
        confirmUnbind = false;
        confirmClips.Clear();
    }

    void CancelBinding()
    {
        consoleMsg = confirmUnbind ? "已取消批量取消绑定。" : "已取消绑定。";
        confirmOpen = false;
        confirmUnbind = false;
        confirmClips.Clear();
    }

    void OpenClearConfirm(bool all)
    {
        clearTargets.Clear();
        if (all)
        {
            clearConfirmLabel = "全部";
            clearTargets.AddRange(tags.Keys);
        }
        else if (curCat == "已绑定")
        {
            clearConfirmLabel = boundFilter.Length > 0 ? boundFilter : "已绑定（全部）";
            foreach (var kv in tags)
                if (boundFilter.Length == 0 || kv.Value == boundFilter) clearTargets.Add(kv.Key);
        }
        else
        {
            clearConfirmLabel = curCat;
            if (groups.TryGetValue(curCat, out var list))
                foreach (var e in list)
                    if (tags.ContainsKey(e.name)) clearTargets.Add(e.name);
        }
        if (clearTargets.Count == 0)
        {
            consoleMsg = "当前分类没有绑定可清除。";
            return;
        }
        clearConfirmOpen = true;
        confirmOpen = false;
        addOpen = false;
    }

    void ConfirmClear()
    {
        foreach (var clip in clearTargets) tags.Remove(clip);
        int removed = clearTargets.Count;
        if (removed > 0) SaveTags();
        consoleMsg = "已清除" + clearConfirmLabel + "的 " + removed + " 个绑定。";
        clearTargets.Clear();
        clearConfirmOpen = false;
        scroll = 0f;
    }

    void CancelClearConfirm()
    {
        clearConfirmOpen = false;
        consoleMsg = "已取消清空。";
    }

    void OpenAddTag()
    {
        addOpen = true;
        addText = "";
        confirmOpen = false;
        clearConfirmOpen = false;
        renameOpen = false;
        tagMenuOpen = false;
    }

    void CancelAddTag()
    {
        addOpen = false;
        addText = "";
        consoleMsg = "已取消新增标签。";
    }

    void SaveAddTag()
    {
        string t = addText.Trim();
        if (t.Length == 0) { addOpen = false; return; }
        if (TagExists(t))
        {
            selectedTag = t;
            addOpen = false;
            addText = "";
            consoleMsg = "标签已存在，已选中: " + t;
            return;
        }
        customTags.Add(t);
        SaveCustomTags();
        selectedTag = t;
        addOpen = false;
        addText = "";
        consoleMsg = "已新增标签: " + t + "\n下一步点击右侧动画进行绑定。";
    }

    bool TagExists(string t)
    {
        return Array.IndexOf(Presets, t) >= 0 || customTags.Contains(t) || tags.ContainsValue(t);
    }

    public string[] ClipsForTag(string tag)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(tag)) return list.ToArray();
        foreach (var kv in tags)
            if (kv.Value == tag && !string.IsNullOrEmpty(kv.Key)) list.Add(kv.Key);
        list.Sort(StringComparer.Ordinal);
        return list.ToArray();
    }

    void OpenRenameTag(string tag)
    {
        renameOpen = true;
        renameFrom = tag;
        renameText = tag;
        tagMenuOpen = false;
        confirmOpen = false;
        clearConfirmOpen = false;
        addOpen = false;
    }

    void CancelRenameTag()
    {
        renameOpen = false;
        renameFrom = "";
        renameText = "";
        consoleMsg = "已取消重命名。";
    }

    void SaveRenameTag()
    {
        string old = renameFrom;
        string t = renameText.Trim();
        if (t.Length == 0)
        {
            consoleMsg = "标签名不能为空。";
            return;
        }
        if (t != old && TagExists(t))
        {
            consoleMsg = "标签已存在: " + t;
            return;
        }
        if (t != old)
        {
            if (customTags.Contains(old)) customTags[customTags.IndexOf(old)] = t;
            else if (!customTags.Contains(t)) customTags.Add(t);
            var bound = new List<string>();
            foreach (var kv in tags) if (kv.Value == old) bound.Add(kv.Key);
            foreach (var clip in bound) tags[clip] = t;
            SaveCustomTags();
            if (bound.Count > 0) SaveTags();
            if (selectedTag == old) selectedTag = t;
            if (boundFilter == old) boundFilter = t;
            if (confirmTag == old) confirmTag = t;
        }
        renameOpen = false;
        renameFrom = "";
        renameText = "";
        consoleMsg = "已重命名标签: " + old + " → " + t;
    }

    void OnTagMenuDelete(string tag)
    {
        tagMenuOpen = false;
        if (Array.IndexOf(Presets, tag) >= 0)
        {
            consoleMsg = "内置标签不能删除。";
            return;
        }
        DeleteCustomTag(tag);
    }

    void DeleteCustomTag(string tag)
    {
        if (!customTags.Remove(tag)) return;
        if (boundFilter == tag) boundFilter = "";
        SaveCustomTags();
        int removed = 0;
        var bound = new List<string>();
        foreach (var kv in tags) if (kv.Value == tag) bound.Add(kv.Key);
        foreach (var clip in bound) { tags.Remove(clip); removed++; }
        if (removed > 0) SaveTags();
        if (selectedTag == tag) selectedTag = "";
        if (confirmTag == tag) confirmOpen = false;
        tagMenuOpen = false;
        consoleMsg = "已删除标签: " + tag + (removed > 0 ? "\n同时取消了 " + removed + " 个动画绑定。" : "");
    }

    void PlayClip(string name)
    {
        var v = KarambitView.Instance;
        if (v == null) return;
        if (v.TestPlay(name, loop)) Plugin.Log?.LogInfo("[Karambit] panel play " + name + (loop ? " (loop)" : ""));
    }

    void Box(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void Label(Rect r, string s, GUIStyle st)
    {
        GUI.Label(r, s, st ?? stText);
    }

    void Button(Rect r, string text, Action act, Color col)
    {
        ButtonAt(r, r, text, act, col);
    }

    void ButtonAt(Rect draw, Rect hit, string text, Action act, Color col)
    {
        if (hit.Contains(mouse)) col = new Color(Mathf.Min(1f, col.r + 0.12f), Mathf.Min(1f, col.g + 0.12f), Mathf.Min(1f, col.b + 0.12f), col.a);
        Box(draw, col);
        Label(draw, text, stText);
        rects.Add(new KeyValuePair<Rect, Action>(hit, act));
    }
}
