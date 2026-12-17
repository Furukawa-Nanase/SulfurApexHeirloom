using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SulfurKarambit
{
    // Resolve installed maps at runtime. No exported art is embedded in the plugin or bundle.
    public static class KatarMaps
    {
        public static string Root()
        {
            var folder = Environment.GetEnvironmentVariable("SULFUR_KATAR_V23");
            if (!string.IsNullOrWhiteSpace(folder)) return folder;
            var local = Path.Combine(Plugin.PluginDir ?? ".", "runtime_assets", "kobalt_support", "v23_set");
            if (Directory.Exists(local)) return local;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                @"deepseek-harness\default-workspace\apex_rpak\kobalt_search\exported_files\texture\art\mshop\weapons\class\artifact\v23_set");
        }

        static Texture2D Read(string file, bool linear, bool optional)
        {
            if (!File.Exists(file))
            {
                if (optional) return null;
                throw new FileNotFoundException(Path.GetFileName(file));
            }
            if (new FileInfo(file).Length > 64*1024*1024) throw new InvalidDataException("Oversize PNG");
            var bytes = File.ReadAllBytes(file);
            if (bytes.Length < 33 || bytes[0]!=137 || bytes[1]!=80 || bytes[2]!=78 || bytes[3]!=71 ||
                bytes[16]!=0 || bytes[17]!=0 || bytes[20]!=0 || bytes[21]!=0 ||
                bytes[18]*256+bytes[19]>4096 || bytes[22]*256+bytes[23]>4096)
                throw new InvalidDataException(Path.GetFileName(file));
            var tex = new Texture2D(2,2,TextureFormat.RGBA32,true,linear);
            try
            {
                if (!tex.LoadImage(bytes,true)) throw new InvalidDataException(Path.GetFileName(file));
                tex.name = Path.GetFileNameWithoutExtension(file);
                return tex;
            }
            catch { Release(tex); throw; }
        }

        static void Release(Texture2D tex)
        {
            if (!tex) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(tex);
            else UnityEngine.Object.DestroyImmediate(tex);
        }

        public static bool Bind(Material mat, string col, Dictionary<string,Texture2D> cache, string root)
        {
            if (!mat.HasProperty("_KatarMaps") || !col.StartsWith("kk_",StringComparison.Ordinal)
                || !col.EndsWith("_col",StringComparison.Ordinal) || Path.GetFileName(col)!=col) return false;
            string stem = col.Substring(3,col.Length-6);
            int split = stem.IndexOf('_');
            if (split<1) return false;
            string path = Path.Combine(root,"v23_"+stem.Substring(0,split),"artifact_set_v23_"+stem);
            if (!File.Exists(path+"col.png")) return false;
            var staged = new Dictionary<string,Texture2D>();
            Texture2D Map(string channel, bool optional=false)
            {
                string key = "kk_v23_"+stem+channel;
                if (cache.TryGetValue(key,out var hit)) return hit;
                var t = Read(path+channel+".png",channel!="col" && channel!="spc",optional);
                staged[key]=t;
                return t;
            }
            try
            {
                var diffuse=Map("col");
                var normal=Map("nml");
                var spec=Map("spc");
                var gloss=Map("gls");
                var ao=Map("ao",true);
                var cavity=Map("cav",true);
                var emission=Map("ilm",true);
                mat.SetTexture("_BaseMap",diffuse);
                mat.SetTexture("_NormalTex",normal);
                mat.SetTexture("_SpecColorTex",spec);
                mat.SetTexture("_GlossMap",gloss);
                mat.SetTexture("_AmbientTex",ao ? ao : Texture2D.whiteTexture);
                mat.SetTexture("_CavityTex",cavity ? cavity : Texture2D.whiteTexture);
                if (emission) mat.SetTexture("_IllumTex",emission);
                mat.SetFloat("_UseGloss",1);
                mat.SetFloat("_KatarMaps",1);
                foreach(var entry in staged) cache[entry.Key]=entry.Value;
                return true;
            }
            catch(Exception ex)
            {
                foreach(var t in staged.Values) Release(t);
                mat.SetFloat("_KatarMaps",0);
                Debug.LogWarning("[Karambit] local maps fallback "+col+" "+ex.Message);
                return false;
            }
        }
    }
}
