using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SulfurKarambit
{
    // One dynamic mesh per active view. Coordinates are in view-model space.
    public sealed class KatarLight : IDisposable
    {
        static readonly Color[] Colors = {
            Color.black, new Color(.045f,.42f,1), new Color(.05f,1,.69f),
            new Color(1,.62f,.055f), new Color(1,.93f,.64f),
            new Color(1,.145f,.018f), new Color(.58f,.08f,1)
        };
        // Short procedural accents complement the installed mechanical sounds.
        public static float[] Accent(int style,int sampleRate)
        {
            float hz=style==1?330:style==2?440:style==3?277:style==4?554:style==5?110:220;
            float[] samples=new float[sampleRate*2];
            double phase=0;
            for(int i=0;i<samples.Length;i++){
                float t=(float)i/sampleRate;
                float e=Window(.28f,.52f,t)*(1-Window(.71f,1.99f,t));
                float sweep=style==6?1.4f-.5f*t:.68f+.32f*Window(.22f,.68f,t);
                phase+=2*Math.PI*hz*sweep/sampleRate;
                float modulation=.75f+.25f*Mathf.Sin(t*(7+style*3));
                samples[i]=e*modulation*(float)(.54*Math.Sin(phase)+.23*Math.Sin(phase*1.501)+.13*Math.Sin(phase*(style==5?2.17:3.001)));
            }
            return samples;
        }
        // Brief secondary motion in the three clips whose baked scales are flat.
        public static Vector3 Scale(string clip,string bone,float frame)
        {
            float Pulse(float middle,float radius) => 1-Window(0,radius,Mathf.Abs(frame-middle));
            if(clip=="attack_idle_6" && bone=="def_c_sword")
                return new Vector3(1,1,1+.46f*Pulse(10,2));
            if(clip=="apex_drawfirst"){
                float x=Pulse(23.5f,2.5f);
                if(bone=="def_c_base")return new Vector3(1,1+.16f*x,1+.03f*x);
                if(bone=="def_c_sword")return new Vector3(1,1-.13f*x,1+.21f*Pulse(22,4));
                if(bone=="def_c_power" || bone=="def_c_slider")return new Vector3(1,1-.14f*x,1-.03f*x);
                if(bone=="def_c_lower_hinge" || bone=="def_c_upper_hinge")return new Vector3(1,1-.24f*x,1-.06f*x);
                if(bone=="def_c_lower_release_wing" || bone=="def_c_upper_release_wing")return new Vector3(1,1+.14f*x,1+.03f*x);
            }
            if(clip=="apex_draw_verticalspin" && (bone=="def_r_finIndexB" || bone=="def_r_finMidB" || bone=="def_r_finRingB"))
                return new Vector3(1+.25f*Pulse(28.5f,2.5f),1,1);
            return Vector3.one;
        }
        public static Color Hue(int id) => Colors[Mathf.Clamp(id,0,6)];

        const int N=24;
        readonly Transform root, sword, power, thumb, finger;
        readonly Mesh mesh;
        readonly Material material;
        readonly Texture2D[] masks=new Texture2D[7];
        readonly bool[] loaded=new bool[7];
        int currentMask=-1;
        Texture2D GetMask(int style){
            if(!loaded[style]){
                loaded[style]=true;
                masks[style]=KatarProfiles.Mask(style);
            }
            return masks[style]?masks[style]:Texture2D.grayTexture;
        }
        readonly MeshRenderer renderer;
        readonly Mesh bladeFxMesh;
        readonly MeshRenderer bladeFxRenderer;
        readonly Mesh bladeRopeMesh;
        readonly MeshRenderer bladeRopeRenderer;
        readonly Mesh bladeSoftMesh;
        readonly MeshRenderer bladeSoftRenderer;
        readonly List<Vector3> fxPoints=new List<Vector3>(256);
        readonly List<Vector2> fxUv=new List<Vector2>(256);
        readonly List<Color> fxColors=new List<Color>(256);
        readonly List<int> fxIndices=new List<int>(512);
        readonly List<Vector3> points=new List<Vector3>(1024);
        readonly List<Vector2> uv=new List<Vector2>(1024);
        readonly List<Color> colors=new List<Color>(1024);
        readonly List<int> indices=new List<int>(1536);
        readonly Vector3[,] outline=new Vector3[2,N+1];
        struct Slice { public Vector3 tip, heel; public float at; }
        readonly Slice[] history=new Slice[48];
        int count;
        float lastTime=-1;
        string lastClip;
        readonly float length;
        public Mesh Geometry => mesh;
        public Material Surface => material;

        public KatarLight(Transform view,Transform[] bones,SkinnedMeshRenderer blade,Shader shader,Material bladeFxMaterial=null,Material bladeRopeMaterial=null,Material bladeSoftMaterial=null)
        {
            root=view;
            Transform Find(string name) => Array.Find(bones,t=>t!=null && t.name==name);
            sword=Find("def_c_sword"); power=Find("def_c_power");
            thumb=Find("def_l_finThumbC"); finger=Find("def_l_finIndexC");
            if(!sword || !power || !blade || !shader || !shader.isSupported)
                throw new InvalidOperationException("Missing KatarLight rig or shader");
            // Derive both cutting edges from the selected blade in its rest pose.
            var toBone=sword.worldToLocalMatrix*blade.localToWorldMatrix;
            var vertices=blade.sharedMesh.vertices;
            float end=0;
            for(int j=0;j<vertices.Length;j++){
                vertices[j]=toBone.MultiplyPoint3x4(vertices[j]);
                end=Mathf.Max(end,vertices[j].y);
            }
            if(end<.15f || end>.35f) throw new InvalidOperationException("Katar blade extent: "+end);
            length=end;
            for(int side=0;side<2;side++){
                float sign=side*2-1;
                for(int k=0;k<=N;k++){
                    float y=Mathf.Lerp(.054f,end,(float)k/N);
                    float width=0;
                    foreach(var p in vertices)
                        if(p.y>.04f) width=Mathf.Max(width,sign*p.z-Mathf.Abs(p.y-y)*.64f);
                    outline[side,k]=new Vector3(0,y,sign*(width+.001f));
                }
            }
            if(bladeRopeMaterial && blade.name=="mesh_blade_mob.smd")
                mobEdge=MobEdge(vertices,blade.sharedMesh.triangles,end);
            var go=new GameObject("KatarLight"){layer=blade.gameObject.layer};
            go.transform.SetParent(view,false);
            mesh=new Mesh{name="Katar energy"}; mesh.MarkDynamic();
            material=new Material(shader){name="Katar energy"};
            if(material.HasProperty("_Smear"))material.SetTexture("_Smear",GetMask(0));
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            renderer.renderingLayerMask=blade.renderingLayerMask;
            renderer.enabled=false;
            if(bladeFxMaterial){
                var fxGo=new GameObject("KatarBladeFx"){layer=blade.gameObject.layer};
                fxGo.transform.SetParent(view,false);
                bladeFxMesh=new Mesh{name="Katar blade glow"}; bladeFxMesh.MarkDynamic();
                fxGo.AddComponent<MeshFilter>().sharedMesh=bladeFxMesh;
                bladeFxRenderer=fxGo.AddComponent<MeshRenderer>();
                bladeFxRenderer.sharedMaterial=bladeFxMaterial;
                bladeFxRenderer.shadowCastingMode=ShadowCastingMode.Off; bladeFxRenderer.receiveShadows=false;
                bladeFxRenderer.renderingLayerMask=blade.renderingLayerMask;
                bladeFxRenderer.enabled=false;
            }
            if(bladeRopeMaterial){
                var ropeGo=new GameObject("KatarBladeRope"){layer=blade.gameObject.layer};
                ropeGo.transform.SetParent(view,false);
                bladeRopeMesh=new Mesh{name="Katar blade rope"}; bladeRopeMesh.MarkDynamic();
                ropeGo.AddComponent<MeshFilter>().sharedMesh=bladeRopeMesh;
                bladeRopeRenderer=ropeGo.AddComponent<MeshRenderer>();
                bladeRopeRenderer.sharedMaterial=bladeRopeMaterial;
                bladeRopeRenderer.shadowCastingMode=ShadowCastingMode.Off; bladeRopeRenderer.receiveShadows=false;
                bladeRopeRenderer.renderingLayerMask=blade.renderingLayerMask;
                bladeRopeRenderer.enabled=false;
            }
            if(bladeSoftMaterial){
                var softGo=new GameObject("KatarBladeSoft"){layer=blade.gameObject.layer};
                softGo.transform.SetParent(view,false);
                bladeSoftMesh=new Mesh{name="Katar blade soft"}; bladeSoftMesh.MarkDynamic();
                softGo.AddComponent<MeshFilter>().sharedMesh=bladeSoftMesh;
                bladeSoftRenderer=softGo.AddComponent<MeshRenderer>();
                bladeSoftRenderer.sharedMaterial=bladeSoftMaterial;
                bladeSoftRenderer.shadowCastingMode=ShadowCastingMode.Off; bladeSoftRenderer.receiveShadows=false;
                bladeSoftRenderer.renderingLayerMask=blade.renderingLayerMask;
                bladeSoftRenderer.enabled=false;
            }
        }
        public void Hide(){count=0; if(renderer) renderer.enabled=false; if(bladeFxRenderer) bladeFxRenderer.enabled=false; if(bladeRopeRenderer) bladeRopeRenderer.enabled=false; if(bladeSoftRenderer) bladeSoftRenderer.enabled=false;}
        public void Dispose(){
            Hide();
            ReleaseMasks();
            if(renderer) UnityEngine.Object.Destroy(renderer.gameObject);
            UnityEngine.Object.Destroy(mesh); UnityEngine.Object.Destroy(material);
            if(bladeFxRenderer) UnityEngine.Object.Destroy(bladeFxRenderer.gameObject);
            if(bladeFxMesh) UnityEngine.Object.Destroy(bladeFxMesh);
            if(bladeRopeRenderer) UnityEngine.Object.Destroy(bladeRopeRenderer.gameObject);
            if(bladeRopeMesh) UnityEngine.Object.Destroy(bladeRopeMesh);
            if(bladeSoftRenderer) UnityEngine.Object.Destroy(bladeSoftRenderer.gameObject);
            if(bladeSoftMesh) UnityEngine.Object.Destroy(bladeSoftMesh);
        }
        public void ReleaseMasks(){
            foreach(var tex in masks)if(tex){
                if(Application.isPlaying)UnityEngine.Object.Destroy(tex);
                else UnityEngine.Object.DestroyImmediate(tex);
            }
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color col,float intensity,float u=0)
        {
            int i=points.Count;
            points.Add(a);points.Add(b);points.Add(c);points.Add(d);
            uv.Add(new Vector2(u,0));uv.Add(new Vector2(u+1,0));
            uv.Add(new Vector2(u+1,1));uv.Add(new Vector2(u,1));
            col.a=intensity;
            for(int j=0;j<4;j++) colors.Add(col);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        // Use a continuous strip for the perimeter. Short sparks still taper at both ends.
        void Strip(Vector3 a,Vector3 b,Vector3 across,Color c,float gain,int segment=0)
        {
            Quad(a-across,b-across,b+across,a+across,c,gain);
            int k=uv.Count-4;
            // Negative U selects the wider energy falloff, leaving card, sparks and trail unchanged.
            float start=segment==0?-1:-3f+(segment-1)/(float)N;
            float end=segment==0?-1:-3f+segment/(float)N;
            uv[k]=new Vector2(start,0);uv[k+1]=new Vector2(end,0);
            uv[k+2]=new Vector2(end,1);uv[k+3]=new Vector2(start,1);
        }
        void Ray(Vector3 a,Vector3 b,float width,Color c,float gain)
        {
            Vector3 along=(b-a)*.16f;
            Vector3 across=Vector3.Cross(along,a+b).normalized*width;
            Quad(a-along-across,b+along-across,b+along+across,a-along+across,c,gain);
        }
        static float Window(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void Card(float f,Color hue)
        {
            if(!thumb || !finger || f<111 || f>299) return;
            var grip=root.InverseTransformPoint((thumb.position+finger.position)*.5f);
            float toss=Window(274,299,f);
            float angle=(f-120)*.009f+.47f+6.283f*toss;
            Vector3 up=new Vector3(-Mathf.Sin(angle),Mathf.Cos(angle),.08f).normalized;
            Vector3 right=Vector3.Cross(up,grip.normalized).normalized;
            var center=grip+up*.033f+new Vector3(.09f*toss,.12f*Mathf.Sin(toss*Mathf.PI),.035f*toss);
            right*=.029f; up*=.042f;
            Quad(center-right-up,center+right-up,center+right+up,center-right+up,hue,
                Window(111,120,f)*(1-Window(284,299,f)),2);
        }
        void Trail(Matrix4x4 pose,float t,Color c,float glow,bool sample)
        {
            var slice=new Slice{tip=pose.MultiplyPoint3x4(Vector3.up*length),
                heel=pose.MultiplyPoint3x4(Vector3.up*.05f),at=t};
            if(sample && count>0 && (slice.tip-history[0].tip).sqrMagnitude>.81f) count=0;
            if(sample && (count==0 || t>history[0].at)){
                count=Math.Min(count+1,history.Length);
                for(int i=count-1;i>0;i--) history[i]=history[i-1];
                history[0]=slice;
            }
            for(int i=1;i<count;i++){
                float fade=1-(t-history[i].at)/.22f;
                if(fade<=0){count=i;break;}
                var x=history[i-1];var y=history[i];
                if((x.tip-y.tip).sqrMagnitude<.000001f) continue;
                Quad(x.heel,x.tip,y.tip,y.heel,c,glow*.82f*fade,4);
                int k=uv.Count-4;
                float age=Mathf.Clamp01((t-x.at)/.22f);
                uv[k]=new Vector2(4,age);uv[k+1]=new Vector2(5,age);
                uv[k+2]=new Vector2(5,1-fade);uv[k+3]=new Vector2(4,1-fade);
                Ray(x.tip,y.tip,.013f,c,glow*1.25f*fade);
            }
        }
        // 1P RSEQ event frames at 30 Hz. The runtime clips have an extra sample.
        // An END marker closes the window before rendering that frame.
        public static bool InFlourish(float seconds) => seconds>=28/30f && seconds<60/30f;
        public static bool InCoreInspect(float seconds) => seconds>=58/30f && seconds<288/30f;


        public void Tick(string clip,float time,float duration,float clock,bool attack,int source,int effect,float glow,bool useBladeFx=false)
        {
            if(!renderer || !sword || !power){Hide();return;}
            if((attack && (lastClip!=clip || time<lastTime)) || source<=0 || glow<=0 || (count>0 && clock-history[0].at>.22f)) count=0;
            lastClip=clip; lastTime=time;
            points.Clear();uv.Clear();colors.Clear();indices.Clear();
            fxPoints.Clear();fxUv.Clear();fxColors.Clear();fxIndices.Clear();
            if(bladeFxRenderer) bladeFxRenderer.enabled=false;
            if(bladeRopeRenderer) bladeRopeRenderer.enabled=false;
            if(bladeSoftRenderer) bladeSoftRenderer.enabled=false;
            float phase=Mathf.Clamp01(time/Mathf.Max(.001f,duration));
            bool mob=source==1 && useBladeFx && mobEdge!=null && bladeRopeRenderer;
            float act=clip=="apex_activate" && effect>0
                ? (mob ? (InFlourish(time)?1f:0f) : Window(.18f,.32f,phase)*(1-Window(.62f,.90f,phase))) : 0f;
            bool inspect=clip!=null && clip.StartsWith("apex_inspect",StringComparison.Ordinal);
            float inspectGain=inspect?Window(.08f,.2f,phase)*(1-Window(.82f,.97f,phase)):0;
            if(mob && clip=="apex_inspect_powercore")inspectGain=InCoreInspect(time)?1f:0f;
            if(mob && clip=="apex_inspect_powercore_variant")inspectGain=0;
            if(clip=="apex_inspect_powercore_variant") Card(time*30,Hue(source));
            int style=act>.01f?effect:source;
            if(style>0 && glow>0){
                if(style!=currentMask && material.HasProperty("_Edge")){
                    material.SetTexture("_Edge",GetMask(style));
                    currentMask=style;
                }
                var palette=KatarProfiles.Get(style);
                float fade=source==0?act:1;
                // Keep inspect pulses on the power palette, independent of activation selection.
                float pulse=inspectGain*(.72f+.18f*Mathf.Sin(clock*6f));
                act=Mathf.Max(act,pulse);
                var color=Color.Lerp(source>0?Hue(source):Hue(effect),Hue(effect),inspect?0:act);
                color=Color.Lerp(color,Color.Lerp(palette.secondary,palette.activation,inspect?0:act),.35f);
                var accent=style==2?new Color(1,.56f,.055f):style==5?new Color(1,.47f,.05f):Color.Lerp(color,Color.white,.27f);
                accent=Color.Lerp(accent,Color.Lerp(palette.main,palette.activation,inspect?0:act),.64f);
                float gain=fade*Mathf.Min(glow,2.5f)*(.82f+.09f*Mathf.Sin(clock*5.4f)+.7f*act+.48f*inspectGain);
                if(clip!=null && clip.StartsWith("apex_draw",StringComparison.Ordinal))gain*=Window(.05f,.45f,phase);
                Matrix4x4 pose=root.worldToLocalMatrix*sword.localToWorldMatrix;
                Matrix4x4 hub=root.worldToLocalMatrix*power.localToWorldMatrix;
                float rate=style==4?1.7f:style==5?8:style==6?-5:style==2?3:4;
                // Keep the Mobster power-source blade body through activation. The
                // selected activation style still drives the hub/ring mesh below;
                // gating this on style==1 dropped the blade body for every other style.
                if(useBladeFx && source==1 && (style==1 || act>.01f) && mobEdge!=null && bladeRopeRenderer){
                    BuildMobFlow(pose,gain,clock);
                    bladeRopeRenderer.enabled=true;
                    if(bladeFxRenderer!=null && bladeFxMesh!=null){
                        BuildMobGlow(pose,gain,clock);
                        bladeFxRenderer.enabled=true;
                    }
                    if(bladeSoftRenderer!=null && bladeSoftMesh!=null){
                        BuildMobSoft(pose,gain,clock);
                        bladeSoftRenderer.enabled=true;
                    }
                }
                else if(useBladeFx && (bladeFxRenderer != null || bladeRopeRenderer != null || bladeSoftRenderer != null)){
                    if(bladeFxRenderer != null){
                        BuildBladeGlow(pose,gain*1.3f,clock,bladeFxMesh,.022f,2.6f);
                        bladeFxRenderer.enabled=true;
                    }
                    if(bladeRopeRenderer != null){
                        BuildBladeGlow(pose,gain*.9f,clock,bladeRopeMesh,.042f,1.7f);
                        bladeRopeRenderer.enabled=true;
                    }
                    if(bladeSoftRenderer != null){
                        BuildBladeGlow(pose,gain*.75f,clock,bladeSoftMesh,.060f,1.1f);
                        bladeSoftRenderer.enabled=true;
                    }
                }
                else for(int side=0;side<2;side++){
                    var prev=pose.MultiplyPoint3x4(outline[side,0]);
                    for(int i=1;i<=N;i++){
                        float wave=clock*rate-i*.43f+side*2;
                        float wobble=Mathf.Sin(wave*2.8f+i*4.3f);
                        var pos=outline[side,i];
                        float noise=style==5?.004f:style==6?.0026f:.0008f;
                        pos.z+=(side*2-1)*noise*wobble;
                        var next=pose.MultiplyPoint3x4(pos);
                        float strength=gain*(.76f+.24f*Mathf.Sin(wave));
                        if(style==3 && i%5==0)strength*=.5f;
                        var across=Vector3.Cross(pose.MultiplyVector(Vector3.up),prev+next).normalized;
                        Strip(prev,next,across*(.017f+.006f*act),color,strength,i);
                        if(style==1 && i%6==2){
                            var bend=pose.MultiplyVector(new Vector3(.003f*wobble,.007f,(side*2-1)*(.005f+.003f*wobble)));
                            Ray(prev,next+bend,.002f,accent,strength*.6f);
                        }
                        if((style==2 || style==6 || act>0) && i%3!=0)
                            Ray(prev,next,.0025f,accent,strength*.48f);
                        if((style==5 || act>.1f) && i%3==1){
                            var outward=pose.MultiplyVector(new Vector3(.004f*wobble,.008f,(side*2-1)*(.009f+.006f*wobble)));
                            Ray(next,next+outward,.004f,accent,strength*.68f);
                        }
                        prev=next;
                    }
                }
                for(int side=-1;side<=1;side+=2){
                    Vector3 prev=default;
                    for(int i=0;i<=36;i++){
                        float angle=i*Mathf.PI/18+clock*rate*.45f*side;
                        float radius=.021f+.0015f*Mathf.Sin(angle*3-clock*4)+.009f*act;
                        var p=hub.MultiplyPoint3x4(new Vector3(side*.028f,radius*Mathf.Cos(angle),radius*Mathf.Sin(angle)));
                        if(i>0){
                            var radial=hub.MultiplyVector(new Vector3(0,Mathf.Cos(angle-.08727f),Mathf.Sin(angle-.08727f)));
                            Strip(prev,p,radial*(.011f+.003f*act),i%12<3?accent:color,gain*(i%12==0?.55f:1.12f));
                        }
                        if(act>.02f && i>0){
                            float energy=act*gain*(palette.coreBurst?.94f:.78f);
                            Vector3 Polar(float r,float theta) => hub.MultiplyPoint3x4(
                                new Vector3(side*.028f,r*Mathf.Cos(theta),r*Mathf.Sin(theta)));
                            float step=Mathf.PI/18;
                            if(style==2 || style==4){
                                float outer=radius+.009f+act*(style==2?.012f:.022f);
                                if(style==4 || i%9!=0)
                                    Ray(Polar(outer,angle-step),Polar(outer,angle),.006f,accent,energy);
                                if(style==4 && i%3==0)
                                    Ray(Polar(outer,angle),Polar(outer+.009f,angle),.003f,color,energy);
                            }
                            else if(style==6){
                                float u=(i-1)%12/12f;
                                Ray(Polar(radius+u*.041f*act,angle-step),Polar(radius+(u+1f/12)*.041f*act,angle),
                                    .006f,accent,energy*(1-u*.7f));
                            }
                            else if(style==1 && i%6==0){
                                float flicker=.009f*Mathf.Sin(clock*29+i);
                                Vector3 bend=Polar(radius+.018f,angle+.28f+flicker*12);
                                Ray(p,bend,.005f,color,energy);
                                Ray(bend,Polar(radius+.041f+flicker,angle+.12f),.004f,accent,energy);
                            }
                            else if(style==3 && i%3==0){
                                Ray(p,Polar(radius+act*(i%6==0?.048f:.022f),angle),.006f,accent,energy);
                            }
                            else if(style==5 && i%2==0){
                                float heat=.5f+.5f*Mathf.Sin(angle*7+clock*14);
                                Ray(p,Polar(radius+act*(.017f+.035f*heat),angle+.37f),.009f,accent,energy*(.4f+.6f*heat));
                            }
                        }
                        prev=p;
                    }
                }
                if(attack || count>0) Trail(pose,clock,Color.Lerp(palette.trail,color,.55f),gain,attack);
            }
            if(points.Count==0){Hide();return;}
            mesh.Clear();mesh.SetVertices(points);mesh.SetColors(colors);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,true);
            renderer.enabled=true;
        }
        // Gate A deep/points.csv: MOB fxControlPoints 1..8 / 9..16, not the lobby set.
        // X runs along sword Y. Project each side onto the imported mesh, which uses
        // a different origin and scale. Keep the CP spacing and separate left/right Z.
        const int FlowSteps=56;
        readonly Vector3[,] mobEdge;
        static Vector3[,] MobEdge(Vector3[] vertices,int[] triangles,float end)
        {
            float[] x={6.5f,8,10,13,15,17,19,20.1f};
            float[,] z={{2.3f,2.2f,2.1f,2,1.85f,1.7f,.6f,-.1f},
                        {-2.5f,-2.4f,-2.2f,-2.1f,-1.9f,-1.8f,-.8f,-.1f}};
            var edge=new Vector3[2,FlowSteps+1];
            for(int i=0;i<=FlowSteps;i++){
                int k=Math.Min(i/8,6);float f=i/8f-k;
                float y=Mathf.Lerp(.054f,end,Mathf.InverseLerp(x[0],x[7],Mathf.Lerp(x[k],x[k+1],f)));
                float low=float.PositiveInfinity,high=float.NegativeInfinity;
                for(int j=0;j<triangles.Length;j++){
                    var a=vertices[triangles[j]];
                    var b=vertices[triangles[j%3==2?j-2:j+1]];
                    if(y<Mathf.Min(a.y,b.y)||y>Mathf.Max(a.y,b.y))continue;
                    float hit=Mathf.Lerp(a.z,b.z,Mathf.InverseLerp(a.y,b.y,y));
                    low=Mathf.Min(low,hit);high=Mathf.Max(high,hit);
                }
                if(low>high)return null;
                for(int side=0;side<2;side++){
                    float cp=Mathf.Lerp(z[side,k],z[side,k+1],f);
                    float sign=side==0?-1:1;
                    float border=side==0?low:high;
                    // Limit residual CP deviation to half a millimetre at the edge.
                    float guide=-cp*(end-.054f)/(x[7]-x[0]);
                    edge[side,i]=new Vector3(0,y,border+sign*.0007f+Mathf.Clamp(guide-border,-.0005f,.0005f));
                }
            }
            return edge;
        }

        void BuildMobFlow(Matrix4x4 pose,float gain,float clock)
        {
            // One additive mesh. Shared cross sections keep the three bands continuous.
            for(int side=0;side<2;side++){
                for(int i=0;i<=FlowSteps;i++){
                    float u=i/(float)FlowSteps;
                    var p=pose.MultiplyPoint3x4(mobEdge[side,i]);
                    float phase=Mathf.Repeat(2.35f*u-clock*1.32f+side*.37f,1);
                    float pulse=Window(.30f,.48f,phase)*(1-Window(.48f,.60f,phase));
                    float fade=Window(0,.20f,u)*(1-Window(.82f,1,u));
                    var tint=Color.Lerp(new Color(.015f,.30f,1),new Color(.72f,1,1),pulse);
                    var across=pose.MultiplyVector(Vector3.forward).normalized;
                    for(int band=0;band<3;band++){
                        float width=band==0?.009f:band==1?.0036f:.001875f;
                        float alpha=band==0?.16f+.52f*pulse:band==1?.17f+2.9f*pulse:.55f+2.2f*pulse;
                        var c=band==0?new Color(.02f,.36f,1):tint;
                        c.a=gain*fade*alpha;
                        int v=fxPoints.Count;
                        fxPoints.Add(p-across*width);fxPoints.Add(p+across*width);
                        fxColors.Add(c);fxColors.Add(c);
                        fxUv.Add(new Vector2(0,u));fxUv.Add(new Vector2(1,u));
                        if(i==0)continue;
                        fxIndices.Add(v-6);fxIndices.Add(v);fxIndices.Add(v+1);
                        fxIndices.Add(v-6);fxIndices.Add(v+1);fxIndices.Add(v-5);
                    }
                }
            }
            UploadBlade(bladeRopeMesh);
        }


        // Gate B first slice: EFCT renderer 140 (rope_glow) and 137 (energy_soft).
        // Renderer field meanings are still partly unproven; geometry/alpha are SULFUR-scaled
        // but use the original materials, layer roles, counts, lifetimes and colour ranges.
        const float MobGlowWidth=.022f;
        const float MobGlowGain=.8f;
        const float MobSoftGain=.55f;
        const float MobDepthBias=.006f;
        const float MobRootExt=.060f;
        const float MobRootExtFrac=.10f;
        void BuildMobGlow(Matrix4x4 pose,float gain,float clock)
        {
            fxPoints.Clear();fxUv.Clear();fxColors.Clear();fxIndices.Clear();
            float alpha=MobGlowGain*Mathf.Min(gain,2f);
            for(int side=0;side<2;side++){
                var edgeRoot=pose.MultiplyPoint3x4(mobEdge[side,0])-Vector3.forward*MobDepthBias;
                var edgeNext=pose.MultiplyPoint3x4(mobEdge[side,1])-Vector3.forward*MobDepthBias;
                var ext=edgeRoot-(edgeNext-edgeRoot).normalized*MobRootExt;
                var across=pose.MultiplyVector(Vector3.forward).normalized*MobGlowWidth;
                float rootEnv=Window(0,.28f,MobRootExtFrac);
                int ev=fxPoints.Count;
                fxPoints.Add(ext-across);fxPoints.Add(edgeRoot-across);
                fxPoints.Add(edgeRoot+across);fxPoints.Add(ext+across);
                var er0=Color.white;er0.a=0f;
                var er1=Color.white;er1.a=alpha*rootEnv;
                fxColors.Add(er0);fxColors.Add(er1);fxColors.Add(er1);fxColors.Add(er0);
                fxUv.Add(new Vector2(0,0));fxUv.Add(new Vector2(0,0));
                fxUv.Add(new Vector2(1,0));fxUv.Add(new Vector2(1,0));
                fxIndices.Add(ev);fxIndices.Add(ev+1);fxIndices.Add(ev+2);
                fxIndices.Add(ev);fxIndices.Add(ev+2);fxIndices.Add(ev+3);
                var prev=edgeRoot;
                for(int i=1;i<=FlowSteps;i++){
                    var next=pose.MultiplyPoint3x4(mobEdge[side,i])-Vector3.forward*MobDepthBias;
                    float v0=(i-1)/(float)FlowSteps,v1=i/(float)FlowSteps;
                    float e0=Window(0,.28f,v0+MobRootExtFrac)*(1-Window(.80f,1f,v0));
                    float e1=Window(0,.28f,v1+MobRootExtFrac)*(1-Window(.80f,1f,v1));
                    int vi=fxPoints.Count;
                    fxPoints.Add(prev-across);fxPoints.Add(next-across);
                    fxPoints.Add(next+across);fxPoints.Add(prev+across);
                    var c0=Color.white;c0.a=alpha*e0;
                    var c1=Color.white;c1.a=alpha*e1;
                    fxColors.Add(c0);fxColors.Add(c1);fxColors.Add(c1);fxColors.Add(c0);
                    fxUv.Add(new Vector2(0,v0));fxUv.Add(new Vector2(0,v1));
                    fxUv.Add(new Vector2(1,v1));fxUv.Add(new Vector2(1,v0));
                    fxIndices.Add(vi);fxIndices.Add(vi+1);fxIndices.Add(vi+2);
                    fxIndices.Add(vi);fxIndices.Add(vi+2);fxIndices.Add(vi+3);
                    prev=next;
                }
            }
            UploadBlade(bladeFxMesh);
        }
        static float MobHash(int a,int b,int c)
        {
            float v=Mathf.Sin(a*12.9898f+b*78.233f+c*37.719f)*43758.5453f;
            return v-Mathf.Floor(v);
        }
        static float MobBitsFade(float t)
        {
            // Gate A Graph Scalar attr7 (bits_L/R): quick rise, hold, end fade.
            t=Mathf.Clamp01(t);
            if(t<.033019f)return t/.033019f;
            if(t<.752773f)return 1f;
            return 1f-(t-.752773f)/(1f-.752773f);
        }
        static float MobSoftFade(float t)
        {
            // Gate A Graph Scalar attr16 (left curve), approximate piecewise.
            t=Mathf.Clamp01(t);
            if(t<.04492f)return Mathf.Lerp(0f,.02459f,t/.04492f);
            if(t<.151871f)return Mathf.Lerp(.02459f,.172131f,(t-.04492f)/(.151871f-.04492f));
            if(t<.247474f)return Mathf.Lerp(.172131f,.998967f,(t-.151871f)/(.247474f-.151871f));
            if(t<.400699f)return Mathf.Lerp(.998967f,.272406f,(t-.247474f)/(.400699f-.247474f));
            if(t<.530776f)return Mathf.Lerp(.272406f,.077868f,(t-.400699f)/(.530776f-.400699f));
            if(t<.751212f)return Mathf.Lerp(.077868f,.011874f,(t-.530776f)/(.751212f-.530776f));
            return Mathf.Lerp(.011874f,0f,(t-.751212f)/(1f-.751212f));
        }
        // Keep V continuous across each sprite. The repeating sampler wraps after interpolation.
        void BuildMobSoft(Matrix4x4 pose,float gain,float clock)
        {
            const int grid=4;
            const int slots=30;
            fxPoints.Clear();fxUv.Clear();fxColors.Clear();fxIndices.Clear();
            float baseA=Mathf.Min(gain,2f);
            float scale=(length-.054f)/(20.1f-6.5f);
            for(int side=0;side<2;side++){
                float amax=side==0?.90f:.65f;
                for(int k=0;k<slots;k++){
                    float life=Mathf.Lerp(1.2f,1.7f,MobHash(k,side,0));
                    float phase=MobHash(k,side,1)*life;
                    float total=clock+phase;
                    int cycle=Mathf.FloorToInt(total/life);
                    float age=total-cycle*life;
                    int seed=k+cycle*17;
                    float u=Mathf.Lerp(8f/FlowSteps,40f/FlowSteps,MobHash(seed,side,2));
                    float alphaRand=Mathf.Lerp(.50f,amax,MobHash(seed,side,3));
                    float radius=Mathf.Lerp(1f,1.5f,MobHash(seed,side,4));
                    float angle=MobHash(seed,side,5)*6.2831853f;
                    int seq=Mathf.FloorToInt(MobHash(seed,side,6)*4f);
                    float lateral=(MobHash(seed,side,7)-.5f)*.024f;
                    float speed=(2f+2f*MobHash(seed,side,8))*scale*.5f;
                    float acc=1.5f*scale*.5f;
                    float vnoise=MobHash(seed,side,9);
                    float ef=Mathf.Clamp01(u)*FlowSteps;
                    int ei=Mathf.Min((int)ef,FlowSteps-1);
                    Vector3 local=Vector3.Lerp(mobEdge[side,ei],mobEdge[side,ei+1],ef-ei);
                    local.z+=lateral;
                    Vector3 center=pose.MultiplyPoint3x4(local);
                    center+=pose.MultiplyVector(Vector3.up)*(speed*age);
                    center+=pose.MultiplyVector(Vector3.forward)*((side==0?-1f:1f)*acc*age*age*.5f);
                    center-=Vector3.forward*MobDepthBias;
                    float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                    var ex=new Vector3(cs,sn,0f);
                    var ey=new Vector3(-sn,cs,0f);
                    float half=radius*scale*1.2f;
                    float a=baseA*alphaRand*MobSoftFade(age/life);
                    int vi=fxPoints.Count;
                    for(int gy=0;gy<=grid;gy++){
                        for(int gx=0;gx<=grid;gx++){
                            float nx=gx/(float)grid*2f-1f,ny=gy/(float)grid*2f-1f;
                            float d=Mathf.Sqrt(nx*nx+ny*ny);
                            float shape=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(1f-d));
                            fxPoints.Add(center+ex*(nx*half)+ey*(ny*half));
                            fxColors.Add(new Color(1f,.66f,1f,a*shape));
                            float uu=gx/(float)grid,vv=gy/(float)grid;
                            if((seq&1)!=0)uu=1f-uu;
                            if((seq&2)!=0)vv=1f-vv;
                            fxUv.Add(new Vector2(uu,vv+vnoise));
                        }
                    }
                    for(int gy=0;gy<grid;gy++){
                        for(int gx=0;gx<grid;gx++){
                            int i0=vi+gy*(grid+1)+gx;
                            fxIndices.Add(i0);fxIndices.Add(i0+1);fxIndices.Add(i0+grid+2);
                            fxIndices.Add(i0);fxIndices.Add(i0+grid+2);fxIndices.Add(i0+grid+1);
                        }
                    }
                }
            }
            // Gate B bits approximation: no 0656b13021e811aa material. Uses energy_soft
            // texture; bits_L/R paths CP3..8 / CP11..16, 20/s, life .5..1, radius .025..08.
            const int bitSlots=15;
            for(int side=0;side<2;side++){
                for(int k=0;k<bitSlots;k++){
                    float life=Mathf.Lerp(.5f,1f,MobHash(k,side,20));
                    float phase=MobHash(k,side,21)*life;
                    float total=clock+phase;
                    int cycle=Mathf.FloorToInt(total/life);
                    float age=total-cycle*life;
                    int seed=k+cycle*19+73;
                    float u=Mathf.Lerp(2f/7f,1f,MobHash(seed,side,22));
                    float alphaRand=Mathf.Lerp(20f/255f,1f,MobHash(seed,side,23));
                    float radius=Mathf.Lerp(.025f,.08f,MobHash(seed,side,24));
                    float angle=MobHash(seed,side,25)*6.2831853f;
                    int seq=Mathf.FloorToInt(MobHash(seed,side,26)*4f);
                    float lateral=(MobHash(seed,side,27)-.5f)*.006f;
                    float along=Mathf.Lerp(1f,4f,MobHash(seed,side,28));
                    float across=Mathf.Lerp(-1f,1f,MobHash(seed,side,29));
                    float normal=side==0?Mathf.Lerp(1f,2f,MobHash(seed,side,30)):Mathf.Lerp(-2f,-1f,MobHash(seed,side,30));
                    float vnoise=MobHash(seed,side,31);
                    float ef=Mathf.Clamp01(u)*FlowSteps;
                    int ei=Mathf.Min((int)ef,FlowSteps-1);
                    Vector3 local=Vector3.Lerp(mobEdge[side,ei],mobEdge[side,ei+1],ef-ei);
                    local.z+=lateral;
                    Vector3 center=pose.MultiplyPoint3x4(local);
                    center+=pose.MultiplyVector(Vector3.up)*(along*scale*.5f*age);
                    center+=pose.MultiplyVector(Vector3.forward)*(across*scale*.5f*age);
                    center+=pose.MultiplyVector(Vector3.right)*(normal*scale*.5f*age+2f*scale*.5f*.5f*age*age);
                    float tb=age*5f+seed*1.7f;
                    center+=pose.MultiplyVector(new Vector3(Mathf.Sin(tb),Mathf.Cos(tb*1.3f),Mathf.Sin(tb*.7f)))*(scale*.15f);
                    center-=Vector3.forward*MobDepthBias;
                    float cs=Mathf.Cos(angle),sn=Mathf.Sin(angle);
                    var ex=new Vector3(cs,sn,0f);
                    var ey=new Vector3(-sn,cs,0f);
                    float half=radius*scale*1.2f;
                    float a=Mathf.Min(gain,2f)*alphaRand*MobBitsFade(age/life);
                    int vi=fxPoints.Count;
                    for(int gy=0;gy<=grid;gy++){
                        for(int gx=0;gx<=grid;gx++){
                            float nx=gx/(float)grid*2f-1f,ny=gy/(float)grid*2f-1f;
                            float d=Mathf.Sqrt(nx*nx+ny*ny);
                            float shape=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(1f-d));
                            fxPoints.Add(center+ex*(nx*half)+ey*(ny*half));
                            fxColors.Add(new Color(1f,1f,1f,a*shape));
                            float uu=gx/(float)grid,vv=gy/(float)grid;
                            if((seq&1)!=0)uu=1f-uu;
                            if((seq&2)!=0)vv=1f-vv;
                            fxUv.Add(new Vector2(uu,vv+vnoise));
                        }
                    }
                    for(int gy=0;gy<grid;gy++){
                        for(int gx=0;gx<grid;gx++){
                            int i0=vi+gy*(grid+1)+gx;
                            fxIndices.Add(i0);fxIndices.Add(i0+1);fxIndices.Add(i0+grid+2);
                            fxIndices.Add(i0);fxIndices.Add(i0+grid+2);fxIndices.Add(i0+grid+1);
                        }
                    }
                }
            }
            UploadBlade(bladeSoftMesh);
        }

        void BuildBladeGlow(Matrix4x4 pose,float gain,float clock,Mesh target,float halfWidth,float speed)
        {
            fxPoints.Clear();fxUv.Clear();fxColors.Clear();fxIndices.Clear();
            for(int side=0;side<2;side++){
                var prev=pose.MultiplyPoint3x4(outline[side,0]);
                for(int i=1;i<=N;i++){
                    var pos=outline[side,i];
                    float wave=clock*speed-i*.43f+side*2f;
                    pos.z+=(side*2-1)*.0012f*Mathf.Sin(wave*2.8f+i*4.3f);
                    var next=pose.MultiplyPoint3x4(pos);
                    var across=Vector3.Cross(pose.MultiplyVector(Vector3.up),prev+next).normalized*halfWidth;
                    float v0=(i-1)/(float)N,v1=i/(float)N;
                    float e0=Mathf.SmoothStep(0f,1f,Mathf.Min(v0,1-v0)/.06f);
                    float e1=Mathf.SmoothStep(0f,1f,Mathf.Min(v1,1-v1)/.06f);
                    int vi=fxPoints.Count;
                    fxPoints.Add(prev-across);fxPoints.Add(next-across);
                    fxPoints.Add(next+across);fxPoints.Add(prev+across);
                    var c0=Color.white;c0.a=gain*e0;
                    var c1=Color.white;c1.a=gain*e1;
                    fxColors.Add(c0);fxColors.Add(c1);fxColors.Add(c1);fxColors.Add(c0);
                    fxUv.Add(new Vector2(0,v0));fxUv.Add(new Vector2(0,v1));
                    fxUv.Add(new Vector2(1,v1));fxUv.Add(new Vector2(1,v0));
                    fxIndices.Add(vi);fxIndices.Add(vi+1);fxIndices.Add(vi+2);
                    fxIndices.Add(vi);fxIndices.Add(vi+2);fxIndices.Add(vi+3);
                    prev=next;
                }
            }
            UploadBlade(target);
        }
        void UploadBlade(Mesh target)
        {
            target.Clear();
            target.SetVertices(fxPoints);
            target.SetColors(fxColors);
            target.SetUVs(0,fxUv);
            target.SetTriangles(fxIndices,0,true);
            target.RecalculateBounds();
        }
    }
}
