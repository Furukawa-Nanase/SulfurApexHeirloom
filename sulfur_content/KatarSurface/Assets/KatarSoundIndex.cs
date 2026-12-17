using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace SulfurKarambit
{
    // Index only the already exported first-person audio; never read game banks.
    public sealed class KatarSoundIndex
    {
        static readonly string[] Set={"","mobster","stech","highsociety","steampunk","death","celestial"};
        readonly Dictionary<string,List<string>> sounds=new Dictionary<string,List<string>>();
        public readonly string DirectoryPath;
        public KatarSoundIndex(string folder)
        {
            DirectoryPath=folder;
            if(!Directory.Exists(folder)) return;
            foreach(string file in Directory.EnumerateFiles(folder,"*.wav"))
            {
                var name=Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                var parts=name.Split(new[]{'_'},4);
                if(parts.Length<4 || parts[0]!="artifact" || (parts[1]!="ps" && parts[1]!="sp") ||
                   name.Contains("_3p") || name.Contains("_3v") || Array.IndexOf(Set,parts[2])<1) continue;
                var key=parts[2]+":"+Normalize(parts[3]);
                if(!sounds.TryGetValue(key,out var entries))sounds[key]=entries=new List<string>();
                entries.Add(Path.GetFileName(file));
            }
        }
        static string Normalize(string s)
        {
            s=Regex.Replace(s,@"(?:^|_)(?:1p|[12]ch|v[0-9]+)(?=_|$)","");
            if(s.StartsWith("melee_doorkick_0",StringComparison.Ordinal))s=s.Replace("doorkick_0","door0");
            s=Regex.Replace(s,@"_\d+$","").Replace("_","");
            switch(s)
            {
                case "emoteactivation":return "activationemote";
                case "draws":case "draw1":return "draw";
                case "holsters":return "holster";
                case "raise":return "meleeraisebase";
                case "sprintrise":return "sprintraise";
                case "meleedoorkick2":return "meleedoor02";
                default:return s.Replace("drawfirstdraw","drawfirst");
            }
        }
        public List<string> Candidates(int set,string reference)
        {
            if(set<1 || set>=Set.Length)return null;
            var name=Path.GetFileNameWithoutExtension(reference).ToLowerInvariant();
            string key;
            if(name.Contains("emote_activation"))key="activationemote";
            else if(name.Contains("holster_sprint"))key="holstersprint";
            else if(name.Contains("holster"))key="holster";
            else if(name.Contains("drawsprint_standard"))key="drawsprint";
            else if(name.Contains("melee_jump_airsprint"))key="meleejumpairsprint";
            else if(name.Contains("melee_jump"))key="meleejump";
            else if(name.Contains("melee_slide"))key="meleeslide";
            else if(name.Contains("idle_to_sprint"))key="idletosprint";
            else if(name.StartsWith("artifact_ps_mobster_",StringComparison.Ordinal))
                key=Normalize(name.Substring("artifact_ps_mobster_".Length));
            else if(name.StartsWith("artifact_blade_mob_draw1_",StringComparison.Ordinal))key="draw";
            else return null;
            sounds.TryGetValue(Set[set]+":"+key,out var result);
            return result;
        }

        // Seek only within the quiet lead-in. Keep the accent and natural decay at native speed.
        public static int LeadFrames(float[] pcm,int channels,int rate,bool activation)
        {
            if(channels<1 || channels>2 || rate<100 || rate>384000)return 0;
            int block=rate/100, end=Math.Min(rate,pcm.Length/channels);
            for(int frame=0;frame+block<=end;frame+=block){
                double sum=0;
                for(int k=frame*channels;k<(frame+block)*channels;k++)sum+=pcm[k]*pcm[k];
                if(sum<.00001*block*channels)continue;
                int keep=activation?rate/5:rate/12;
                int cap=activation?rate*32/100:rate*14/100;
                return Math.Min(cap,Math.Max(0,frame-keep));
            }
            return 0;
        }

        // Limit quiet recordings without a hard clip at transient peaks.
        public static void Balance(float[] samples)
        {
            if(samples.Length==0)return;
            double sum=0;
            foreach(float x in samples)sum+=x*x;
            float gain=(float)Math.Min(6,.079/Math.Max(.0001,Math.Sqrt(sum/samples.Length)));
            if(gain<=1)return;
            for(int i=0;i<samples.Length;i++){
                float x=samples[i]*gain;
                float excess=Math.Abs(x)-.65f;
                samples[i]=excess<=0?x:Math.Sign(x)*(.65f+.31f*excess/(.31f+excess));
            }
        }

        public static float[] DecodeFloat(byte[] data,int offset,int length,int channels)
        {
            if(channels<1 || channels>2 || offset<0 || length<=0 || length>data.Length-offset || length%(channels*4)!=0)
                throw new InvalidDataException("Invalid float PCM size");
            var samples=new float[length/4];
            Buffer.BlockCopy(data,offset,samples,0,length);
            for(int i=0;i<samples.Length;i++){
                float f=samples[i];
                if(float.IsNaN(f) || float.IsInfinity(f))throw new InvalidDataException("Invalid PCM sample");
                if(f>1 || f< -1)samples[i]=Math.Max(-1f,Math.Min(1f,f));
            }
            return samples;
        }
    }
}
