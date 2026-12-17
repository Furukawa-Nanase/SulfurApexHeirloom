using System;
using System.Collections.Generic;
using PerfectRandom.Sulfur.Core.Effects;
using UnityEngine;
using UnityEngine.Rendering;

namespace SulfurKarambit;

public class KarambitView : MonoBehaviour
{
    public static KarambitView Instance;
    public bool Active;
    static readonly string[] KatarStandingAttacks = { "attack_idle_1", "attack_idle_2", "attack_idle_3", "attack_idle_4", "attack_idle_5", "attack_idle_6", "attack_idle_7" };
    enum State { Base, Inspect, Draw, Holster, Attack, Jump, Land, Recover }
    State state;
    Action onHolsterDone;
    public bool IsTransitioning => state == State.Draw || state == State.Holster;
    Transform root;
    Transform[] bones;
    readonly List<Renderer> ourRenderers = new List<Renderer>();
    Renderer batteryRenderer;
    bool renderersOn;
    Assets.ClipData cur;
    string curName;
    float time;
    bool loop;
    bool moveTrans;
    float fadeElapsed, fadeDuration;
    Vector3[] snapPos, snapScl;
    Quaternion[] snapRot;
    bool prevAir;
    bool attackQueued;
    bool inspectSprint, inspectNext, fastFinish;
    bool hitFired;
    float kickTimer, kickLen;
    Vector3 kickPos, kickRot;
    string lastInspect, lastDraw, lastHolster, lastAttack, lastJump, lastLand, lastRecover;
    Material matHolo, matEnergy;
    ParticleSystem sparks;
    Transform tip;
    Material templateMat;
    class TrailSide
    {
        public Transform bone;
        public Vector3 tipLocal, baseLocal;
        public readonly List<TrailSample> hist = new List<TrailSample>();
    }
    struct TrailSample
    {
        public float t, speed;
        public Vector3 tip, bas;
    }
    const float TrailLife = 0.16f;
    const float TrailMinSpeed = 90f * 0.01905f;
    const float TrailFullSpeed = 420f * 0.01905f;
    readonly List<TrailSide> trailSides = new List<TrailSide>();
    Mesh trailMesh;
    Renderer trailRenderer;
    public string CurrentClip => curName;

    static string Pick(string[] pool, ref string last)
    {
        if (pool == null || pool.Length == 0) return "";
        int idx = 0;
        if (pool.Length > 1)
        {
            do { idx = UnityEngine.Random.Range(0, pool.Length); } while (pool[idx] == last);
        }
        last = pool[idx];
        return pool[idx];
    }

    static void AddValid(List<string> list, string[] pool)
    {
        if (pool == null) return;
        foreach (var n in pool)
            if (!string.IsNullOrEmpty(n) && !list.Contains(n) && Assets.GetClip(n) != null) list.Add(n);
    }

    static string PickTag(string tag, string[] fallback, ref string last)
    {
        var list = new List<string>();
        AddValid(list, Plugin.GetClipsForTag(tag));
        if (list.Count == 0) AddValid(list, fallback);
        return Pick(list.ToArray(), ref last);
    }

    static string PickTags(string[] tags, string[] fallback, ref string last)
    {
        var list = new List<string>();
        foreach (var tag in tags) AddValid(list, Plugin.GetClipsForTag(tag));
        if (list.Count == 0) AddValid(list, fallback);
        return Pick(list.ToArray(), ref last);
    }

    static string PickTagOrEmpty(string tag, ref string last)
    {
        var list = new List<string>();
        AddValid(list, Plugin.GetClipsForTag(tag));
        return list.Count == 0 ? null : Pick(list.ToArray(), ref last);
    }

    public static KarambitView Create(Transform parent, Material template)
    {
        var go = new GameObject("KarambitViewRoot");
        go.transform.SetParent(parent, false);
        var v = go.AddComponent<KarambitView>();
        v.Build(template);
        Instance = v;
        return v;
    }

    void Build(Material template)
    {
        templateMat = template;
        Assets.FallbackMat = template;
        Plugin.Log.LogInfo("[Karambit] template shader=" + (template != null && template.shader != null ? template.shader.name : "null"));
        root = transform;
        ApplyTransform();
        try
        {
            Assets.BuildRig(transform, ourRenderers, out bones, out _, out batteryRenderer);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogError("[Karambit] BuildRig failed: " + e);
            return;
        }
        if (bones != null)
        {
            snapPos = new Vector3[bones.Length];
            snapRot = new Quaternion[bones.Length];
            snapScl = new Vector3[bones.Length];
            BuildEffects();
        }
        Plugin.Log.LogInfo("[Karambit] rig built, bones=" + (bones != null ? bones.Length : 0) + ", renderers=" + ourRenderers.Count + ", fov=" + (Camera.main != null ? Camera.main.fieldOfView : 0f));
        SetRenderers(false);
        prevAir = Plugin.IsAirborneNow();
        PlayBase();
    }

    KatarLight katarLight;
    void OnDestroy() => katarLight?.Dispose();

    void BuildEffects()
    {
        if (Assets.LoadedId == KatarDatabase.Id)
        {
            katarLight = null;
            Plugin.Log?.LogInfo("[Karambit] Katar isolation: procedural FX disabled");
            return;
        }
        if (Assets.LoadedId == "raptors_claw") return;
        Assets.GetMaterial(Assets.MainMaterial);
        matHolo = Assets.HasMaterial("karambit_holo") ? Assets.GetMaterial("karambit_holo") : null;
        matEnergy = Assets.HasMaterial("kprop_v_loot_wep_iso_shield_battery_energy") ? Assets.GetMaterial("kprop_v_loot_wep_iso_shield_battery_energy") : null;
        int bladeIdx = Array.FindIndex(bones, b => b != null && (b.name == "def_knife_blade" || b.name.ToLowerInvariant().Contains("blade") || b.name.ToLowerInvariant().Contains("tip")));
        if (bladeIdx < 0 && bones.Length > 6) bladeIdx = 6;
        if (bladeIdx >= 0)
        {
            var tipGo = new GameObject("KarambitBladeTip");
            tip = tipGo.transform;
            tip.SetParent(bones[bladeIdx], false);
            tip.localPosition = Assets.LoadedId == "razors_edge" ? new Vector3(0f, -0.04229f, -0.29470f) : Vector3.zero;
        }
        if (Assets.LoadedId == "razors_edge") BuildRazorTrail();
        var sg = new GameObject("KarambitSparks");
        sg.transform.SetParent(transform, false);
        sparks = sg.AddComponent<ParticleSystem>();
        var main = sparks.main;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = 0.22f;
        main.startSpeed = 0.7f;
        main.startSize = 0.018f;
        var sparksSkin = HeirloomDatabase.CurrentSkin;
        main.startColor = sparksSkin != null ? sparksSkin.Accent : new Color(1f, 0.42f, 0.72f, 1f);
        main.maxParticles = 32;
        main.gravityModifier = 0.3f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = sparks.emission;
        em.enabled = false;
        var sh = sparks.shape;
        sh.enabled = false;
        var psr = sg.GetComponent<ParticleSystemRenderer>();
        string sparkMat = "karambit_holocore";
        if (!Assets.HasMaterial(sparkMat))
        {
            sparkMat = Assets.MainMaterial;
            foreach (var kv in Assets.MaterialDefs)
                if (kv.Value != null && kv.Value.additive) { sparkMat = kv.Key; break; }
        }
        psr.sharedMaterial = Assets.GetMaterial(sparkMat);
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    void BuildRazorTrail()
    {
        if (!Assets.HasMaterial("katana_trail")) return;
        var mat = Assets.GetMaterial("katana_trail");
        if (mat == null) return;
        var go = new GameObject("KatanaTrail");
        go.transform.SetParent(transform, false);
        trailMesh = new Mesh { name = "KatanaTrailMesh" };
        trailMesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = trailMesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = LightProbeUsage.Off;
        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mr.enabled = false;
        trailRenderer = mr;
        ourRenderers.Add(mr);
        trailSides.Clear();
        AddTrailSide("def_blade_long", new Vector3(0f, -0.04229f, -0.29470f), new Vector3(0f, -0.04229f, -0.01143f));
        AddTrailSide("def_blade_short", new Vector3(0f, -0.03611f, -0.19934f), new Vector3(0f, -0.03611f, -0.01143f));
    }

    void AddTrailSide(string boneName, Vector3 tipLocal, Vector3 baseLocal)
    {
        if (bones == null) return;
        foreach (var b in bones)
            if (b != null && b.name == boneName)
            {
                trailSides.Add(new TrailSide { bone = b, tipLocal = tipLocal, baseLocal = baseLocal });
                return;
            }
    }

    void UpdateTrail()
    {
        if (trailMesh == null) return;
        if (!renderersOn || !Active || root == null) { ClearTrail(); return; }
        float now = Time.time;
        foreach (var s in trailSides)
        {
            if (s.bone == null) continue;
            Vector3 tipNow = root.InverseTransformPoint(s.bone.TransformPoint(s.tipLocal));
            Vector3 baseNow = root.InverseTransformPoint(s.bone.TransformPoint(s.baseLocal));
            if (s.hist.Count == 0)
                s.hist.Add(new TrailSample { t = now, tip = tipNow, bas = baseNow, speed = 0f });
            else
            {
                var last = s.hist[s.hist.Count - 1];
                float dt = now - last.t;
                if (dt >= 0.004f)
                {
                    float spd = (tipNow - last.tip).magnitude / Mathf.Max(dt, 0.001f);
                    s.hist.Add(new TrailSample { t = now, tip = tipNow, bas = baseNow, speed = spd });
                }
            }
            while (s.hist.Count > 0 && now - s.hist[0].t > TrailLife) s.hist.RemoveAt(0);
        }
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var cols = new List<Color>();
        var tris = new List<int>();
        foreach (var s in trailSides)
        {
            for (int j = 1; j < s.hist.Count; j++)
            {
                var p = s.hist[j - 1];
                var q = s.hist[j];
                if ((p.speed + q.speed) * 0.5f < TrailMinSpeed) continue;
                float u0 = Mathf.Clamp01((now - p.t) / TrailLife);
                float u1 = Mathf.Clamp01((now - q.t) / TrailLife);
                float a0 = Mathf.Clamp01((p.speed - TrailMinSpeed) / (TrailFullSpeed - TrailMinSpeed)) * (1f - u0);
                float a1 = Mathf.Clamp01((q.speed - TrailMinSpeed) / (TrailFullSpeed - TrailMinSpeed)) * (1f - u1);
                int vi = verts.Count;
                verts.Add(p.tip); uvs.Add(new Vector2(u0, 0f)); cols.Add(new Color(1f, 1f, 1f, a0));
                verts.Add(q.tip); uvs.Add(new Vector2(u1, 0f)); cols.Add(new Color(1f, 1f, 1f, a1));
                verts.Add(q.bas); uvs.Add(new Vector2(u1, 1f)); cols.Add(new Color(1f, 1f, 1f, a1));
                verts.Add(p.bas); uvs.Add(new Vector2(u0, 1f)); cols.Add(new Color(1f, 1f, 1f, a0));
                tris.Add(vi); tris.Add(vi + 1); tris.Add(vi + 2);
                tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 3);
            }
        }
        trailMesh.Clear();
        if (verts.Count == 0) return;
        trailMesh.SetVertices(verts);
        trailMesh.SetUVs(0, uvs);
        trailMesh.SetColors(cols);
        trailMesh.SetTriangles(tris, 0);
        trailMesh.RecalculateBounds();
    }

    void ClearTrail()
    {
        if (trailMesh != null) trailMesh.Clear();
        for (int i = 0; i < trailSides.Count; i++) trailSides[i].hist.Clear();
    }

    void LateUpdate()
    {
        if (katarLight != null && Active && renderersOn && cur != null)
        {
            try
            {
                katarLight.Tick(curName, time, cur.def.dur, Time.time, state == State.Attack,
                    KatarDatabase.PowerIndex, KatarDatabase.EffectIndex, Plugin.BladeGlow, Plugin.KatarBladeFx);
            }
            catch (Exception e)
            {
                katarLight.Dispose();
                katarLight = null;
                Plugin.Log?.LogWarning("[Karambit] KatarLight disabled: " + e.Message);
            }
        }
        if (trailMesh != null) UpdateTrail();
    }

    void UpdateEffects()
    {
        float t = Time.unscaledTime;
        var skin = HeirloomDatabase.CurrentSkin;
        if (matHolo != null)
        {
            float p = 0.68f + 0.32f * (0.5f + 0.5f * Mathf.Sin(t * 6f));
            if (matHolo.HasProperty("_Tint")) matHolo.SetColor("_Tint", new Color(p, p, p, 1f));
            if (matHolo.HasProperty("_Alpha")) matHolo.SetFloat("_Alpha", p);
        }
        if (matEnergy != null && matEnergy.HasProperty("_Tint"))
        {
            float p = 0.72f + 0.28f * (0.5f + 0.5f * Mathf.Sin(t * 5.2f));
            Color accent = skin != null ? skin.Accent : new Color(1f, 0.42f, 0.78f);
            matEnergy.SetColor("_Tint", new Color(accent.r * p, accent.g * p, accent.b * p, 1f));
        }
    }

    void ApplyTransform()
    {
        float k = 0f;
        if (kickTimer > 0f)
        {
            k = kickTimer / kickLen;
            k *= k;
            kickTimer -= Time.deltaTime;
        }
        transform.localPosition = new Vector3(Plugin.OffX, Plugin.OffY, Plugin.OffZ) + kickPos * k;
        transform.localRotation = Quaternion.Euler(kickRot * k);
        // Inspection motion comes from the clip. Never rotate the game camera.
        float s = Plugin.ModelScale > 0.01f ? Plugin.ModelScale : 1f;
        transform.localScale = new Vector3(s, s, s);
    }

    public void ReloadForHeirloom()
    {
        bool wasActive = Active;
        katarLight?.Dispose();
        katarLight = null;
        Assets.UseHeirloom(HeirloomDatabase.Current.Id);
        Assets.ClearMaterialCache();
        DeactivateImmediate();
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);
        ourRenderers.Clear();
        batteryRenderer = null;
        bones = null;
        snapPos = null;
        snapRot = null;
        snapScl = null;
        cur = null;
        curName = null;
        tip = null;
        sparks = null;
        matHolo = null;
        matEnergy = null;
        if (trailMesh != null) Destroy(trailMesh);
        trailMesh = null;
        trailRenderer = null;
        trailSides.Clear();
        if (templateMat == null) return;
        Build(templateMat);
        if (wasActive)
        {
            Active = true;
            SetRenderers(true);
            PlayBase();
        }
    }

    public void Activate()
    {
        Active = true;
        attackQueued = false;
        SetRenderers(true);
        state = State.Draw;
        bool sprinting = Plugin.IsSprintingNow();
        string draw = sprinting
            ? PickTags(new[] { "切出", "奔跑切出" }, Plugin.DrawSprinting, ref lastDraw)
            : PickTag("切出", Plugin.DrawStanding, ref lastDraw);
        Play(draw, false);
    }

    public void BeginHolster(Action onDone)
    {
        if (!Active || IsTransitioning || IsAttackLocked) return;
        onHolsterDone = onDone;
        state = State.Holster;
        Play(PickTag("收起", Plugin.HolsterStanding, ref lastHolster), false);
    }

    public void DeactivateImmediate()
    {
        Active = false;
        state = State.Base;
        attackQueued = false;
        onHolsterDone = null;
        SetRenderers(false);
        KarambitAudio.Stop();
        cur = null;
        curName = null;
    }

    public bool BeginNativeMeleeAttack()
    {
        if (!Active)
        {
            Active = true;
            attackQueued = false;
            onHolsterDone = null;
            state = State.Base;
            SetRenderers(true);
        }
        if (state == State.Draw || state == State.Holster || state == State.Attack)
            return false;
        return StartAttack(false);
    }

    public void SetVisible(bool v)
    {
        SetRenderers(v && Active);
    }

    void SetRenderers(bool v)
    {
        renderersOn = v;
        if (!v) katarLight?.Hide();
        foreach (var r in ourRenderers) if (r != null && r.enabled != v) r.enabled = v;
        if (batteryRenderer != null)
            batteryRenderer.enabled = v && Active && curName == "apex_inspect_cellspin";
        if (sparks != null && !v) sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (!v) ClearTrail();
    }

    public bool TestPlay(string name, bool loopClip)
    {
        if (!Active) return false;
        if (Assets.GetClip(name) == null) return false;
        attackQueued = false;
        state = State.Inspect;
        Play(name, loopClip);
        return true;
    }

    public bool CanAct => Active;
    public bool CanInspect => Active && state != State.Attack && state != State.Recover;
    public bool IsAttackLocked => state == State.Attack || state == State.Recover;
    public bool IsAttacking => state == State.Attack;

    public bool BeginActivation()
    {
        if (!CanInspect || Assets.LoadedId != KatarDatabase.Id || KatarDatabase.EffectIndex == 0 ||
            Assets.GetClip("apex_activate") == null) return false;
        state = State.Inspect;
        Play("apex_activate", false);
        return true;
    }

    public bool BeginInspect(bool sprinting, bool allowAccelerate = true)
    {
        if (!CanInspect) return false;
        if (allowAccelerate && state == State.Inspect && inspectSprint)
        {
            inspectNext = true;
            fastFinish = true;
            return true;
        }
        string name = sprinting ? PickTagOrEmpty("奔跑时检视", ref lastInspect) : null;
        bool sprintClip = !string.IsNullOrEmpty(name);
        if (!sprintClip) name = PickTag("静止检视", Plugin.InspectClips, ref lastInspect);
        if (string.IsNullOrEmpty(name) || Assets.GetClip(name) == null) return false;
        state = State.Inspect;
        Play(name, false);
        inspectSprint = sprintClip;
        return true;
    }

    bool TryRecover()
    {
        var list = new List<string>();
        AddValid(list, Plugin.GetClipsForTag("近战后摇"));
        if (list.Count == 0) return false;
        string name = Pick(list.ToArray(), ref lastRecover);
        state = State.Recover;
        Play(name, false);
        return true;
    }

    public bool BeginAttack(bool shove)
    {
        if (!Active) return false;
        if (state == State.Attack)
        {
            attackQueued = true;
            return false;
        }
        if (state == State.Draw || state == State.Holster) return false;
        return StartAttack(shove);
    }

    public bool QueueAttack()
    {
        if (state != State.Attack) return false;
        attackQueued = true;
        return true;
    }

    bool StartAttack(bool shove)
    {
        string name;
        if (shove) name = Pick(new[] { "shove" }, ref lastAttack);
        else if (Plugin.IsAirborneNow()) name = PickTag("跳跃近战", Plugin.AttackAir, ref lastAttack);
        else if (HeirloomDatabase.Current.Id == KatarDatabase.Id)
        {
            string[] pool;
            if (Plugin.IsSlidingNow()) pool = new[] { "apex_melee_slide" };
            else if (Plugin.IsCrouchingNow()) pool = new[] { "apex_melee_crouch", "apex_melee_crouch_2" };
            else if (Plugin.IsSprintingNow()) pool = new[] { "apex_melee_sprint", "apex_melee_sprint_2", "apex_melee_sprint_3" };
            else pool = KatarStandingAttacks;
            var list = new List<string>();
            AddValid(list, pool);
            name = list.Count > 0 ? Pick(list.ToArray(), ref lastAttack) : PickTag("攻击", Plugin.AttackStanding, ref lastAttack);
        }
        else name = PickTag("攻击", Plugin.AttackStanding, ref lastAttack);
        if (Assets.GetClip(name) == null) return false;
        attackQueued = false;
        state = State.Attack;
        Play(name, false);
        MeleeBridge.OnAttackClipStarted();
        return true;
    }

    static string BaseWant()
    {
        if (Plugin.IsAirborneNow()) return Plugin.IsSprintingNow() ? "apex_idle_airsprint" : "apex_idle_air";
        if (Plugin.IsSlidingNow()) return "apex_sprintslide";
        if (Plugin.IsCrouchingNow()) return "apex_crouch";
        if (Plugin.IsSprintingNow()) return "sprint";
        return "idle";
    }

    void PlayBase()
    {
        string want = BaseWant();
        if (Assets.GetClip(want) == null) want = "idle";
        Play(want, true);
    }

    void Update()
    {
        ApplyTransform();
        UpdateEffects();
        if (!Active || cur == null) return;
        bool air = Plugin.IsAirborneNow();
        bool airChanged = air != prevAir;
        prevAir = air;
        if (airChanged && (state == State.Base || state == State.Inspect || state == State.Jump))
        {
            if (air)
            {
                string jn = Plugin.IsSprintingNow()
                    ? PickTag("奔跑跳跃", Plugin.JumpSprint, ref lastJump)
                    : PickTag("原地跳跃/行走跳跃", Plugin.JumpSliding, ref lastJump);
                if (Assets.GetClip(jn) != null) { state = State.Jump; Play(jn, false); }
            }
            else if (Plugin.IsSprintingNow())
            {
                moveTrans = false;
                state = State.Base;
                PlayBase();
            }
            else
            {
                string ln = PickTag("落地", Plugin.LandNormal, ref lastLand);
                if (Assets.GetClip(ln) != null) { state = State.Land; Play(ln, false); }
            }
        }
        float speed = 1f;
        if (state == State.Inspect)
        {
            if (inspectSprint) speed *= 1.2f;
            if (fastFinish) speed *= 5f;
            KarambitAudio.SyncInspect(speed,time);
        }
        time += Time.deltaTime * speed;
        if (fadeElapsed < fadeDuration) fadeElapsed += Time.deltaTime;
        if (state == State.Attack && !hitFired && cur.def.hitS >= 0f && time >= cur.def.hitS)
        {
            hitFired = true;
            TriggerHitShake();
        }
        if (state == State.Attack) MeleeBridge.OnAttackTime(cur.def, time);
        if (state == State.Attack && attackQueued)
        {
            float cut = cur.def.hitE >= 0f ? cur.def.hitE + 0.1f : cur.def.dur;
            if (time >= cut)
            {
                attackQueued = false;
                StartAttack(false);
            }
        }
        float dur = cur.def.dur;
        if (time >= dur)
        {
            if (loop) time %= dur;
            else if (state == State.Holster)
            {
                var cb = onHolsterDone;
                DeactivateImmediate();
                cb?.Invoke();
                return;
            }
            else if (state == State.Attack)
            {
                if (MeleeBridge.Active && MeleeBridge.CompleteAfterAttack(this)) return;
                bool next = attackQueued;
                attackQueued = false;
                if (!(next && StartAttack(false)) && !TryRecover())
                {
                    moveTrans = false;
                    state = State.Base;
                    PlayBase();
                }
            }
            else if (state == State.Inspect && inspectNext)
            {
                string next = PickTag("奔跑时检视", Plugin.InspectClips, ref lastInspect);
                if (Assets.GetClip(next) != null)
                {
                    state = State.Inspect;
                    Play(next, false);
                    inspectSprint = true;
                }
                else
                {
                    moveTrans = false;
                    state = State.Base;
                    PlayBase();
                }
            }
            else
            {
                moveTrans = false;
                state = State.Base;
                PlayBase();
            }
        }
        if (state == State.Base && !moveTrans)
        {
            string want = BaseWant();
            if (Assets.GetClip(want) == null) want = "idle";
            if (curName != want)
            {
                if (!TryMoveTransition(curName, want)) Play(want, true);
            }
        }
        ApplyPose(cur, time);
    }

    bool TryMoveTransition(string from, string to)
    {
        if (from == "apex_crouch" || to == "apex_crouch") return false;
        string tr = null;
        if (from == "idle" && to == "sprint") tr = "apex_idle_to_sprint";
        else if (from == "sprint" && to == "idle") tr = "apex_sprint_to_idle";
        else if (from == "idle" && to == "apex_crouch") tr = "apex_idle_to_crouch";
        else if (from == "apex_crouch" && to == "idle") tr = "apex_crouch_to_idle";
        else if (from == "apex_crouch" && to == "sprint") tr = "apex_crouch_to_sprint";
        else if (from == "sprint" && to == "apex_crouch") tr = "apex_sprint_to_crouch";
        if (tr == null || Assets.GetClip(tr) == null) return false;
        Play(tr, false);
        moveTrans = true;
        return true;
    }

    public void Play(string name, bool loopClip)
    {
        var cd = Assets.GetClip(name);
        if (cd == null)
        {
            cd = Assets.GetClip("idle");
            if (cd == null) return;
            name = "idle";
        }
        if (cur != null && bones != null && snapPos != null && Plugin.FadeTime > 0.001f)
        {
            int n = Mathf.Min(bones.Length, snapPos.Length);
            for (int i = 0; i < n; i++)
            {
                if (bones[i] == null) continue;
                snapPos[i] = bones[i].localPosition;
                snapRot[i] = bones[i].localRotation;
                snapScl[i] = bones[i].localScale;
            }
            fadeElapsed = 0f;
            fadeDuration = Plugin.FadeTime;
        }
        else
        {
            fadeElapsed = fadeDuration = 0f;
        }
        moveTrans = false;
        bool completed = cur != null && !loop && time >= cur.def.dur;
        cur = cd;
        curName = name;
        if (batteryRenderer != null)
            batteryRenderer.enabled = renderersOn && Active && name == "apex_inspect_cellspin";
        time = 0f;
        loop = loopClip || cd.def.loop;
        fastFinish = false;
        inspectNext = false;
        inspectSprint = false;
        hitFired = false;
        KarambitAudio.PlayForClip(name, completed);
    }

    void TriggerHitShake()
    {
        try
        {
            var em = EffectsManager.Instance;
            if (em != null && Plugin.ShakeMagnitude > 0f)
                em.ScreenShakeOnce(Plugin.ShakeMagnitude, Plugin.ShakeRoughness, Plugin.ShakeFadeIn, Plugin.ShakeFadeOut);
        }
        catch (Exception e) { Plugin.Log?.LogWarning("ScreenShake: " + e.Message); }
        kickLen = 0.14f;
        kickTimer = kickLen;
        float sx = UnityEngine.Random.Range(-1f, 1f);
        kickPos = new Vector3(0.012f * sx, 0.01f, -0.035f);
        kickRot = new Vector3(-5f, 3f * sx, 4f * sx);
        if (sparks != null && tip != null)
        {
            sparks.transform.position = tip.position;
            sparks.Emit(6);
        }
    }

    void ApplyPose(Assets.ClipData cd, float t)
    {
        if (bones == null) return;
        float f = t * Assets.Fps;
        int i0 = Mathf.Clamp((int)f, 0, cd.nf - 1);
        int i1 = Mathf.Min(i0 + 1, cd.nf - 1);
        float a = Mathf.Clamp01(f - i0);
        int nb = cd.nb;
        var data = cd.data;
        int bmax = Mathf.Min(nb, bones.Length);
        int base0 = i0 * nb * 10;
        int base1 = i1 * nb * 10;
        bool blending = fadeDuration > 0.001f && fadeElapsed < fadeDuration && snapPos != null;
        float w = blending ? Mathf.SmoothStep(0f, 1f, fadeElapsed / fadeDuration) : 1f;
        for (int b = 0; b < bmax; b++)
        {
            var tr = bones[b];
            if (tr == null) continue;
            int p0 = base0 + b * 10;
            int p1 = base1 + b * 10;
            var pos = new Vector3(Mathf.Lerp(data[p0], data[p1], a), Mathf.Lerp(data[p0 + 1], data[p1 + 1], a), Mathf.Lerp(data[p0 + 2], data[p1 + 2], a));
            var q0 = new Quaternion(data[p0 + 3], data[p0 + 4], data[p0 + 5], data[p0 + 6]);
            var q1 = new Quaternion(data[p1 + 3], data[p1 + 4], data[p1 + 5], data[p1 + 6]);
            var q = Quaternion.Slerp(q0, q1, a);
            var sc = new Vector3(Mathf.Lerp(data[p0 + 7], data[p1 + 7], a), Mathf.Lerp(data[p0 + 8], data[p1 + 8], a), Mathf.Lerp(data[p0 + 9], data[p1 + 9], a));
            if (blending && b < snapPos.Length)
            {
                pos = Vector3.Lerp(snapPos[b], pos, w);
                q = Quaternion.Slerp(snapRot[b], q, w);
                sc = Vector3.Lerp(snapScl[b], sc, w);
            }
            tr.localPosition = pos;
            tr.localRotation = q;
            tr.localScale = sc;
        }
    }
}
