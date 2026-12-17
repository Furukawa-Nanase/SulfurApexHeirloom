using System;
using System.IO;
using UnityEngine;

namespace SulfurKarambit
{
    // Only the single-frame, single-face BC1 files used by the installed GMod material set.
    public static class KatarExponent
    {
        public static Texture2D Read(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            var stream = reader.BaseStream;
            if (reader.ReadInt32()!=0x00465456 || reader.ReadInt32()!=7 || reader.ReadInt32()!=5)
                throw new InvalidDataException("Expected VTF 7.5");
            int header = reader.ReadInt32();
            int w = reader.ReadUInt16(), h = reader.ReadUInt16();
            if (w<4 || h<4 || w>4096 || h>4096 || (w&(w-1))!=0 || (h&(h-1))!=0 ||
                (reader.ReadInt32() & 0x4000)!=0 || reader.ReadUInt16()!=1)
                throw new InvalidDataException("Not a single 2D image");
            stream.Position=52;
            if (reader.ReadUInt32()!=13) throw new InvalidDataException("Expected DXT1");
            int levels=reader.ReadByte();
            stream.Position=63;
            if (reader.ReadUInt16()!=1) throw new InvalidDataException("Depth");
            stream.Position=68;
            int resources=reader.ReadInt32(), start=-1;
            if(resources<1 || resources>32 || header<80+8*resources) throw new InvalidDataException("Directory");
            stream.Position=80;
            for(int i=0;i<resources;i++){
                int tag=reader.ReadInt32(),offset=reader.ReadInt32();
                if(tag==0x30) start=offset;
            }
            if(start<header || levels<1 || levels>13) throw new InvalidDataException("Image offset");
            int size=0;
            var sizes=new int[levels];
            for(int i=0;i<levels;i++){
                sizes[i]=Math.Max(1,w>> (i+2))*Math.Max(1,h>> (i+2))*8;
                size+=sizes[i];
            }
            if((long)start+size>stream.Length) throw new InvalidDataException("Truncated mips");
            byte[] bc=new byte[size];
            // VTF stores the smallest mip first. Unity expects largest first.
            int dest=0;
            for(int i=0;i<levels;i++){
                stream.Position=start+size-dest-sizes[i];
                if(reader.Read(bc,dest,sizes[i])!=sizes[i])throw new EndOfStreamException();
                dest+=sizes[i];
            }
            var tex=new Texture2D(w,h,TextureFormat.DXT1,levels,true){name=Path.GetFileNameWithoutExtension(path)};
            try{
                tex.LoadRawTextureData(bc);
                tex.Apply(false,true);
                return tex;
            }
            catch{UnityEngine.Object.Destroy(tex);throw;}
        }
    }
}
