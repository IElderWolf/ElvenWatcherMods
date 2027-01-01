using System;
using System.IO;
using System.Globalization;
using Spine;
class NullLoader : TextureLoader {
 public void Load(AtlasPage page,string path) {}
 public void Unload(object texture) {}
}
class SpineUvDump {
 static string Floats(float[] a) { return String.Join(",",Array.ConvertAll(a,x=>x.ToString("R",CultureInfo.InvariantCulture))); }
 static string Ints(int[] a) { return String.Join(",",Array.ConvertAll(a,x=>x.ToString(CultureInfo.InvariantCulture))); }
 static void Main(string[] args) {
  CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
  foreach(string file in Directory.GetFiles(args[0],"*.skel")) {
   string name=Path.GetFileNameWithoutExtension(file), atlasFile=Path.Combine(args[1],name+".atlas");
   if(!File.Exists(atlasFile))continue;
   try {
    var atlas=new Atlas(new StringReader(File.ReadAllText(atlasFile)),"",new NullLoader());
    var binary=new SkeletonBinary(new AtlasAttachmentLoader(new[]{atlas}));
    SkeletonData data;
    using(var stream=File.OpenRead(file))data=binary.ReadSkeletonData(stream);
    using(var w=new StreamWriter(Path.Combine(args[2],name+".uv.tsv"))) {
     foreach(var skin in data.Skins)foreach(var entry in skin.Attachments) {
      var r=entry.Attachment as RegionAttachment;
      var m=entry.Attachment as MeshAttachment;
      AtlasRegion region=null;float[] uv=null;int[] tri=null;string path=null;
      if(r!=null){region=r.Region as AtlasRegion;uv=r.UVs;tri=new[]{0,1,2,2,3,0};path=r.Path;}
      else if(m!=null){region=m.Region as AtlasRegion;uv=m.UVs;tri=m.Triangles;path=m.Path;}
      if(region==null||region.page==null||uv==null||tri==null)continue;
      w.WriteLine(region.page.name+"\t"+entry.Name+"\t"+path+"\t"+Floats(uv)+"\t"+Ints(tri));
     }
    }
    Console.WriteLine(name+" OK");
   }catch(Exception e){Console.WriteLine(name+" ERROR "+e.Message);}
  }
 }
}