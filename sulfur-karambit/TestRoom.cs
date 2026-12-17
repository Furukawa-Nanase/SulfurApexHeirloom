using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SulfurKarambit;

// Test-only geometry and scene cleanup, not an effect. Enabled only when
// TestRoom.txt exists beside the plugin DLL. Builds a sealed lit box around
// the player's camera position in the gameplay scene so other effects can be
// inspected without the level lighting/background or falling snow.
public sealed class TestRoom : MonoBehaviour
{
    public const string ColorSettingName = "Karambit_TestRoomColor";
    public static readonly string[] ColorLabels = { "黑", "白", "灰", "红", "橙", "黄", "绿", "青", "蓝", "紫" };
    static readonly Color[] Palette =
    {
        new Color(0.02f, 0.02f, 0.02f), new Color(0.8f, 0.8f, 0.8f), new Color(0.27f, 0.27f, 0.27f),
        new Color(0.75f, 0.08f, 0.08f), new Color(0.85f, 0.42f, 0.05f), new Color(0.85f, 0.72f, 0.1f),
        new Color(0.1f, 0.65f, 0.2f), new Color(0.05f, 0.7f, 0.75f), new Color(0.1f, 0.3f, 0.9f), new Color(0.5f, 0.2f, 0.85f)
    };

    static TestRoom instance;
    readonly List<GameObject> disabledSnow = new List<GameObject>();
    GameObject root;
    Material mat;
    float nextSnowScan;
    bool snowScanned;
    public static int SelectedColorIndex { get; private set; }

    public static void EnableIfRequested()
    {
        if (instance != null) return;
        if (!File.Exists(Path.Combine(Plugin.PluginDir, "TestRoom.txt"))) return;
        var host = new GameObject("KarambitTestRoomHost");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<TestRoom>();
    }

    public static void SelectColor(int index)
    {
        SelectedColorIndex = Mathf.Clamp(index, 0, Palette.Length - 1);
        if (instance != null && instance.mat != null) instance.ApplyColor();
    }

    void Update()
    {
        if (root != null)
        {
            if (!snowScanned && Time.unscaledTime >= nextSnowScan)
            {
                nextSnowScan = Time.unscaledTime + 0.5f;
                DisableSnow();
            }
            return;
        }
        if (SceneManager.GetActiveScene().name != "GameScene") return;
        var cam = Camera.main;
        if (cam == null) return;
        try { Build(cam.transform.position); }
        catch (Exception e)
        {
            Plugin.Log.LogWarning("[Karambit] test room disabled: " + e.Message);
            Destroy(gameObject);
        }
    }

    void Build(Vector3 center)
    {
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null)
        {
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (candidate == null) continue;
                var s = candidate.shader;
                if (s != null && s.name == "Universal Render Pipeline/Lit" && s.isSupported && candidate.HasProperty("_BaseMap"))
                {
                    shader = s;
                    break;
                }
            }
        }
        if (shader != null)
        {
            mat = new Material(shader);
        }
        else
        {
            // Some builds strip both standalone unlit shaders. A primitive's
            // default material is guaranteed to be included; clone it.
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var source = temp.GetComponent<MeshRenderer>().sharedMaterial;
            mat = new Material(source);
            Destroy(temp);
            shader = mat.shader;
        }
        mat.name = "KarambitTestRoom";
        mat.renderQueue = 2000;
        ApplyColor();
        root = new GameObject("KarambitTestRoom");
        root.transform.position = center;
        const float half = 3.2f, drop = 1.0f, thick = 0.12f;
        float side = 2f * half + thick;
        float height = half + drop;
        float midY = (half - drop) * 0.5f;
        float sideH = height + thick;
        MakeBox(mat, "Back", new Vector3(0f, midY, half), new Vector3(side, sideH, thick));
        MakeBox(mat, "Front", new Vector3(0f, midY, -half), new Vector3(side, sideH, thick));
        MakeBox(mat, "Left", new Vector3(-half, midY, 0f), new Vector3(thick, sideH, side));
        MakeBox(mat, "Right", new Vector3(half, midY, 0f), new Vector3(thick, sideH, side));
        MakeBox(mat, "Floor", new Vector3(0f, -drop, 0f), new Vector3(side, thick, side));
        MakeBox(mat, "Ceiling", new Vector3(0f, half, 0f), new Vector3(side, thick, side));
        Plugin.Log.LogInfo("[Karambit] test room created at " + center + " shader=" + shader.name + " color=" + ColorLabels[SelectedColorIndex]);
        DisableSnow();
        nextSnowScan = Time.unscaledTime + 0.5f;
    }

    void ApplyColor()
    {
        if (mat == null) return;
        int index = Mathf.Clamp(SelectedColorIndex, 0, Palette.Length - 1);
        var color = Palette[index];
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_EmissionColor"))
        {
            if (index == 0)
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.DisableKeyword("_EMISSION");
            }
            else
            {
                mat.SetColor("_EmissionColor", color * 0.35f);
                mat.EnableKeyword("_EMISSION");
            }
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
    }

    void DisableSnow()
    {
        if (snowScanned) return;
        var vfxType = Type.GetType("UnityEngine.VFX.VisualEffect, UnityEngine.VFXModule");
        if (vfxType == null) return;
        foreach (var o in Resources.FindObjectsOfTypeAll(vfxType))
        {
            var c = o as Component;
            if (c == null || !c.gameObject.scene.IsValid() || !c.gameObject.activeInHierarchy) continue;
            var path = ScenePath(c.transform);
            var assetProp = vfxType.GetProperty("visualEffectAsset");
            var asset = assetProp != null ? assetProp.GetValue(o, null) as UnityEngine.Object : null;
            var hay = (path + " " + (asset != null ? asset.name : "")).ToLowerInvariant();
            if (!hay.Contains("snowfall") && !hay.Contains("fallingsnow")) continue;
            disabledSnow.Add(c.gameObject);
            c.gameObject.SetActive(false);
            Plugin.Log.LogInfo("[Karambit] test room falling snow disabled: " + path + " asset=" + (asset != null ? asset.name : "?"));
        }
        if (disabledSnow.Count > 0) snowScanned = true;
    }

    static string ScenePath(Transform t)
    {
        var s = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            s = t.name + "/" + s;
        }
        return s;
    }

    void MakeBox(Material mat, string label, Vector3 localPos, Vector3 size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "KarambitTestRoom" + label;
        var collider = go.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (root != null) Destroy(root);
        foreach (var go in disabledSnow)
            if (go != null) go.SetActive(true);
        disabledSnow.Clear();
    }
}
