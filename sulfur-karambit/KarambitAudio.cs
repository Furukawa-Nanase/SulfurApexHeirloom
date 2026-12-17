using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using PerfectRandom.Sulfur.Core.Audio;
using UnityEngine;

namespace SulfurKarambit;

public static class KarambitAudio
{
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static readonly Dictionary<string, string[]> events = new Dictionary<string, string[]>
    {
        { "Draw.Plain", new[] { "karambit_mvmt_draw_2ch.wav" } },
        { "Draw.First", new[] { "karambit_mvmt_draw_first_2ch.wav" } },
        { "Draw.Spin", new[] { "karambit_mvmt_draw_spin_2ch.wav" } },
        { "Draw.Sharp", new[] { "karambit_mvmt_draw_sharp_2ch.wav" } },
        { "Draw.OpenSpin", new[] { "karambit_mvmt_draw_open_spin_2ch.wav" } },
        { "Draw.FingerSpin", new[] { "karambit_mvmt_draw_fingerspin_2ch.wav" } },
        { "Draw.BackhandSpin", new[] { "karambit_mvmt_draw_backhand_spin_2ch.wav" } },
        { "Draw.Double", new[] { "karambit_mvmt_draw_double_2ch.wav" } },
        { "DrawSprint", new[] { "karambit_mvmt_drawsprint_simple_2ch.wav" } },
        { "DrawSprint.FlickOpen", new[] { "karambit_mvmt_drawsprint_flickopen_2ch.wav" } },
        { "DrawSprint.FlickForward", new[] { "karambit_mvmt_drawsprint_flickforward_2ch.wav" } },
        { "DrawSprint.Toss", new[] { "karambit_mvmt_drawsprint_toss_2ch.wav" } },
        { "DrawSprint.ThumbSwitch", new[] { "karambit_mvmt_drawsprint_thumbswitch_2ch.wav" } },
        { "Holster", new[] { "karambit_mvmt_holster_01_2ch.wav", "karambit_mvmt_holster_02_2ch.wav", "karambit_mvmt_holster_03_2ch.wav" } },
        { "Raise", new[] { "karambit_mvmt_raise_01_2ch.wav", "karambit_mvmt_raise_02_2ch.wav", "karambit_mvmt_raise_03_2ch.wav", "karambit_mvmt_raise_04_2ch.wav", "karambit_mvmt_raise_05_2ch.wav" } },
        { "SprintRaise", new[] { "karambit_mvmt_sprintraise_01_2ch.wav", "karambit_mvmt_sprintraise_02_2ch.wav", "karambit_mvmt_sprintraise_03_2ch.wav" } },
        { "MeleeRaise", new[] { "karambit_mvmt_meleeraise1_01_2ch.wav", "karambit_mvmt_meleeraise1_02_2ch.wav", "karambit_mvmt_meleeraise1_03_2ch.wav" } },
        { "MeleeRaise2", new[] { "karambit_mvmt_meleeraise2_01_2ch.wav", "karambit_mvmt_meleeraise2_02_2ch.wav", "karambit_mvmt_meleeraise2_03_2ch.wav" } },
        { "IdleToSprint", new[] { "karambit_mvmt_idle_to_sprint_01_2ch.wav", "karambit_mvmt_idle_to_sprint_02_2ch.wav", "karambit_mvmt_idle_to_sprint_03_2ch.wav", "karambit_mvmt_idle_to_sprint_04_2ch.wav", "karambit_mvmt_idle_to_sprint_05_2ch.wav", "karambit_mvmt_idle_to_sprint_06_2ch.wav" } },
        { "IdleToCrouch", new[] { "karambit_mvmt_idle_to_crouch_01_2ch.wav", "karambit_mvmt_idle_to_crouch_02_2ch.wav", "karambit_mvmt_idle_to_crouch_03_2ch.wav" } },
        { "CrouchToIdle", new[] { "karambit_mvmt_crouch_to_idle_01_2ch.wav", "karambit_mvmt_crouch_to_idle_02_2ch.wav", "karambit_mvmt_crouch_to_idle_03_2ch.wav" } },
        { "CrouchToSprint", new[] { "karambit_mvmt_crouch_to_sprint_01_2ch.wav", "karambit_mvmt_crouch_to_sprint_02_2ch.wav", "karambit_mvmt_crouch_to_sprint_03_2ch.wav" } },
        { "SprintToSlide", new[] { "karambit_mvmt_sprint_to_slide_01_2ch.wav", "karambit_mvmt_sprint_to_slide_02_2ch.wav", "karambit_mvmt_sprint_to_slide_03_2ch.wav" } },
        { "Melee0", new[] { "karambit_mvmt_melee0_01_2ch.wav", "karambit_mvmt_melee0_02_2ch.wav", "karambit_mvmt_melee0_03_2ch.wav" } },
        { "Melee1", new[] { "karambit_mvmt_melee1_01_2ch.wav", "karambit_mvmt_melee1_02_2ch.wav", "karambit_mvmt_melee1_03_2ch.wav" } },
        { "Melee2", new[] { "karambit_mvmt_melee2_01_2ch.wav", "karambit_mvmt_melee2_02_2ch.wav", "karambit_mvmt_melee2_03_2ch.wav" } },
        { "Melee3", new[] { "karambit_mvmt_melee3_01_2ch.wav", "karambit_mvmt_melee3_02_2ch.wav", "karambit_mvmt_melee3_03_2ch.wav" } },
        { "Melee4", new[] { "karambit_mvmt_melee4_01_2ch.wav", "karambit_mvmt_melee4_02_2ch.wav", "karambit_mvmt_melee4_03_2ch.wav" } },
        { "MeleeCrouchFriendly", new[] { "karambit_mvmt_melee_crouch_friendly_01_2ch.wav", "karambit_mvmt_melee_crouch_friendly_02_2ch.wav", "karambit_mvmt_melee_crouch_friendly_03_2ch.wav" } },
        { "DoorStab", new[] { "karambit_mvmt_melee_door_stab_01_2ch.wav", "karambit_mvmt_melee_door_stab_02_2ch.wav", "karambit_mvmt_melee_door_stab_03_2ch.wav" } },
        { "FingerGun", new[] { "karambit_mvmt_melee_fingergun_2ch.wav" } },
        { "Inspect.Generic", new[] { "karambit_mvmt_inspect_generic_2ch.wav" } },
        { "Inspect.Holo", new[] { "karambit_mvmt_inspect_holo_2ch.wav" } },
        { "Inspect.CellSpin", new[] { "karambit_mvmt_inspect_cellspin_2ch.wav" } },
        { "Inspect.BrepicSpin", new[] { "karambit_mvmt_inspect_brepicspin_2ch.wav" } },
        { "Inspect.Oops", new[] { "karambit_mvmt_inspect_oops_2ch.wav" } },
        { "Inspect.OopsSike", new[] { "karambit_mvmt_inspect_oopssike_2ch.wav" } },
    };

    class SoundConfig
    {
        public string dir;
        public Dictionary<string, string[]> eventMap;
        public Dictionary<string, string> clipMap;
    }
    static readonly Dictionary<string, SoundConfig> configs = new Dictionary<string, SoundConfig>();
    static readonly Dictionary<string, string> soundDirs = new Dictionary<string, string>
    {
        { "gibraltar_bat", "bat" }, { "razors_edge", "razors_edge" },
        { "kobalt_katar", "katar" },
    };

    static SoundConfig GetConfig(string id)
    {
        if (configs.TryGetValue(id, out var cfg)) return cfg;
        cfg = null;
        try
        {
            string dirName;
            if (!soundDirs.TryGetValue(id, out dirName)) dirName = id;
            string dir = Path.Combine(Plugin.PluginDir ?? ".", "sounds", dirName);
            string path = Path.Combine(dir, "sounds.json");
            if (File.Exists(path))
            {
                var root = JObject.Parse(File.ReadAllText(path));
                var eventMap = new Dictionary<string, string[]>();
                if (root["events"] is JObject ev)
                    foreach (var p in ev.Properties())
                        if (p.Value is JArray arr)
                        {
                            var files = new List<string>();
                            foreach (var v in arr) files.Add(v.ToString());
                            eventMap[p.Name] = files.ToArray();
                        }
                var clipMap = new Dictionary<string, string>();
                if (root["clips"] is JObject cl)
                    foreach (var p in cl.Properties()) clipMap[p.Name] = p.Value.ToString();
                cfg = new SoundConfig { dir = dir, eventMap = eventMap, clipMap = clipMap };
                Plugin.Log?.LogInfo("[KarambitAudio] sounds loaded for " + id + ", events=" + eventMap.Count + ", clips=" + clipMap.Count);
            }
        }
        catch (Exception e)
        {
            Plugin.Log?.LogWarning("[KarambitAudio] config " + id + ": " + e.Message);
        }
        configs[id] = cfg;
        return cfg;
    }

    static string soundDir;
    static AudioSource source, swingSource, inspectEnergy, inspectBody;
    static bool inspectActive, inspectChecked;
    static readonly Dictionary<AudioClip,int> leadFrames=new Dictionary<AudioClip,int>();
    static int bodyLead, energyLead;
    static bool initialized;

    public static void Init()
    {
        if (initialized) return;
        initialized = true;
        soundDir = Path.Combine(Plugin.PluginDir ?? ".", "sounds", "karambit");
    }

    public static void PlayForClip(string clipName, bool completed = false)
    {
        StopMain();
        if(inspectActive)
        {
            if(!completed) StopInspect();
            else inspectActive=false; // Let both recordings decay after a natural return to idle.
        }
        if (string.IsNullOrEmpty(clipName)) return;
        string id = HeirloomDatabase.Current != null ? HeirloomDatabase.Current.Id : null;
        if (id != null && id != "raptors_claw")
        {
            var cfg = GetConfig(id);
            if (cfg != null)
            {
                if (cfg.clipMap.TryGetValue(clipName, out string ev))
                {
                    var skin = HeirloomDatabase.CurrentSkin;
                    if (skin != null && !string.IsNullOrEmpty(skin.Id) && skin.Id.Length == 4 && skin.Id.StartsWith("rt"))
                    {
                        string variant = ev + ".RT" + skin.Id.Substring(2).ToUpperInvariant();
                        if (cfg.eventMap.ContainsKey(variant)) ev = variant;
                    }
                    if (cfg.eventMap.TryGetValue(ev, out var files) && files.Length > 0)
                    {
                        if (id == KatarDatabase.Id && PlayLocalKatar(cfg,clipName,ev,files)) return;
                        // Pair installed energy and blade recordings without changing other heirlooms.
                        if (id == KatarDatabase.Id && ev.StartsWith("Kk.", StringComparison.Ordinal)
                            && cfg.eventMap.TryGetValue("Kk.B" + ev.Substring(3), out var blade) && blade.Length > 0)
                        {
                            if (KatarDatabase.PowerIndex == 0) PlayFiles(cfg.dir, blade, ev);
                            else
                            {
                                PlayFiles(cfg.dir, files, ev);
                                var layer = Load(cfg.dir, blade[UnityEngine.Random.Range(0, blade.Length)]);
                                if (layer != null) EnsureSource().PlayOneShot(layer, 0.55f);
                            }
                        }
                        else PlayFiles(cfg.dir, files, ev);
                    }
                }
                return;
            }
        }
        string old = EventFor(clipName);
        if (old != null) Play(old);
    }

    static KatarSoundIndex soundIndex;
    static bool indexed;
    static readonly Queue<string> localClips = new Queue<string>();

    static KatarEvents eventBank;
    static bool bankChecked;
    static AudioSource inspectExtra;
    static AudioClip pendingTail;
    static float tailAt, tailGain;

    static bool PlayEvent(int style,string clipName,string dir)
    {
        try
        {
            if(!bankChecked)
            {
                bankChecked=true;
                string path=Path.Combine(KatarProfiles.Root,"extracted","aevt","artifact_aevt_all.json");
                if(File.Exists(path))eventBank=new KatarEvents(path);
            }
            var layers=eventBank?.Resolve(style,clipName,max=>UnityEngine.Random.Range(0,max));
            if(layers==null)return false;
            var clipsForEvent=new AudioClip[layers.Length];
            float peakDb=0;
            for(int i=0;i<layers.Length;i++){
                clipsForEvent[i]=Load(dir,layers[i].File);
                if(!clipsForEvent[i])return false;
                peakDb=Mathf.Max(peakDb,layers[i].Db);
            }
            StopInspect();
            var main=EnsureSource();
            for(int i=0;i<layers.Length;i++){
                var l=layers[i];
                var clip=clipsForEvent[i];
                float gain=.94f*Mathf.Pow(10f,(l.Db-peakDb)/20f);
                if(l.Delay>0){
                    pendingTail=clip;
                    tailAt=l.Delay;
                    tailGain=gain;
                }
                else if(l.Body)bodyLead=StartLayer(ref inspectBody,main,clip,gain);
                else if(!inspectEnergy || !inspectEnergy.clip)energyLead=StartLayer(ref inspectEnergy,main,clip,gain);
                else StartLayer(ref inspectExtra,main,clip,gain);
            }
            inspectActive=true;
            inspectChecked=false;
            Plugin.Log?.LogInfo($"[KarambitAudio] AEVT {clipName} style={style} layers={layers.Length} tail={tailAt:F2} energy={inspectEnergy?.clip?.name} blade={inspectBody?.clip?.name}");
            return true;
        }
        catch(Exception ex)
        {
            StopInspect();
            Plugin.Log?.LogWarning("[KarambitAudio] AEVT fallback: "+ex.Message);
            return false;
        }
    }

    static bool PlayLocalKatar(SoundConfig cfg,string clipName,string ev,string[] files)
    {
        try
        {
            if (!indexed)
            {
                indexed=true;
                var path=Path.Combine(KatarProfiles.Root,"extracted","audio","audio");
                if(Directory.Exists(path)) soundIndex=new KatarSoundIndex(path);
            }
            if(soundIndex==null)return false;
            bool activation=clipName=="apex_activate";
            int style=activation?KatarDatabase.EffectIndex:KatarDatabase.PowerIndex;
            if(!ev.StartsWith("Kk.",StringComparison.Ordinal))return false;
            var dir=soundIndex.DirectoryPath;
            if(style>0 && (activation || clipName.StartsWith("apex_inspect",StringComparison.Ordinal))
                && PlayEvent(style,clipName,dir))return true;
            string reference=files[0];
            bool mechanical=reference.StartsWith("artifact_blade_",StringComparison.OrdinalIgnoreCase);
            string[] blade=mechanical?files:null;
            if(!mechanical)cfg.eventMap.TryGetValue("Kk.B"+ev.Substring(3),out blade);
            var choices=soundIndex.Candidates(style,reference);
            string selected=choices!=null && choices.Count>0 ? choices[UnityEngine.Random.Range(0,choices.Count)] : null;
            AudioClip energy=selected==null?null:Load(dir,selected);
            if(energy==null && style!=0 && !mechanical && !activation) return false;
            AudioClip body=null;
            if(blade!=null && blade.Length>0)
            {
                string file=blade[UnityEngine.Random.Range(0,blade.Length)];
                body=File.Exists(Path.Combine(dir,file)) ? Load(dir,file) : null;
                if(body==null)body=Load(cfg.dir,file);
            }
            if(energy==null && body==null)return false;
            var src=EnsureSource();
            if(activation || clipName.StartsWith("apex_inspect",StringComparison.Ordinal))
            {
                StopInspect();
                bodyLead=StartLayer(ref inspectBody,src,body,.96f);
                energyLead=StartLayer(ref inspectEnergy,src,energy,.94f);
                inspectActive=true;
                inspectChecked=false;
                Plugin.Log?.LogInfo($"[KarambitAudio] {clipName} style={style} energy={energy?.name} {energy?.length:F2}s blade={body?.name} {body?.length:F2}s");
                return true;
            }
            src.priority=64;
            bool swing=clipName.StartsWith("attack_idle_",StringComparison.Ordinal) ||
                clipName.StartsWith("apex_melee_",StringComparison.Ordinal);
            if(swing)
            {
                if(swingSource==null){
                    swingSource=src.gameObject.AddComponent<AudioSource>();
                    swingSource.playOnAwake=false;
                    swingSource.spatialBlend=0f;
                    swingSource.outputAudioMixerGroup=src.outputAudioMixerGroup;
                    swingSource.priority=32;
                }
                src=swingSource;
                src.Stop();
            }
            src.clip=energy!=null?energy:body;
            src.volume=.94f;
            src.Play();
            if(energy!=null && body!=null)src.PlayOneShot(body,.83f);
            if(swing)
                Plugin.Log?.LogInfo($"[KarambitAudio] {clipName} style={style} energy={energy?.name} blade={body?.name} playing={src.isPlaying} mixer={src.outputAudioMixerGroup?.name} listener={AudioListener.volume} paused={AudioListener.pause}");
            return true;
        }
        catch(Exception e)
        {
            StopInspect();
            Plugin.Log?.LogWarning("[KarambitAudio] local fallback: "+e.Message);
            return false;
        }
    }

    static int StartLayer(ref AudioSource layer, AudioSource main, AudioClip clip, float volume)
    {
        if(!clip)return 0;
        if(!layer){
            layer=main.gameObject.AddComponent<AudioSource>();
            layer.playOnAwake=false;
            layer.spatialBlend=0;
            layer.priority=24;
        }
        layer.outputAudioMixerGroup=main.outputAudioMixerGroup;
        layer.pitch=1;
        layer.volume=volume;
        layer.clip=clip;
        leadFrames.TryGetValue(clip,out int lead);
        layer.timeSamples=lead;
        layer.Play();
        return lead;
    }

    static void StopInspect()
    {
        inspectActive=false;
        pendingTail=null;
        tailAt=0;
        if(inspectExtra){inspectExtra.Stop();inspectExtra.clip=null;}
        if(inspectBody){inspectBody.Stop();inspectBody.clip=null;}
        if(inspectEnergy){inspectEnergy.Stop();inspectEnergy.clip=null;}
    }

    public static void SyncInspect(float speed,float animationTime)
    {
        if(inspectActive)
        {
            if(speed>3f) StopInspect();
            else
            {
                if(pendingTail && animationTime>=tailAt){
                    StartLayer(ref inspectExtra,EnsureSource(),pendingTail,tailGain);
                    pendingTail=null;
                }
                if(inspectExtra)inspectExtra.pitch=speed;
                if(inspectBody)inspectBody.pitch=speed;
                if(inspectEnergy)inspectEnergy.pitch=speed;
                if(!inspectChecked && animationTime>=.4f)
                {
                    inspectChecked=true;
                    Plugin.Log?.LogInfo($"[KarambitAudio] inspect animation={animationTime:F3}s leadFrames={bodyLead}/{energyLead} samples blade={inspectBody?.timeSamples} energy={inspectEnergy?.timeSamples} virtual={inspectBody?.isVirtual}/{inspectEnergy?.isVirtual}");
                }
            }
        }
        if (source == null || !source.isPlaying) return;
        if (speed > 3f) source.Stop();
        else source.pitch = speed;
    }

    public static void Stop()
    {
        StopMain();
        StopInspect();
        if(swingSource!=null){ swingSource.Stop(); swingSource.clip=null; }
    }

    static void StopMain()
    {
        if (source != null)
        {
            source.Stop();
            source.pitch = 1f;
            source.priority = 128;
            source.clip = null;
        }
    }

    static string EventFor(string n)
    {
        switch (n)
        {
            case "draw":
            case "apex_draw_onehanded":
            case "apex_onehanded_draw_to_idle":
                return "Draw.Plain";
            case "apex_drawfirst":
            case "apex_drawfirst_onehanded":
                return "Draw.First";
            case "apex_draw_spin": return "Draw.Spin";
            case "apex_draw_sharp": return "Draw.Sharp";
            case "apex_draw_open_spin": return "Draw.OpenSpin";
            case "apex_draw_fingerspin": return "Draw.FingerSpin";
            case "apex_draw_backhand_spin":
            case "apex_draw_brspinflick":
                return "Draw.BackhandSpin";
            case "apex_draw_allan": return "Draw.Double";
            case "apex_draw_sprinting_flick": return "DrawSprint.FlickOpen";
            case "apex_draw_sprinting_flickforward": return "DrawSprint.FlickForward";
            case "apex_draw_sprint_toss": return "DrawSprint.Toss";
            case "apex_drawsprint_thumbswitch": return "DrawSprint.ThumbSwitch";
            case "apex_meleeraise_02": return "MeleeRaise2";
            case "apex_meleeraise":
            case "apex_meleeraise_onehanded":
            case "apex_meleeraise_quick":
                return "MeleeRaise";
            case "apex_sprintraise":
            case "apex_sprintraise_onehanded":
                return "SprintRaise";
            case "apex_raise":
            case "apex_raise_onehanded":
            case "apex_raise_airsprint":
            case "apex_raise_airsprint_onehanded":
            case "apex_raise_sprinting":
            case "apex_raise_sprinting_onehanded":
                return "Raise";
            case "apex_idle_to_sprint":
            case "apex_idle_to_onehand_sprint":
            case "apex_idleonehanded_to_sprint":
                return "IdleToSprint";
            case "apex_idle_to_crouch": return "IdleToCrouch";
            case "apex_crouch_to_idle":
            case "apex_crouch_to_onehand_idle":
                return "CrouchToIdle";
            case "apex_crouch_to_sprint": return "CrouchToSprint";
            case "apex_sprintslide":
            case "apex_sprintslide_onehanded":
                return "SprintToSlide";
            case "apex_melee_crouch":
            case "apex_melee_crouch_friendly":
                return "MeleeCrouchFriendly";
            case "apex_melee_fingergun": return "FingerGun";
            case "apex_inspect_generic": return "Inspect.Generic";
            case "apex_inspect_holo": return "Inspect.Holo";
            case "apex_inspect_cellspin": return "Inspect.CellSpin";
            case "apex_inspect_brepicspin": return "Inspect.BrepicSpin";
            case "apex_inspect_oops": return "Inspect.Oops";
            case "apex_inspect_oopssike": return "Inspect.OopsSike";
        }
        if (n == "holster" || n.StartsWith("apex_holster") || n.StartsWith("apex_lower")) return "Holster";
        if (n.StartsWith("apex_draw_sprint") || n.StartsWith("apex_draw_airsprint") ||
            n.StartsWith("apex_draw_to_") || n.StartsWith("apex_drawonehanded_to_sprint")) return "DrawSprint";
        if (n == "shove" || n.StartsWith("apex_melee") || n.StartsWith("attack_")) return "MeleeRandom";
        return null;
    }

    static readonly string[] MeleeRandom = { "Melee0", "Melee1", "Melee2", "Melee3", "Melee4" };

    public static void Play(string ev)
    {
        Init();
        string[] files;
        if (ev == "MeleeRandom")
        {
            string pick = MeleeRandom[UnityEngine.Random.Range(0, MeleeRandom.Length)];
            if (!events.TryGetValue(pick, out files) || files.Length == 0) return;
        }
        else if (!events.TryGetValue(ev, out files) || files.Length == 0) return;

        PlayFiles(soundDir, files, ev);
    }

    static void PlayFiles(string dir, string[] files, string label)
    {
        if (files == null || files.Length == 0) return;
        PlayFile(dir, files[UnityEngine.Random.Range(0, files.Length)], label);
    }

    static void PlayFile(string dir, string file, string label)
    {
        AudioClip clip = Load(dir, file);
        if (clip == null) return;
        try
        {
            var src = EnsureSource();
            if (src.isPlaying) src.Stop();
            src.clip = clip;
            src.volume = 0.85f;
            src.Play();
        }
        catch (Exception e)
        {
            Plugin.Log?.LogWarning("[KarambitAudio] play " + label + ": " + e.Message);
        }
    }

    static AudioSource EnsureSource()
    {
        if (source != null) return source;
        var go = new GameObject("KarambitAudioSource");
        UnityEngine.Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.loop = false;
        try
        {
            var am = AudioSettingsManager.Instance;
            if (am != null) source.outputAudioMixerGroup = am.gameWorldMixerGroup;
        }
        catch (Exception e)
        {
            Plugin.Log?.LogWarning("[KarambitAudio] mixer: " + e.Message);
        }
        return source;
    }

    static AudioClip Load(string dir, string file)
    {
        string key = Path.Combine(dir, file);
        if (clips.TryGetValue(key, out var cached)) return cached;
        clips[key] = null;
        string path = key;
        if (!File.Exists(path))
        {
            Plugin.Log?.LogWarning("[KarambitAudio] missing sound: " + path);
            return null;
        }
        try
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length < 44 || b[0] != 'R' || b[1] != 'I' || b[2] != 'F' || b[3] != 'F' || b[8] != 'W' || b[9] != 'A' || b[10] != 'V' || b[11] != 'E')
                throw new Exception("not RIFF WAVE");
            int channels = 0, rate = 0, bits = 0, dataOff = 0, dataLen = 0, fmt = 0;
            int p = 12;
            while (p + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, p, 4);
                int size = BitConverter.ToInt32(b, p + 4);
                int body = p + 8;
                if (size < 0 || size > b.Length - body) throw new InvalidDataException("bad WAV chunk size");
                if (id == "fmt ")
                {
                    if (size < 16) throw new Exception("bad fmt chunk");
                    fmt = BitConverter.ToUInt16(b, body);
                    if (fmt == 0xFFFE && size >= 40) fmt = BitConverter.ToUInt16(b,body+24);
                    if (fmt != 1 && fmt != 3) throw new Exception("unsupported format " + fmt);
                    channels = BitConverter.ToInt16(b, body + 2);
                    rate = BitConverter.ToInt32(b, body + 4);
                    bits = BitConverter.ToInt16(b, body + 14);
                }
                else if (id == "data")
                {
                    dataOff = body;
                    dataLen = size;
                    break;
                }
                p = body + size + (size & 1);
            }
            if (channels <= 0 || rate <= 0 || bits != (fmt==3?32:16) || dataLen <= 0 || dataLen % (channels*(bits/8)) != 0)
                throw new Exception("channels=" + channels + " rate=" + rate + " bits=" + bits + " data=" + dataLen);
            int frames = dataLen / (channels * (bits/8));
            float[] data;
            if(fmt==3)data=KatarSoundIndex.DecodeFloat(b,dataOff,dataLen,channels);
            else
            {
                data=new float[frames*channels];
                for (int i = 0; i < data.Length; i++)
                    data[i] = BitConverter.ToInt16(b, dataOff + i * 2) / 32768f;
            }
            var clip = AudioClip.Create(Path.GetFileNameWithoutExtension(file), frames, channels, rate, false);
            int lead=0;
            if(soundIndex!=null && dir==soundIndex.DirectoryPath){
                bool activation=file.IndexOf("activation",StringComparison.OrdinalIgnoreCase)>=0;
                if(activation || file.IndexOf("inspect",StringComparison.OrdinalIgnoreCase)>=0){
                    lead=KatarSoundIndex.LeadFrames(data,channels,rate,activation);
                    if(activation && file.StartsWith("artifact_blade_",StringComparison.OrdinalIgnoreCase))
                        lead=Math.Min(lead,rate*17/100);
                }
                KatarSoundIndex.Balance(data);
            }
            if(!clip.SetData(data,0)){UnityEngine.Object.Destroy(clip);return null;}
            if(lead>0)leadFrames[clip]=lead;
            clips[key] = clip;
            if(soundIndex!=null && dir==soundIndex.DirectoryPath)
            {
                localClips.Enqueue(key);
                while(localClips.Count>16)
                {
                    string old=localClips.Dequeue();
                    if(clips.TryGetValue(old,out var saved) && saved){leadFrames.Remove(saved);UnityEngine.Object.Destroy(saved);}
                    clips.Remove(old);
                }
            }
            return clip;
        }
        catch (Exception e)
        {
            Plugin.Log?.LogWarning("[KarambitAudio] load " + file + ": " + e.Message);
            return null;
        }
    }
}
