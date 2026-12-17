using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using UnityEngine;

namespace SulfurKarambit
{
    public static class KatarProfiles
    {
        public static string Root
        {
            get
            {
                var folder = Environment.GetEnvironmentVariable("SULFUR_KATAR_EXPORT");
                if (!string.IsNullOrWhiteSpace(folder)) return folder;
                var local = Path.Combine(Plugin.PluginDir ?? ".", "runtime_assets", "kobalt_support");
                if (Directory.Exists(local)) return local;
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    @"deepseek-harness\default-workspace\apex_rpak\kobalt_search");
            }
        }

        [DataContract] sealed class Item
        {
            [DataMember] public Settings settings {get;set;}
        }
        [DataContract] sealed class Settings
        {
            [DataMember] public string artifactMainColor {get;set;}
            [DataMember] public string artifactSecondaryColor {get;set;}
            [DataMember] public string smearColor {get;set;}
            [DataMember] public Layer[] flourishFX {get;set;}
        }
        [DataContract] sealed class Layer
        {
            [DataMember] public string perspective {get;set;}
            [DataMember] public string attachName {get;set;}
        }
        public struct Profile
        {
            public Color main,secondary,trail,activation;
            public bool coreBurst;
        }
        static readonly string[] Names={"","mobster/mob","space_tech/stech","high_society/high_society",
            "steampunk/steampunk","death/death","celestial/celestial"};
        static readonly string[] Masks={"","particle/Energy/artifact_mod_blade_glow_beam_col.png",
            "effects/artifact_stech_power_dyson_sub_col.png","fx/Artifact_hisoc_power_blade_overlay_CORE_1_col.png",
            "fx/Artifact_steam_power_energy_ribs_elec_col.png","particle/Energy/Artifact_fire_blade_flames_col.png",
            "particle/Energy/Artifact_celes_blade_energy_nebula_col.png"};
        static readonly Profile[] profiles=new Profile[7];
        static readonly bool[] ready=new bool[7];
        static Color Parse(string s){
            var c=s.Trim('<','>').Split(',');
            float Channel(int i){
                var n=float.Parse(c[i],CultureInfo.InvariantCulture);
                if(!(n>=0 && n<=1))throw new InvalidDataException("Color range");
                return n;
            }
            return new Color(Channel(0),Channel(1),Channel(2));
        }
        public static Profile Get(int id){
            if(id<=0 || id>=7)return default;
            if(ready[id])return profiles[id];
            var fallback=KatarLight.Hue(id);
            var p=new Profile{main=fallback,secondary=fallback,trail=fallback,activation=fallback};
            try{
                string stem=Path.Combine(Root,@"extracted\metadata\settings\itemflav\artifact_components",Names[id]);
                var serializer=new DataContractJsonSerializer(typeof(Item));
                Settings Read(string suffix){
                    using var f=File.OpenRead(stem+suffix+".json");
                    return ((Item)serializer.ReadObject(f)).settings;
                }
                var power=Read("_power_source");
                p.main=Parse(power.artifactMainColor);
                p.secondary=Parse(power.artifactSecondaryColor);
                p.trail=Parse(power.smearColor);
                p.coreBurst=power.flourishFX!=null && Array.Exists(power.flourishFX,x=>x.perspective=="1P" && x.attachName=="Fx_power_source");
                p.activation=Parse(Read("_activation_emote").artifactMainColor);
            }
            catch(Exception ex){Debug.LogWarning("[Karambit] profile fallback "+id+" "+ex.Message);}
            ready[id]=true;
            return profiles[id]=p;
        }

        public static Texture2D Mask(int id){
            string leaf=id==0?"effects/artifact_smear_col.png":Masks[id];
            Texture2D tex=null;
            try{
                string file=Path.Combine(Root,"exported_files","texture",leaf);
                if(!File.Exists(file))return null;
                var bytes=File.ReadAllBytes(file);
                tex=new Texture2D(2,2,TextureFormat.RGBA32,true,true);
                if(!tex.LoadImage(bytes,true))throw new InvalidDataException(leaf);
                tex.name=leaf;
                return tex;
            }
            catch(Exception ex){
                if(tex)UnityEngine.Object.Destroy(tex);
                Debug.LogWarning("[Karambit] FX mask "+ex.Message);
                return null;
            }
        }
    }
}
