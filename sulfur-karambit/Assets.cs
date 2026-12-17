using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using PerfectRandom.Sulfur.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SulfurKarambit;

public class BoneDef
{
    public string name;
    public int parent;
    public Vector3 pos;
    public Quaternion rot;
    public Vector3 scale;
}

public class SubmeshDef
{
    public string material;
    public int start;
    public int count;
}

public class MeshDef
{
    public string name;
    public string bin;
    public int vertCount;
    public SubmeshDef[] submeshes;
    public string dir;
    public string[] boneNames;
    public int[] boneParents;
}

public class ClipDef
{
    public string name;
    public string bin;
    public float dur;
    public bool loop;
    public float hitS = -1f;
    public float hitE = -1f;
    public int frames;
}

public class MaterialDef
{
    public string col;
    public string ilm;
    public Color tint = Color.white;
    public Color color2 = Color.white;
    public bool additive;
    public bool translucent;
    public bool clip;
    public Dictionary<string, MaterialDef> variants;
}

public static class Assets
{
    public static string Dir;
    static string RuntimeRoot;
    static string SharedArmDir;
    static string SharedArmTexDir;
    static readonly Dictionary<string, MeshDef> SharedArmMeshes = new Dictionary<string, MeshDef>();
    static readonly HashSet<string> ArmMaterialNames = new HashSet<string>();
    public static List<BoneDef> Bones = new List<BoneDef>();
    public static Dictionary<string, MeshDef> Meshes = new Dictionary<string, MeshDef>();
    public static Dictionary<string, ClipDef> Clips = new Dictionary<string, ClipDef>();
    public static float Fps = 30f;
    static bool loaded;
    public static string LoadedId = "";
    public static Dictionary<string, MaterialDef> MaterialDefs = new Dictionary<string, MaterialDef>();
    public static string MainMaterial = "karambit_main";
    static readonly Dictionary<string, Texture2D> ComposedCache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
    public static Material FallbackMat;
    static Texture2D composedMain;
    static Material mainGlowMat;
    static string mainGlowProp;
    static Material holoMat;
    static string holoProp;
    public static bool GlowDirty;

    public static void RefreshKarambitGlow()
    {
        if (LoadedId == KatarDatabase.Id)
        {
            foreach (var pair in MatCache)
            {
                var mat = pair.Value;
                if (mat == null) continue;
                if (pair.Key.StartsWith("fx_", StringComparison.Ordinal))
                {
                    mat.SetFloat("_Intensity", pair.Key.StartsWith("fx_blade_", StringComparison.Ordinal) ? 1.3f : Plugin.BladeGlow);
                    continue;
                }
                if (!pair.Key.StartsWith("kk_", StringComparison.Ordinal)) continue;
                if (katarSurface != null && mat.shader == katarSurface)
                    mat.SetFloat("_Glow", Plugin.BladeGlow);
                else if (katarFallback.TryGetValue(pair.Key, out var binding))
                {
                    var def = binding.def;
                    ComposedCache.TryGetValue(binding.key, out var old);
                    ComposedCache.Remove(binding.key);
                    var next = ComposeGenericTexture(binding.key, def.col, def.ilm, def.tint, Plugin.BladeGlow);
                    if (next == null) continue;
                    mat.SetTexture(binding.prop, next);
                    if (old != null && old != next && !TexCache.ContainsValue(old)) UnityEngine.Object.Destroy(old);
                }
            }
            return;
        }
        if (LoadedId == "wraith_kunai" && katarSurface != null)
        {
            foreach (var pair in MatCache)
            {
                var mat = pair.Value;
                if (mat != null && mat.shader == katarSurface) mat.SetFloat("_Glow", Plugin.BladeGlow);
            }
        }
        if (mainGlowMat == null || mainGlowProp == null) return;
        var t = ComposeMainTexture(Plugin.BladeGlow);
        if (t != null) mainGlowMat.SetTexture(mainGlowProp, t);
    }

    static void ApplyCachedTint(string matName, Color tint)
    {
        if (MatCache.TryGetValue(matName, out var m) && m != null && m.HasProperty("_Tint"))
            m.SetColor("_Tint", tint);
    }

    // col 作底，ilm 掩码按当前皮肤 selfillumtint 叠加；模板 shader 只有 _MainTex。
    static Texture2D ComposeMainTexture(float glow)
    {
        var skin = HeirloomDatabase.CurrentSkin;
        var col = Tex(skin != null ? skin.ColTex : "karambit_main_col", false);
        var ilm = Tex(skin != null ? skin.IlmTex : "karambit_main_ilm", true);
        Color tint = skin != null ? skin.GlowTint : new Color(2.20f, 0.39f, 0.79f);
        if (col == null && ilm == null) return null;
        int w = col != null ? col.width : ilm.width;
        int h = col != null ? col.height : ilm.height;
        Color32[] pc = col != null ? col.GetPixels32() : null;
        Color32[] pi = ilm != null ? ilm.GetPixels32() : null;
        int cw = col != null ? col.width : 1, ch = col != null ? col.height : 1;
        int iw = ilm != null ? ilm.width : 1, ih = ilm != null ? ilm.height : 1;
        var outPx = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int cy = col != null ? y * ch / h : 0;
            int iy = ilm != null ? y * ih / h : 0;
            for (int x = 0; x < w; x++)
            {
                int o = y * w + x;
                Color32 b = col != null ? pc[cy * cw + (x * cw / w)] : new Color32(0, 0, 0, 255);
                float m = 0f;
                if (ilm != null)
                {
                    Color32 g = pi[iy * iw + (x * iw / w)];
                    m = (g.r * 0.299f + g.g * 0.587f + g.b * 0.114f) / 255f;
                }
                float r = b.r + m * tint.r * 255f * glow;
                float gg = b.g + m * tint.g * 255f * glow;
                float bb = b.b + m * tint.b * 255f * glow;
                outPx[o] = new Color32(
                    (byte)Mathf.Clamp(r, 0f, 255f),
                    (byte)Mathf.Clamp(gg, 0f, 255f),
                    (byte)Mathf.Clamp(bb, 0f, 255f),
                    255);
            }
        }
        if (composedMain == null || composedMain.width != w || composedMain.height != h)
            composedMain = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = "karambit_main_comp", wrapMode = TextureWrapMode.Repeat };
        composedMain.SetPixels32(outPx);
        composedMain.Apply(true, false);
        return composedMain;
    }
    // 通用 col+ilm 合成，按 材质|皮肤 缓存。
    static Texture2D ComposeGenericTexture(string key, string colName, string ilmName, Color tint, float glow)
    {
        if (ComposedCache.TryGetValue(key, out var hit)) return hit;
        var col = string.IsNullOrEmpty(colName) ? null : Tex(colName, false);
        var ilm = string.IsNullOrEmpty(ilmName) ? null : Tex(ilmName, true);
        if (col == null && ilm == null) return null;
        if (ilm == null)
        {
            if (col == null) return null;
            if (tint.r > 0.999f && tint.g > 0.999f && tint.b > 0.999f) { ComposedCache[key] = col; return col; }
            var cp = col.GetPixels32();
            for (int i = 0; i < cp.Length; i++)
            {
                var p = cp[i];
                cp[i] = new Color32(
                    (byte)Mathf.Clamp(p.r * tint.r, 0f, 255f),
                    (byte)Mathf.Clamp(p.g * tint.g, 0f, 255f),
                    (byte)Mathf.Clamp(p.b * tint.b, 0f, 255f), 255);
            }
            var tinted = new Texture2D(col.width, col.height, TextureFormat.RGBA32, true, false) { name = key, wrapMode = TextureWrapMode.Repeat };
            tinted.SetPixels32(cp);
            tinted.Apply(true, false);
            ComposedCache[key] = tinted;
            return tinted;
        }
        int w = col != null ? col.width : ilm.width;
        int h = col != null ? col.height : ilm.height;
        Color32[] pc = col != null ? col.GetPixels32() : null;
        Color32[] pi = ilm.GetPixels32();
        int cw = col != null ? col.width : 1, ch = col != null ? col.height : 1;
        int iw = ilm.width, ih = ilm.height;
        var outPx = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int cy = col != null ? y * ch / h : 0;
            int iy = y * ih / h;
            for (int x = 0; x < w; x++)
            {
                int o = y * w + x;
                Color32 b = col != null ? pc[cy * cw + (x * cw / w)] : new Color32(0, 0, 0, 255);
                float m = 0f;
                Color32 g = pi[iy * iw + (x * iw / w)];
                m = (g.r * 0.299f + g.g * 0.587f + g.b * 0.114f) / 255f;
                outPx[o] = new Color32(
                    (byte)Mathf.Clamp(b.r + m * tint.r * 255f * glow, 0f, 255f),
                    (byte)Mathf.Clamp(b.g + m * tint.g * 255f * glow, 0f, 255f),
                    (byte)Mathf.Clamp(b.b + m * tint.b * 255f * glow, 0f, 255f),
                    255);
            }
        }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { name = key, wrapMode = TextureWrapMode.Repeat };
        t.SetPixels32(outPx);
        t.Apply(true, false);
        ComposedCache[key] = t;
        return t;
    }

    public static bool HasMaterial(string matName) => MaterialDefs.ContainsKey(matName);

    static readonly Dictionary<string, ClipData> ClipCache = new Dictionary<string, ClipData>();

    public class ClipData
    {
        public ClipDef def;
        public int nb;
        public int nf;
        public float[] data;
        public float dur => nf > 1 ? (nf - 1) / Fps : 0f;
    }

    public static void ClearMaterialCache(bool leavingKatar = false)
    {
        if (LoadedId == KatarDatabase.Id)
        {
            foreach (var entry in MatCache)
                if (entry.Key.StartsWith("kk_", StringComparison.Ordinal)) UnityEngine.Object.Destroy(entry.Value);
            foreach (var entry in ComposedCache)
                if (entry.Key.StartsWith("kk_", StringComparison.Ordinal) && !TexCache.ContainsValue(entry.Value))
                    UnityEngine.Object.Destroy(entry.Value);
            // Reloading one part should not decode the other two PNG sets again.
            var keep = new List<string>(3);
            if (!leavingKatar)
                foreach (string part in new[] { "kk_blade_", "kk_grip_", "kk_power_" })
                    if (MaterialDefs.TryGetValue(KatarMaterialName(part), out var def) &&
                        def.col != null && def.col.StartsWith("kk_", StringComparison.Ordinal) &&
                        def.col.EndsWith("_col", StringComparison.Ordinal) && def.col.Length > 6)
                        keep.Add("kk_v23_" + def.col.Substring(3, def.col.Length - 6));
            foreach (var key in new List<string>(TexCache.Keys))
                if (key.StartsWith("kk_", StringComparison.Ordinal) &&
                    !keep.Exists(prefix => key.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    UnityEngine.Object.Destroy(TexCache[key]);
                    TexCache.Remove(key);
                }
            katarFallback.Clear();
        }
        MatCache.Clear();
        ComposedCache.Clear();
        mainGlowMat = null; mainGlowProp = null;
        holoMat = null; holoProp = null;
    }

    public static void UseHeirloom(string id)
    {
        if (!loaded || LoadedId != id) LoadHeirloom(id);
    }

    public static void ApplySkin()
    {
        var skin = HeirloomDatabase.CurrentSkin;
        if (loaded && LoadedId != "raptors_claw")
        {
            ClearMaterialCache();
            return;
        }
        if (mainGlowMat != null && mainGlowProp != null)
        {
            var t = ComposeMainTexture(Plugin.BladeGlow);
            if (t != null) mainGlowMat.SetTexture(mainGlowProp, t);
        }
        if (holoMat != null && holoProp != null)
            holoMat.SetTexture(holoProp, Tex(skin != null ? skin.HoloTex : "karambit_holo_ilm", false));
        if (skin != null)
        {
            ApplyCachedTint("karambit_holocore", skin.Fx.HoloCore);
            ApplyCachedTint("karambit_holotech", skin.Fx.HoloTech);
            ApplyCachedTint("karambit_plasma", skin.Fx.Plasma);
            ApplyCachedTint("karambit_smear_fx", skin.Fx.Smear);
            ApplyCachedTint("karambit_smear_trail", skin.Fx.Smear);
        }
    }

    static MaterialDef ParseMaterial(JToken t, string skinKey = null)
    {
        if (t == null || t.Type != JTokenType.Object) return null;
        var d = new MaterialDef
        {
            col = (string)t["col"],
            ilm = t["ilm"] != null && t["ilm"].Type != JTokenType.Null ? (string)t["ilm"] : null,
            additive = t["additive"] != null && (bool)t["additive"],
            translucent = t["translucent"] != null && (bool)t["translucent"],
            clip = t["clip"] != null && (bool)t["clip"],
        };
        if (t["tint"] != null && t["tint"].Type == JTokenType.Array)
            d.tint = new Color((float)t["tint"][0], (float)t["tint"][1], (float)t["tint"][2], 1f);
        if (t["color2"] != null && t["color2"].Type == JTokenType.Array)
            d.color2 = new Color((float)t["color2"][0], (float)t["color2"][1], (float)t["color2"][2], 1f);
        else
            d.color2 = new Color(0f, 0f, 0f, 0f);
        return d;
    }

    public static void LoadHeirloom(string id)
    {
        if (id == null) id = "raptors_claw";
        if (loaded && LoadedId == id) return;
        loaded = true;
        if (LoadedId == KatarDatabase.Id) ClearMaterialCache(leavingKatar: true);
        LoadedId = id;
        RuntimeRoot = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "runtime_assets");
        Dir = RuntimeRoot;
        if (id != "raptors_claw") Dir = Path.Combine(Dir, "heirlooms", id);
        SharedArmDir = Path.Combine(RuntimeRoot, "shared_arms");
        SharedArmTexDir = Path.Combine(SharedArmDir, "textures");
        SharedArmMeshes.Clear(); ArmMaterialNames.Clear();
        Bones.Clear(); Meshes.Clear(); Clips.Clear();
        TexCache.Clear(); MatCache.Clear(); ClipCache.Clear(); ComposedCache.Clear();
        MaterialDefs.Clear(); MainMaterial = "karambit_main";
        mainGlowMat = null; mainGlowProp = null; holoMat = null; holoProp = null; composedMain = null;
        var json = JObject.Parse(File.ReadAllText(Path.Combine(Dir, "manifest.json")));
        Fps = (float)json["fps"];
        foreach (var b in (JArray)json["bones"])
        {
            var pos = b["pos"]; var rot = b["rot"]; var sc = b["scale"];
            Bones.Add(new BoneDef
            {
                name = (string)b["name"],
                parent = (int)b["parent"],
                pos = MirrorX(new Vector3((float)pos[0], (float)pos[1], (float)pos[2])),
                rot = MirrorQ(new Quaternion((float)rot[0], (float)rot[1], (float)rot[2], (float)rot[3])),
                scale = new Vector3((float)sc[0], (float)sc[1], (float)sc[2])
            });
        }
        foreach (var m in (JArray)json["meshes"])
        {
            var md = new MeshDef { name = (string)m["name"], bin = (string)m["bin"], vertCount = (int)m["vertCount"] };
            if (m["boneNames"] != null && m["boneNames"].Type != JTokenType.Null)
                md.boneNames = m["boneNames"].ToObject<string[]>();
            if (m["boneParents"] != null && m["boneParents"].Type != JTokenType.Null)
                md.boneParents = m["boneParents"].ToObject<int[]>();
            var subs = new List<SubmeshDef>();
            foreach (var s in (JArray)m["submeshes"])
                subs.Add(new SubmeshDef { material = (string)s["material"], start = (int)s["start"], count = (int)s["count"] });
            md.submeshes = subs.ToArray();
            Meshes[System.IO.Path.GetFileNameWithoutExtension(md.name)] = md;
        }
        foreach (var c in (JArray)json["clips"])
        {
            var cd = new ClipDef { name = (string)c["name"], bin = (string)c["bin"], dur = (float)c["dur"], loop = (bool)c["loop"], frames = (int)c["frames"] };
            if (c["hit"] != null && c["hit"].Type != JTokenType.Null)
            {
                cd.hitS = (float)c["hit"][0];
                cd.hitE = (float)c["hit"][1];
            }
            Clips[cd.name] = cd;
        }
        var mm = json["material_meta"] as JObject;
        if (mm != null && mm["materials"] is JObject mats)
        {
            MainMaterial = (string)mm["main_material"] ?? MainMaterial;
            foreach (var kv in mats)
            {
                var baseDef = ParseMaterial(kv.Value["base"]);
                if (baseDef == null) continue;
                var vars = kv.Value["variants"] as JObject;
                if (vars != null && vars.Count > 0)
                {
                    baseDef.variants = new Dictionary<string, MaterialDef>();
                    foreach (var vk in vars)
                    {
                        var vd = ParseMaterial(vk.Value);
                        if (vd != null) baseDef.variants[vk.Key] = vd;
                    }
                }
                MaterialDefs[kv.Key] = baseDef;
            }
        }
        LoadSharedArms();
        Debug.Log($"[Karambit] assets loaded: {Bones.Count} bones, {Meshes.Count} meshes, {Clips.Count} clips, {MaterialDefs.Count} materials from {Dir}");
    }

    static void LoadSharedArms()
    {
        try
        {
            var path = Path.Combine(SharedArmDir, "arms.json");
            if (!File.Exists(path)) return;
            var root = JObject.Parse(File.ReadAllText(path));
            foreach (var a in (JArray)root["arms"])
            {
                var m = a["mesh"];
                if (m == null) continue;
                var md = new MeshDef
                {
                    name = (string)m["name"],
                    bin = (string)m["bin"],
                    vertCount = (int)m["vertCount"],
                    dir = SharedArmDir,
                    boneNames = a["bones"] != null ? a["bones"].ToObject<string[]>() : null,
                    boneParents = a["parents"] != null ? a["parents"].ToObject<int[]>() : null
                };
                var subs = new List<SubmeshDef>();
                if (m["submeshes"] is JArray arr)
                    foreach (var s in arr)
                        subs.Add(new SubmeshDef { material = (string)s["material"], start = (int)s["start"], count = (int)s["count"] });
                md.submeshes = subs.ToArray();
                SharedArmMeshes[(string)a["id"]] = md;
                if (a["materials"] is JObject mats)
                {
                    foreach (var kv in mats)
                    {
                        var baseDef = ParseMaterial(kv.Value["base"]);
                        if (baseDef == null) continue;
                        var vars = kv.Value["variants"] as JObject;
                        if (vars != null && vars.Count > 0)
                        {
                            baseDef.variants = new Dictionary<string, MaterialDef>();
                            foreach (var vk in vars)
                            {
                                var vd = ParseMaterial(vk.Value);
                                if (vd != null) baseDef.variants[vk.Key] = vd;
                            }
                        }
                        MaterialDefs[kv.Key] = baseDef;
                        ArmMaterialNames.Add(kv.Key);
                    }
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Karambit] shared arms load failed: " + e.Message);
        }
    }

    static bool IsArmMaterial(string mat)
    {
        if (string.IsNullOrEmpty(mat)) return false;
        return mat.StartsWith("arms_", StringComparison.OrdinalIgnoreCase)
            || mat.IndexOf("_v_arms", StringComparison.OrdinalIgnoreCase) >= 0
            || mat.EndsWith("_v_gear", StringComparison.OrdinalIgnoreCase);
    }

    public static void EnsureLoaded()
    {
        LoadHeirloom(HeirloomDatabase.Current.Id);
    }

    // The converted 30 Hz core inspection has zero translations at both ends,
    // including one partially interpolated sample at each boundary.
    static bool RestoreCoreSeat(float[] data, int nb, int nf, int bone, float x, float y, float z)
    {
        if (nf != 356 || bone < 0 || bone >= nb || data.Length != nf * nb * 10) return false;
        bool Near(int frame, float px, float py, float pz)
        {
            int i = (frame * nb + bone) * 10;
            float dx = data[i] - px, dy = data[i + 1] - py, dz = data[i + 2] - pz;
            return dx * dx + dy * dy + dz * dz < 0.00000001f;
        }
        if (!Near(31, x, y, z) || !Near(299, x, y, z)) return false;
        for (int f = 0; f < nf; f++)
            if ((f < 30 || f > 300) && !Near(f, 0, 0, 0)) return false;
        for (int f = 0; f < nf; f++)
        {
            if (f > 30 && f < 300) continue;
            int i = (f * nb + bone) * 10;
            data[i] = x;
            data[i + 1] = y;
            data[i + 2] = z;
        }
        return true;
    }

    public static ClipData GetClip(string name)
    {
        EnsureLoaded();
        if (Clips.TryGetValue(name, out var def) == false) return null;
        if (ClipCache.TryGetValue(name, out var cached)) return cached;
        var bytes = File.ReadAllBytes(Path.Combine(Dir, def.bin));
        var nb = BitConverter.ToInt32(bytes, 4);
        var nf = BitConverter.ToInt32(bytes, 8);
        var count = nf * nb * 10;
        var floats = new float[count];
        Buffer.BlockCopy(bytes, 12, floats, 0, count * 4);
        for (int b = 0; b < nb; b++)
        {
            for (int f = 0; f < nf; f++)
            {
                int o = (f * nb + b) * 10;
                floats[o] = -floats[o];
                floats[o + 4] = -floats[o + 4];
                floats[o + 5] = -floats[o + 5];
            }
        }
        if (LoadedId == KatarDatabase.Id && name == "apex_inspect_powercore" && nb == Bones.Count)
        {
            int core = Bones.FindIndex(b => b.name == "def_c_power");
            int seat = Bones.FindIndex(b => b.name == "def_c_base");
            if (core >= 0 && seat >= 0 && Bones[core].parent == seat)
            {
                var pos = Bones[core].pos;
                if (RestoreCoreSeat(floats, nb, nf, core, pos.x, pos.y, pos.z))
                    Debug.Log("[Karambit] restored core seat: apex_inspect_powercore");
            }
        }
        var data = new ClipData { def = def, nb = nb, nf = nf, data = floats };
        ClipCache[name] = data;
        return data;
    }

    public static Texture2D Tex(string name, bool linear)
    {
        var key = name + (linear ? "_lin" : "");
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        var path = Path.Combine(Dir, "textures", name + ".png");
        if (!File.Exists(path) && !string.IsNullOrEmpty(SharedArmTexDir))
            path = Path.Combine(SharedArmTexDir, name + ".png");
        Texture2D t = null;
        if (File.Exists(path))
        {
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear);
            t.LoadImage(File.ReadAllBytes(path), false);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
        }
        else Debug.LogWarning("[Karambit] missing texture " + path);
        TexCache[key] = t;
        return t;
    }

    static Material cachedTemplate;
    static float nextFullScan;

    public static Material FindTemplateMaterial()
    {
        if (cachedTemplate != null) return cachedTemplate;
        Material best = null;
        int bestScore = -1000;
        try
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.EquipmentManager != null)
            {
                var hold = gm.EquipmentManager.CurrentHoldable;
                if (hold != null) Consider(hold.GetComponentsInChildren<Renderer>(true), 20, ref best, ref bestScore);
            }
        }
        catch (Exception e) { Debug.LogWarning("[Karambit] scan held renderers: " + e.Message); }
        if (best == null)
        {
            if (Time.unscaledTime < nextFullScan) return null;
            nextFullScan = Time.unscaledTime + 3f;
            try { Consider(Resources.FindObjectsOfTypeAll<Renderer>(), 0, ref best, ref bestScore); }
            catch (Exception e) { Debug.LogWarning("[Karambit] full material scan: " + e.Message); }
        }
        cachedTemplate = best;
        return best;
    }

    static void Consider(Renderer[] renderers, int bonus, ref Material best, ref int bestScore)
    {
        if (renderers == null) return;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            var rootT = r.transform.root;
            if (rootT != null && rootT.name.StartsWith("Karambit")) continue;
            ScoreMaterial(r.sharedMaterial, bonus, ref best, ref bestScore);
            var mats = r.sharedMaterials;
            if (mats != null)
                foreach (var mm in mats) ScoreMaterial(mm, bonus, ref best, ref bestScore);
        }
    }

    static void ScoreMaterial(Material m, int bonus, ref Material best, ref int bestScore)
    {
        if (m == null || m.shader == null) return;
        string n = m.shader.name.ToLowerInvariant();
        if (n.Contains("sprite") || n.Contains("ui") || n.Contains("text") || n.Contains("particle") || n.Contains("skybox")
            || n.Contains("blit") || n.Contains("fullscreen") || n.Contains("cursor") || n.Contains("line") || n.Contains("trail")
            || n.Contains("vfx") || n.Contains("2d")) return;
        int score = bonus;
        if (n.Contains("master")) score += 8;
        if (n.Contains("universal render pipeline/lit")) score += 6;
        bool hasBase = m.HasProperty("_BaseMap") || m.HasProperty("_MainTex");
        bool hasNrm = m.HasProperty("_BumpMap");
        try
        {
            foreach (var p in m.GetTexturePropertyNames())
            {
                string q = p.ToLowerInvariant();
                if (q.Contains("base") || q.Contains("albedo") || q.Contains("diffuse") || q.Contains("maintex")) hasBase = true;
                if (q.Contains("bump") || q.Contains("normal") || q.Contains("nml")) hasNrm = true;
            }
        }
        catch (Exception) { }
        if (hasBase) score += 3;
        if (hasNrm) score += 4;
        if (score > bestScore) { bestScore = score; best = m; }
    }

    static string FindTextureProp(Material m, string[] keys, string[] bad, bool fallback)
    {
        string first = null;
        foreach (var p in m.GetTexturePropertyNames())
        {
            string q = p.ToLowerInvariant();
            bool blocked = false;
            if (bad != null) foreach (var b in bad) if (q.Contains(b)) { blocked = true; break; }
            if (blocked) continue;
            foreach (var k in keys) if (q.Contains(k)) return p;
            if (first == null) first = p;
        }
        return fallback ? first : null;
    }

    static readonly Dictionary<string, (MaterialDef def, string key, string prop)> katarFallback = new Dictionary<string, (MaterialDef, string, string)>();
    static Shader katarSurface;
    static Texture2D KatarGloss(string col)
    {
        if (!col.StartsWith("kk_", StringComparison.Ordinal) || Path.GetFileName(col) != col) return null;
        string key = col.Substring(0, col.Length - 4) + "_exp";
        if (TexCache.TryGetValue(key, out var cached)) return cached;
        try
        {
            string folder = System.Environment.GetEnvironmentVariable("SULFUR_KATAR_MATERIALS");
            if (string.IsNullOrEmpty(folder))
            {
                string local = Path.Combine(Plugin.PluginDir ?? ".", "runtime_assets", "kobalt_support", "materials", "katar");
                if (Directory.Exists(local)) folder = local;
            }
            if (string.IsNullOrEmpty(folder))
                folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments),
                    @"deepseek-harness\default-workspace\gmod_apex\3832955554\materials\apex\katar");
            string file = Path.Combine(folder, key + ".vtf");
            if (File.Exists(file)) return TexCache[key] = KatarExponent.Read(file);
        }
        catch (Exception e) { Plugin.Log?.LogWarning("[Karambit] gloss " + key + ": " + e.Message); }
        return TexCache[key] = null;
    }
    internal static Shader KatarLightShader { get; private set; }
    internal static Shader KatarFxShader { get; private set; }
    static bool surfaceAttempted;

    static void EnsureKatarBundle()
    {
        if (surfaceAttempted) return;
        surfaceAttempted = true;
        var path = Path.Combine(Plugin.PluginDir, "katar.surface");
        if (!File.Exists(path)) throw new FileNotFoundException(path);
        var bundle = AssetBundle.LoadFromFile(path);
        if (bundle == null) throw new InvalidDataException(path);
        try
        {
            var shader = bundle.LoadAsset<Shader>("assets/katarsurface.shader");
            if (shader == null || shader.name != "SulfurKarambit/KatarSurface" || !shader.isSupported ||
                shader.passCount != 1 || !string.Equals(shader.FindPassTagValue(0, new UnityEngine.Rendering.ShaderTagId("LightMode")).name, "SRPDefaultUnlit", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("unsupported KatarSurface pass");
            katarSurface = shader;
            var light = bundle.LoadAsset<Shader>("assets/katarlight.shader");
            if (light != null && light.isSupported && light.name == "SulfurKarambit/KatarLight")
                KatarLightShader = light;
            var fx = bundle.LoadAsset<Shader>("assets/katarfx.shader");
            if (fx != null && fx.isSupported && fx.name == "SulfurKarambit/KatarFx" &&
                fx.passCount == 1 && string.Equals(fx.FindPassTagValue(0, new UnityEngine.Rendering.ShaderTagId("LightMode")).name, "SRPDefaultUnlit", StringComparison.OrdinalIgnoreCase))
                KatarFxShader = fx;
            else
                Plugin.Log?.LogWarning("[Karambit] KatarFx shader missing/unsupported");
        }
        finally { bundle.Unload(false); }
    }

    static Material TryKatarSurface(string name, MaterialDef def, bool wraith = false)
    {
        if (surfaceAttempted && katarSurface == null) return null;
        Material mat = null;
        try
        {
            EnsureKatarBundle();
            if (string.IsNullOrEmpty(def.col) || !def.col.EndsWith("_col", StringComparison.Ordinal)) return null;
            mat = new Material(katarSurface) { name = name };
            foreach (var prop in new[] { "_BaseMap", "_NormalTex", "_IllumTex", "_Glow", "_Tint" })
                if (!mat.HasProperty(prop)) throw new InvalidDataException(prop);
            bool native = !wraith && KatarMaps.Bind(mat, def.col, TexCache, KatarMaps.Root());
            if (!native)
            {
                var col = Tex(def.col, false);
                if (col == null) { UnityEngine.Object.Destroy(mat); return null; }
                mat.SetTexture("_BaseMap", col);
                var nml = Tex(def.col.Substring(0, def.col.Length - 4) + "_nml", true);
                if (nml != null) mat.SetTexture("_NormalTex", nml);
            }
            if (!native && mat.HasProperty("_GlossMap") && mat.HasProperty("_UseGloss"))
            {
                var gloss = wraith
                    ? Tex(def.col.Substring(0, def.col.Length - 4) + "_gls", true)
                    : KatarGloss(def.col);
                if (gloss != null)
                {
                    mat.SetTexture("_GlossMap", gloss);
                    mat.SetFloat("_UseGloss", 1);
                }
            }
            var normal = mat.GetTexture("_NormalTex");
            var ilm = mat.GetTexture("_IllumTex");
            if (ilm == null && !string.IsNullOrEmpty(def.ilm))
            {
                ilm = Tex(def.ilm, true);
                if (ilm != null) mat.SetTexture("_IllumTex", ilm);
            }
            mat.SetFloat("_Glow", Plugin.BladeGlow);
            mat.SetColor("_Tint", wraith ? Color.white : def.tint);
            if (mat.HasProperty("_Energy"))
                mat.SetVector("_Energy", wraith ? new Vector4(def.tint.r, def.tint.g, def.tint.b, 1f)
                    : (Vector4)KatarLight.Hue(KatarDatabase.PowerIndex) * 1.16f);
            Plugin.Log?.LogInfo($"[Karambit] {(wraith ? "WraithSurface" : "KatarSurface")} {name} col={def.col} normal={normal != null} ilm={ilm != null} exp={mat.HasProperty("_UseGloss") && mat.GetFloat("_UseGloss") > .5f} v23={native}");
            return mat;
        }
        catch (Exception e)
        {
            if (mat != null) UnityEngine.Object.Destroy(mat);
            Plugin.Log?.LogWarning("[Karambit] " + (wraith ? "WraithSurface" : "KatarSurface") + " fallback " + name + ": " + e.Message);
            return null;
        }
    }

    static Shader katarLit;
    static int lastKatarScan = -1;

    static Shader FindKatarLit()
    {
        if (katarLit != null || lastKatarScan == Time.frameCount) return katarLit;
        lastKatarScan = Time.frameCount;
        const string path = "Universal Render Pipeline/Lit";
        string source = "fallback";
        // Addressables 中已加载的材质可能持有 Shader.Find 找不到的引用。
        foreach (var candidate in Resources.FindObjectsOfTypeAll<Material>())
        {
            if (candidate == null) continue;
            var shader = candidate.shader;
            if (shader == null || shader.name != path || !shader.isSupported || !candidate.HasProperty("_BaseMap")) continue;
            katarLit = shader;
            source = "material:" + candidate.name;
            break;
        }
        var found = Shader.Find(path);
        if (katarLit == null && found != null && found.isSupported && found.FindPropertyIndex("_BaseMap") >= 0)
        {
            katarLit = found;
            source = "Shader.Find";
        }
        Plugin.Log?.LogInfo("[Karambit] katar Lit source=" + source + " Shader.Find=" +
            (found == null ? "null" : found.name + " supported=" + found.isSupported));
        return katarLit;
    }

    public static Material GetMaterial(string matName)
    {
        if (MatCache.TryGetValue(matName, out var cached)) return cached;
        if (LoadedId == KatarDatabase.Id && matName.StartsWith("fx_", StringComparison.Ordinal))
        {
            if (KatarFxShader == null) return MatCache[matName] = null;
            var tex = Tex(matName, false);
            if (tex == null) return MatCache[matName] = null;
            var profile = KatarProfiles.Get(KatarDatabase.PowerIndex);
            var mat = new Material(KatarFxShader) { name = matName };
            bool bladeFx = matName.StartsWith("fx_blade_", StringComparison.Ordinal);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_Color", bladeFx
                ? (matName == "fx_blade_glow" ? profile.main : matName == "fx_blade_soft" ? profile.secondary : Color.Lerp(profile.main, profile.secondary, .6f))
                : (!matName.EndsWith("_glow", StringComparison.Ordinal) ? profile.main : profile.secondary));
            mat.SetFloat("_Intensity", bladeFx ? 1.3f : Plugin.BladeGlow);
            if (bladeFx)
            {
                var ramp = Tex(matName == "fx_blade_soft" ? "fx_blade_soft_1" : "fx_blade_glow_1", false);
                if (ramp != null)
                {
                    mat.SetTexture("_SecondTex", ramp);
                    mat.SetFloat("_SecondStrength", 1f);
                }
                mat.SetVector("_Scroll", new Vector4(0f, matName == "fx_blade_rope" ? .12f : matName == "fx_blade_soft" ? .09f : .28f, 0f, 0f));
            }
            Plugin.Log?.LogInfo("[Karambit] KatarFx material " + matName + " tex=" + tex.name);
            return MatCache[matName] = mat;
        }
        bool generic = MaterialDefs.TryGetValue(matName, out var baseDef);
        bool katar = generic && LoadedId == KatarDatabase.Id && matName.StartsWith("kk_", StringComparison.Ordinal);
        bool opaqueKatar = katar && !baseDef.additive && !baseDef.translucent && !baseDef.clip;
        bool wraith = generic && LoadedId == "wraith_kunai" &&
            (matName == "wraith_kunai" || matName == "wraith_kunai_rt01" || matName == "wraith_kunai_blue");
        bool opaqueWraith = wraith && !baseDef.additive && !baseDef.translucent && !baseDef.clip;
        if (opaqueKatar)
        {
            var selected = baseDef;
            var skin = HeirloomDatabase.CurrentSkin;
            if (skin != null && baseDef.variants != null && baseDef.variants.TryGetValue(skin.Id, out var variant) && variant != null)
                selected = variant;
            if (!selected.additive && !selected.translucent && !selected.clip)
            {
                var custom = TryKatarSurface(matName, selected);
                if (custom != null) return MatCache[matName] = custom;
            }
        }
        if (opaqueWraith)
        {
            var wdef = baseDef;
            var wskin = HeirloomDatabase.CurrentSkin;
            if (wskin != null && baseDef.variants != null && baseDef.variants.TryGetValue(wskin.Id, out var wvariant) && wvariant != null)
                wdef = wvariant;
            if (!wdef.additive && !wdef.translucent && !wdef.clip)
            {
                var custom = TryKatarSurface(matName, wdef, true);
                if (custom != null) return MatCache[matName] = custom;
            }
        }
        var lit = opaqueKatar ? FindKatarLit() : null;
        Material m;
        if (lit != null) m = new Material(lit) { name = matName };
        else if (FallbackMat != null && FallbackMat.shader != null) m = new Material(FallbackMat) { name = matName };
        else
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            if (shader == null) throw new Exception("no usable shader for " + matName);
            m = new Material(shader) { name = matName };
        }
        if (generic)
        {
            var gskin = HeirloomDatabase.CurrentSkin;
            var def = baseDef;
            if (baseDef.variants != null && gskin != null && baseDef.variants.TryGetValue(gskin.Id, out var vd) && vd != null) def = vd;
            bool additive = def.additive;
            bool soft = def.translucent && !additive;
            bool cutout = def.clip && !additive && !soft;
            bool fx = additive || soft;
            bool isMain = matName == MainMaterial;
            string gCol = def.col;
            string gIlm = def.ilm;
            string gNml = !string.IsNullOrEmpty(gCol) && gCol.EndsWith("_col") ? gCol.Substring(0, gCol.Length - 4) + "_nml" : null;
            foreach (var p in m.GetTexturePropertyNames()) m.SetTexture(p, null);
            string baseProp = lit != null ? "_BaseMap" : FindTextureProp(m, new[] { "basemap", "maintex", "_main", "albedo", "diffuse", "basecolor", "base_color" },
                new[] { "bump", "normal", "nml", "mask", "ilm", "emission", "emissive", "glow", "ao", "occlusion", "detail", "shadow" }, true);
            string nrmProp = FindTextureProp(m, new[] { "bump", "normal", "nml" }, null, false);
            Color tint = additive && def.color2.a > 0f ? def.color2 : def.tint;
            Texture2D baseTex;
            if (additive)
                baseTex = string.IsNullOrEmpty(gCol) ? null : Tex(gCol, false);
            else
                baseTex = ComposeGenericTexture(matName + "|" + (gskin != null ? gskin.Id : "base"), gCol, gIlm, def.tint, Plugin.BladeGlow);
            if (baseTex != null && baseProp != null)
            {
                m.SetTexture(baseProp, baseTex);
                if (katar && !additive) katarFallback[matName] = (def, matName + "|" + (gskin != null ? gskin.Id : "base"), baseProp);
                else if (isMain) { mainGlowMat = m; mainGlowProp = baseProp; }
            }
            if (katar && baseProp != null)
            {
                m.SetTextureScale(baseProp, Vector2.one);
                m.SetTextureOffset(baseProp, Vector2.zero);
            }
            // 当前游戏 Lit 不含 _NORMALMAP 变体，保持默认片元变体。
            var nmlTex = lit == null && !fx && gNml != null ? Tex(gNml, true) : null;
            if (nmlTex != null && nrmProp != null)
            {
                m.SetTexture(nrmProp, nmlTex);
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", fx ? tint : Color.white);
            if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", 1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", lit != null ? 0.65f : 0.35f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", lit != null ? 0.4f : 0.1f);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", fx ? 1f : 0f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : (soft || cutout ? 1f : 0f));
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", cutout ? 0.5f : 0f);
            if (m.HasProperty("_AlphaClipThreshold")) m.SetFloat("_AlphaClipThreshold", cutout ? 0.35f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", fx ? 5f : 1f);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? 1f : (soft ? 10f : 0f));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", 1f);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", additive ? 1f : (soft ? 10f : 0f));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", fx ? 0f : 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", cutout || fx ? 0f : 2f);
            if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", cutout || fx ? 0f : 2f);
            if (cutout) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            if (fx) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", fx ? "Transparent" : (cutout ? "TransparentCutout" : "Opaque"));
            m.renderQueue = fx ? (additive ? 3100 : 3000) : (cutout ? 2450 : 2000);
            Plugin.Log?.LogInfo("[Karambit] generic material " + matName + " col=" + gCol + " ilm=" + gIlm + " additive=" + additive + " soft=" + soft + " clip=" + cutout + " tint=" + tint);
            if (katar)
                Plugin.Log?.LogInfo("[Karambit] katar material " + matName + " shader=" + m.shader.name +
                    " baseProp=" + baseProp + " baseTex=" + (baseTex != null) + " texture=" + (baseTex != null ? baseTex.name : "null") +
                    " assigned=" + (baseTex != null && baseProp != null && m.GetTexture(baseProp) == baseTex) +
                    " nml=" + (nrmProp != null && m.GetTexture(nrmProp) != null) +
                    (lit != null ? " metallic=" + m.GetFloat("_Metallic") + " smoothness=" + m.GetFloat("_Smoothness") : " fallback=True"));
            MatCache[matName] = m;
            return m;
        }
        string col = null, nml = null, ilm = null;
        switch (matName)
        {
            case "karambit_main":
                {
                    var skin = HeirloomDatabase.CurrentSkin;
                    col = skin != null ? skin.ColTex : "karambit_main_col";
                    nml = "karambit_nml";
                    ilm = skin != null ? skin.IlmTex : "karambit_main_ilm";
                    break;
                }
            case "wraith_base_v_arms": col = "wraith_base_v_arms_col"; nml = "wraith_base_v_arms_nml"; ilm = "wraith_base_v_arms_ilm"; break;
            case "wraith_base_v_gear": col = "wraith_base_v_gear_col"; nml = "wraith_base_v_gear_nml"; ilm = "wraith_base_v_gear_ilm"; break;
            case "kprop_v_loot_wep_iso_shield_battery_set01":
            case "kprop_shieldcell_sliced_01":
            case "kprop_v_loot_wep_iso_shield_battery_energy":
                col = matName + "_col"; nml = matName + "_nml"; ilm = matName + "_ilm"; break;
            case "kprop_v_loot_wep_iso_shield_battery_glass":
                col = matName + "_col"; nml = matName + "_nml"; break;
            case "karambit_holo":
                {
                    var skin = HeirloomDatabase.CurrentSkin;
                    col = skin != null ? skin.HoloTex : "karambit_holo_ilm";
                    break;
                }
            case "karambit_plasma": col = "karambit_plasma"; break;
            case "karambit_holocore": col = "karambit_holocore"; break;
            case "karambit_holotech": col = "karambit_holotech"; break;
            case "karambit_smear_fx": col = "karambit_smear_fx"; break;
            case "karambit_smear_trail": col = "karambit_smear"; break;
        }
        Plugin.Log?.LogInfo("[Karambit] material " + matName + " shader=" + m.shader.name + " texProps=" + string.Join(",", m.GetTexturePropertyNames()));
        try
        {
            var sh = m.shader;
            var sb = new StringBuilder();
            for (int pi = 0; pi < sh.GetPropertyCount(); pi++)
            {
                if (pi > 0) sb.Append(',');
                sb.Append(sh.GetPropertyName(pi)).Append(':').Append(sh.GetPropertyType(pi));
            }
            Plugin.Log?.LogInfo("[Karambit] shaderProps " + sh.name + " = " + sb);
        }
        catch (Exception e) { Plugin.Log?.LogWarning("[Karambit] shaderProps log: " + e.Message); }
        if (col != null)
        {
            foreach (var p in m.GetTexturePropertyNames()) m.SetTexture(p, null);
            string baseProp = FindTextureProp(m, new[] { "basemap", "maintex", "_main", "albedo", "diffuse", "basecolor", "base_color" },
                new[] { "bump", "normal", "nml", "mask", "ilm", "emission", "emissive", "glow", "ao", "occlusion", "detail", "shadow" }, true);
            string nrmProp = FindTextureProp(m, new[] { "bump", "normal", "nml" }, null, false);
            string emProp = FindTextureProp(m, new[] { "emission", "emissive", "selfillum", "glow" }, null, false);
            var baseTex = matName == "karambit_main" ? ComposeMainTexture(Plugin.BladeGlow) : Tex(col, false);
            if (baseTex != null && baseProp != null)
            {
                m.SetTexture(baseProp, baseTex);
                if (matName == "karambit_main") { mainGlowMat = m; mainGlowProp = baseProp; }
                if (matName == "karambit_holo") { holoMat = m; holoProp = baseProp; }
            }
            else if (baseTex != null) Plugin.Log?.LogWarning("[Karambit] no base texture property on " + m.shader.name);
            var nmlTex = Tex(nml, true);
            if (nmlTex != null && nrmProp != null)
            {
                m.SetTexture(nrmProp, nmlTex);
                m.EnableKeyword("_NORMALMAP");
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);
            }
            // 猛禽之爪已将当前换色的发光遮罩合成进底图，避免重复叠加。
            bool bakedGlow = matName == "karambit_main" && baseTex != null && baseProp != null;
            if (bakedGlow && emProp != null)
            {
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            }
            var ilmTex = bakedGlow ? null : Tex(ilm, true);
            if (ilmTex != null && emProp != null)
            {
                m.SetTexture(emProp, ilmTex);
                var glowSkin = HeirloomDatabase.CurrentSkin;
                Color ec = matName == "karambit_main"
                    ? (glowSkin != null ? glowSkin.GlowTint : new Color(2.2f, 0.39f, 0.79f)) * 1.2f
                    : new Color(0.6f, 0.6f, 0.6f);
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", ec);
                if (m.HasProperty("_EmissionIntensity")) m.SetFloat("_EmissionIntensity", 1f);
                m.EnableKeyword("_EMISSION");
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Tint")) m.SetColor("_Tint", Color.white);
            if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", 1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.1f);
            bool gear = matName == "wraith_base_v_gear";
            bool glass = matName.EndsWith("_glass");
            bool additive = matName == "karambit_holo" || matName == "karambit_smear_trail"
                || matName == "karambit_plasma" || matName == "karambit_holocore" || matName == "karambit_holotech"
                || matName.EndsWith("_energy");
            bool soft = matName == "karambit_smear_fx";
            bool fx = additive || glass || soft;
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", fx ? 1f : 0f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : (gear ? 1f : 0f));
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", gear ? 1f : 0f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", gear ? 0.5f : 0f);
            if (m.HasProperty("_AlphaClipThreshold")) m.SetFloat("_AlphaClipThreshold", gear ? 0.35f : 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", fx ? 5f : 1f);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? 1f : (glass || soft ? 10f : 0f));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", fx ? 1f : 1f);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", additive ? 1f : (glass || soft ? 10f : 0f));
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", fx ? 0f : 1f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", gear || fx ? 0f : 2f);
            if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", gear || fx ? 0f : 2f);
            if (gear) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            if (fx) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", fx ? "Transparent" : (gear ? "TransparentCutout" : "Opaque"));
            m.renderQueue = fx ? (additive ? 3100 : 3000) : (gear ? 2450 : 2000);
            if (fx)
            {
                Color tint = Color.white;
                float alpha = 1f;
                var fxSkin = HeirloomDatabase.CurrentSkin;
                if (matName == "karambit_holo") tint = Color.white;
                else if (matName == "karambit_plasma" || matName == "karambit_holocore" || matName == "karambit_holotech" || matName.EndsWith("_energy"))
                {
                    if (fxSkin == null) tint = new Color(1f, 0.42f, 0.78f, 1f);
                    else if (matName == "karambit_plasma") tint = fxSkin.Fx.Plasma;
                    else if (matName == "karambit_holocore") tint = fxSkin.Fx.HoloCore;
                    else if (matName == "karambit_holotech") tint = fxSkin.Fx.HoloTech;
                    else tint = fxSkin.Accent;
                    alpha = 0.85f;
                }
                else if (matName == "karambit_smear_trail" || matName == "karambit_smear_fx")
                    tint = fxSkin != null ? fxSkin.Fx.Smear : new Color(1f, 0.52f, 0.68f, 1f);
                else if (glass) { tint = new Color(0.72f, 0.9f, 1f, 1f); alpha = 0.35f; }
                if (m.HasProperty("_Tint")) m.SetColor("_Tint", tint);
                if (m.HasProperty("_Alpha")) m.SetFloat("_Alpha", alpha);
            }
        }
        MatCache[matName] = m;
        return m;
    }

    public static GameObject BuildRig(Transform parent, List<Renderer> outRenderers, out Transform[] bonesOut, out Transform root, out Renderer batteryRenderer)
    {
        EnsureLoaded();
        batteryRenderer = null;
        var rootGo = new GameObject("KarambitRig");
        root = rootGo.transform;
        root.SetParent(parent, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one;

        int nb = Bones.Count;
        var boneTransforms = new Transform[nb];
        var world = new Matrix4x4[nb];
        for (int i = 0; i < nb; i++)
        {
            var b = Bones[i];
            var go = new GameObject(b.name);
            var tr = go.transform;
            if (b.parent >= 0) tr.SetParent(boneTransforms[b.parent], false); else tr.SetParent(root, false);
            tr.localPosition = b.pos;
            tr.localRotation = b.rot;
            tr.localScale = b.scale;
            boneTransforms[i] = tr;
            var local = Matrix4x4.TRS(b.pos, b.rot, b.scale);
            world[i] = b.parent >= 0 ? world[b.parent] * local : local;
        }
        bonesOut = boneTransforms;
        var bindposes = new Matrix4x4[nb];
        for (int i = 0; i < nb; i++) bindposes[i] = world[i].inverse;
        var boneIndexByName = new Dictionary<string, int>(nb);
        for (int i = 0; i < nb; i++) if (!boneIndexByName.ContainsKey(Bones[i].name)) boneIndexByName[Bones[i].name] = i;

        var meshDefs = new List<MeshDef>();
        if (LoadedId == "raptors_claw")
        {
            meshDefs.Add(Meshes["ref"]);
            meshDefs.Add(Meshes["holo"]);
        }
        else if (LoadedId == KatarDatabase.Id)
        {
            var wants = new List<string> { "grip_" + KatarDatabase.GripSetId, "blade_" + KatarDatabase.BaseSetId, "power_" + KatarDatabase.PowerSetId };
            if (KatarDatabase.PowerSetId == "mob")
            {
                try { EnsureKatarBundle(); }
                catch (Exception e) { Plugin.Log?.LogWarning("[Karambit] Katar FX fallback: " + e.Message); }
                if (KatarFxShader != null)
                {
                    wants.Add("fx_power_core");
                    wants.Add("fx_power_glow");
                    wants.Add("fx_power_rays");
                    wants.Add("fx_eye_beam");
                    wants.Add("fx_eye_glow");
                }
            }
            foreach (var want in wants)
                if (Meshes.TryGetValue(want, out var part))
                    meshDefs.Add(part);
        }
        else
        {
            foreach (var md in Meshes.Values)
                if (!md.name.StartsWith("arms_", StringComparison.OrdinalIgnoreCase) && !md.name.StartsWith("voidwalker_arms", StringComparison.OrdinalIgnoreCase))
                    meshDefs.Add(md);
        }
        if (SharedArmMeshes.TryGetValue(ArmDatabase.CurrentId, out var armMesh)) meshDefs.Add(armMesh);
        foreach (var def in meshDefs)
        {
            var meshDir = string.IsNullOrEmpty(def.dir) ? Dir : def.dir;
            var bytes = File.ReadAllBytes(Path.Combine(meshDir, def.bin));
            int nv = BitConverter.ToInt32(bytes, 4);
            bool hasColor = bytes.Length >= 4 && bytes[0] == (byte)'M' && bytes[1] == (byte)'S' && bytes[2] == (byte)'H' && bytes[3] == (byte)'2';
            int triTotal = (bytes.Length - 12 - nv * (hasColor ? 68 : 64)) / 12;
            int off = 12;
            var pos = new Vector3[nv];
            var nrm = new Vector3[nv];
            var uv = new Vector2[nv];
            var col = hasColor ? new Color32[nv] : null;
            var bidx = new int[nv * 4];
            var bw = new float[nv * 4];
            var tris = new int[triTotal * 3];
            ReadVec3(bytes, off, pos); off += nv * 12;
            ReadVec3(bytes, off, nrm); off += nv * 12;
            for (int i = 0; i < nv; i++) uv[i] = new Vector2(BitConverter.ToSingle(bytes, off + i * 8), BitConverter.ToSingle(bytes, off + i * 8 + 4));
            off += nv * 8;
            Buffer.BlockCopy(bytes, off, bidx, 0, nv * 16); off += nv * 16;
            Buffer.BlockCopy(bytes, off, bw, 0, nv * 16); off += nv * 16;
            if (hasColor)
            {
                for (int i = 0; i < nv; i++)
                    col[i] = new Color32(bytes[off + i * 4], bytes[off + i * 4 + 1], bytes[off + i * 4 + 2], bytes[off + i * 4 + 3]);
                off += nv * 4;
            }
            Buffer.BlockCopy(bytes, off, tris, 0, triTotal * 12);
            if (def.boneNames != null && def.boneNames.Length > 0)
            {
                var remap = new int[def.boneNames.Length];
                for (int j = 0; j < remap.Length; j++)
                {
                    remap[j] = -1;
                    if (boneIndexByName.TryGetValue(def.boneNames[j], out var ni)) { remap[j] = ni; continue; }
                    int p = def.boneParents != null && j < def.boneParents.Length ? def.boneParents[j] : -1;
                    int guard = 0;
                    while (p >= 0 && p < def.boneNames.Length && guard++ < def.boneNames.Length)
                    {
                        if (boneIndexByName.TryGetValue(def.boneNames[p], out ni)) { remap[j] = ni; break; }
                        p = def.boneParents != null && p < def.boneParents.Length ? def.boneParents[p] : -1;
                    }
                }
                for (int i = 0; i < nv; i++)
                {
                    float sum = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        int src = bidx[i * 4 + k];
                        int ni = src >= 0 && src < remap.Length ? remap[src] : -1;
                        if (ni < 0 || bw[i * 4 + k] <= 0f) { bidx[i * 4 + k] = 0; bw[i * 4 + k] = 0f; }
                        else { bidx[i * 4 + k] = ni; sum += bw[i * 4 + k]; }
                    }
                    if (sum > 0f) for (int k = 0; k < 4; k++) bw[i * 4 + k] /= sum;
                    else { bidx[i * 4] = 0; bw[i * 4] = 1f; }
                }
            }
            for (int i = 0; i < nv; i++) { pos[i].x = -pos[i].x; nrm[i].x = -nrm[i].x; }
            if (LoadedId == KatarDatabase.Id && def.name.StartsWith("fx_", StringComparison.OrdinalIgnoreCase))
            {
                // Apex idle EFCT 0x2D3449F814EE4877, Render models: Radius Scale = 0.2.
                // The FX model origin after the x flip above; keep the five baked FX meshes at the original size.
                var fxOrigin = new Vector3(-0.26797254f, -0.37181078f, 0f);
                const float fxScale = 0.2f;
                for (int i = 0; i < nv; i++) pos[i] = fxOrigin + (pos[i] - fxOrigin) * fxScale;
            }
            for (int i = 0; i < tris.Length; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }

            var mesh = new Mesh { name = def.name };
            if (nv > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(pos);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            if (hasColor) mesh.colors32 = col;
            var weights = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                weights[i] = new BoneWeight
                {
                    boneIndex0 = bidx[i * 4], weight0 = bw[i * 4],
                    boneIndex1 = bidx[i * 4 + 1], weight1 = bw[i * 4 + 1],
                    boneIndex2 = bidx[i * 4 + 2], weight2 = bw[i * 4 + 2],
                    boneIndex3 = bidx[i * 4 + 3], weight3 = bw[i * 4 + 3]
                };
            }
            mesh.boneWeights = weights;
            mesh.bindposes = bindposes;

            var mats = new List<Material>();
            var subIdx = new List<int>();
            for (int si = 0; si < def.submeshes.Length; si++)
            {
                var sub = def.submeshes[si];
                if (LoadedId == "raptors_claw" && def.name == "ref.smd" && sub.material != "karambit_main") continue;
                bool isSharedArm = def.boneNames != null && def.boneNames.Length > 0;
                if (!isSharedArm && (ArmMaterialNames.Contains(sub.material) || IsArmMaterial(sub.material))) continue;
                string matName = sub.material;
                if (!isSharedArm && LoadedId == KatarDatabase.Id) matName = KatarMaterialName(matName);
                mats.Add(GetMaterial(matName));
                subIdx.Add(si);
            }
            mesh.subMeshCount = subIdx.Count;
            for (int k = 0; k < subIdx.Count; k++)
            {
                var sub = def.submeshes[subIdx[k]];
                var arr = new int[sub.count * 3];
                Array.Copy(tris, sub.start * 3, arr, 0, sub.count * 3);
                mesh.SetTriangles(arr, k);
            }
            if (LoadedId == KatarDatabase.Id) mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            var go = new GameObject("mesh_" + def.name);
            go.transform.SetParent(root, false);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = boneTransforms;
            smr.rootBone = boneTransforms[0];
            smr.sharedMaterials = mats.ToArray();
            smr.updateWhenOffscreen = true;
            smr.quality = SkinQuality.Bone4;
            smr.enabled = false;
            outRenderers.Add(smr);
            if (def.name.StartsWith("fx_", StringComparison.Ordinal))
            {
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }

            if (LoadedId == "raptors_claw" && def.name == "ref.smd")
            {
                var bIdx = new List<int>();
                for (int si = 0; si < def.submeshes.Length; si++)
                    if (def.submeshes[si].material != "karambit_main") bIdx.Add(si);
                if (bIdx.Count > 0)
                {
                    var bmesh = new Mesh { name = "ref_battery" };
                    if (nv > 65535) bmesh.indexFormat = IndexFormat.UInt32;
                    bmesh.SetVertices(pos);
                    bmesh.SetNormals(nrm);
                    bmesh.SetUVs(0, uv);
                    bmesh.boneWeights = weights;
                    bmesh.bindposes = bindposes;
                    var bmats = new List<Material>();
                    bmesh.subMeshCount = bIdx.Count;
                    for (int k = 0; k < bIdx.Count; k++)
                    {
                        var sub = def.submeshes[bIdx[k]];
                        var arr2 = new int[sub.count * 3];
                        Array.Copy(tris, sub.start * 3, arr2, 0, sub.count * 3);
                        bmesh.SetTriangles(arr2, k);
                        bmats.Add(GetMaterial(sub.material));
                    }
                    bmesh.RecalculateBounds();
                    var bgo = new GameObject("mesh_ref_battery");
                    bgo.transform.SetParent(root, false);
                    var bsmr = bgo.AddComponent<SkinnedMeshRenderer>();
                    bsmr.sharedMesh = bmesh;
                    bsmr.bones = boneTransforms;
                    bsmr.rootBone = boneTransforms[0];
                    bsmr.sharedMaterials = bmats.ToArray();
                    bsmr.updateWhenOffscreen = true;
                    bsmr.quality = SkinQuality.Bone4;
                    bsmr.enabled = false;
                    batteryRenderer = bsmr;
                }
            }
        }
        return rootGo;
    }

    static Vector3 MirrorX(Vector3 v) => new Vector3(-v.x, v.y, v.z);
    static Quaternion MirrorQ(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

    static string KatarMaterialName(string material)
    {
        int theme = Mathf.Clamp(KatarDatabase.ThemeIndex, 0, 6);
        if (material.StartsWith("kk_grip_", StringComparison.Ordinal))
            return "kk_grip_" + KatarDatabase.GripSetId + "_t" + KatarDatabase.GripTheme;
        if (material.StartsWith("kk_blade_", StringComparison.Ordinal))
            return "kk_blade_" + KatarDatabase.BaseSetId + "_t" + theme;
        if (material.StartsWith("kk_power_", StringComparison.Ordinal))
            return "kk_power_" + KatarDatabase.PowerSetId;
        return material;
    }

    static void ReadVec3(byte[] bytes, int off, Vector3[] dst)
    {
        for (int i = 0; i < dst.Length; i++)
            dst[i] = new Vector3(BitConverter.ToSingle(bytes, off + i * 12), BitConverter.ToSingle(bytes, off + i * 12 + 4), BitConverter.ToSingle(bytes, off + i * 12 + 8));
    }
}
