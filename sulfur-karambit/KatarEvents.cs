using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SulfurKarambit
{
    // Only the five first-person actions with known animation bindings.
    public sealed class KatarEvents
    {
        static readonly string[] Styles={"","Mobster","Stech","HighSociety","Steampunk","Death","Celestial"};
        static readonly string[] Clips={"apex_inspect","apex_inspect_variant","apex_inspect_powercore","apex_inspect_powercore_variant","apex_activate"};
        static readonly string[] Events={"Inspect_Base","Inspect_Base_Variant","Inspect_Powercore","Inspect_Powercore_Variant","ActivationEmote"};
        readonly Dictionary<string,JObject> events=new Dictionary<string,JObject>(StringComparer.OrdinalIgnoreCase);

        public sealed class Layer
        {
            public string File;
            public float Db,Delay;
            public bool Body;
        }

        public KatarEvents(string path)
        {
            using(var stream=File.OpenText(path))
            using(var reader=new JsonTextReader(stream)){
                while(reader.Read()){
                    if(reader.TokenType!=JsonToken.PropertyName || reader.Depth!=2 || !reader.Path.StartsWith("events.",StringComparison.Ordinal))continue;
                    string key=(string)reader.Value;
                    if(!reader.Read())break;
                    if((key.StartsWith("Artifact_PS_",StringComparison.OrdinalIgnoreCase) ||
                        key.StartsWith("artifact_blade_mob_",StringComparison.OrdinalIgnoreCase)) &&
                        Array.Exists(Events,x=>key.EndsWith("_"+x,StringComparison.OrdinalIgnoreCase)))
                        events[key]=JObject.Load(reader);
                    else reader.Skip();
                }
            }
        }

        public Layer[] Resolve(int style,string clip,Func<int,int> pick)
        {
            int idx=Array.IndexOf(Clips,clip);
            if(style<1 || style>=Styles.Length || idx<0)return null;
            var result=new List<Layer>();
            Read("Artifact_PS_"+Styles[style]+"_"+Events[idx],result,pick,false);
            if(result.Count<2 || result.Count>3 || result.FindAll(x=>x.Body).Count!=1 ||
               !result.Exists(x=>!x.Body && x.Delay==0))return null;
            return result.ToArray();
        }

        void Read(string key,List<Layer> layers,Func<int,int> pick,bool nested)
        {
            if(!events.TryGetValue(key,out var ev))throw new InvalidDataException(key);
            foreach(var action in (JArray)ev["actions"]){
                if((string)action["type"]=="runEvents" && !nested){
                    foreach(string child in (JArray)action["events"])
                        Read(Path.GetFileName(child),layers,pick,true);
                }
                if((string)action["type"]!="play")continue;
                foreach(var state in (JArray)action["states"])
                foreach(var track in (JArray)state["tracks"]){
                    var options=track["selector"]?["children"] as JArray;
                    if(options==null || options.Count==0)continue;
                    int total=0;
                    foreach(var item in options)total=checked(total+Math.Max(0,(int)item["weight"]));
                    if(total==0)throw new InvalidDataException(key);
                    int roll=pick(total);
                    var layer=new Layer();
                    foreach(var item in options){
                        roll-=Math.Max(0,(int)item["weight"]);
                        if(roll>=0)continue;
                        string name=(string)item["source"];
                        if(string.IsNullOrEmpty(name) || !name.StartsWith("artifact_",StringComparison.OrdinalIgnoreCase) ||
                           name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name.IndexOf("_3p",StringComparison.OrdinalIgnoreCase)>=0)
                            throw new InvalidDataException(key);
                        layer.File=name+".wav";
                        layer.Body=name.StartsWith("artifact_blade_",StringComparison.OrdinalIgnoreCase);
                        break;
                    }
                    foreach(var param in (JArray)track["params"]){
                        if((string)param["name"]=="volume_dB")layer.Db=(float)param["value"];
                        if((string)param["name"]=="delay_ms")layer.Delay=(float)param["value"]*.001f;
                    }
                    if(!(layer.Db>=-80 && layer.Db<=12 && layer.Delay>=0 && layer.Delay<30))throw new InvalidDataException(key);
                    // Prefer the timed idle tail over the alternative untimed state.
                    if(layer.Delay==0 && layer.File.IndexOf("IdleTail",StringComparison.OrdinalIgnoreCase)>=0)continue;
                    layers.Add(layer);
                }
            }
        }
    }
}
