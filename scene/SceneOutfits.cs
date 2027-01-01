using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using Spine.Unity;
using UnityEngine;
using UnityEngine.SceneManagement;

[BepInPlugin("user.elvenwatcher.sceneoutfits","Elven Watcher Scene Outfits","1.1.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class SceneOutfits : BaseUnityPlugin {
 const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 object plugin;
 FieldInfo outfitField,hairField,shadesField,originalField;
 MethodInfo findHair;
 string root,look;
 float nextScan;
 int sceneHandle=-1;
 readonly Dictionary<string,short[]> palettes=new Dictionary<string,short[]>();
 readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
 readonly Dictionary<Renderer,Material[]> renderers=new Dictionary<Renderer,Material[]>();
 readonly List<Material> created=new List<Material>();
 sealed class GraphicState { public Texture source,previous; public bool had; }
 readonly Dictionary<SkeletonGraphic,List<GraphicState>> graphics=new Dictionary<SkeletonGraphic,List<GraphicState>>();
 void Awake(){
  try{
   root=Path.Combine(Path.GetDirectoryName(Info.Location),"assets");
   Type t=Type.GetType("HeroineOutfits.Plugin, HeroineOutfits",true);
   plugin=t.GetField("Instance",Flags).GetValue(null);
   if(plugin==null)throw new Exception("HeroineOutfits is not ready");
   outfitField=t.GetField("_outfit",Flags);hairField=t.GetField("_hair",Flags);
   Type h=t.Assembly.GetType("HeroineOutfits.HairColour",true);
   findHair=h.GetMethod("Find",Flags);shadesField=h.GetField("Shades",Flags);originalField=h.GetField("Original",Flags);
   using(var r=new BinaryReader(File.OpenRead(Path.Combine(root,"clothlut.bin")),Encoding.UTF8)){
    int n=r.ReadInt32();
    for(int i=0;i<n;i++){
     string name=Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
     var table=new short[4096*3];for(int j=0;j<table.Length;j++)table[j]=r.ReadInt16();
     palettes[name]=table;
    }
   }
  }catch(Exception e){plugin=null;Logger.LogError(e);}
 }
 Texture2D Load(string path){
  var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
  if(!t.LoadImage(File.ReadAllBytes(path))){Destroy(t);throw new Exception("Invalid image: "+path);}
  t.hideFlags=HideFlags.HideAndDontSave;return t;
 }
 static byte Clamp(int x){return (byte)Math.Max(0,Math.Min(255,x));}
 Texture2D Replacement(Texture source,string outfit,string hair){
  if(source==null)return null;
  string name=source.name;
  if(String.IsNullOrEmpty(name)||Path.GetFileName(name)!=name)return null;
  string maskPath=Path.Combine(root,"masks",name+".png");
  if(!File.Exists(maskPath))return null;
  Texture2D cached;if(textures.TryGetValue(name,out cached))return cached;
  string imagePath=Path.Combine(root,"originals",name+".png");if(!File.Exists(imagePath))return null;
  Texture2D image=null,mask=null;
  try{
   image=Load(imagePath);mask=Load(maskPath);
   if(image.width!=mask.width||image.height!=mask.height)return null;
   Color32[] p=image.GetPixels32(),m=mask.GetPixels32();
   object colour=findHair.Invoke(null,new object[]{hair});
   Color32[] to=colour==null?null:(Color32[])shadesField.GetValue(colour);
   Color32[] from=(Color32[])originalField.GetValue(null);
   short[] lut;palettes.TryGetValue(outfit,out lut);
   for(int i=0;i<p.Length;i++){
    Color32 c=p[i];int shade=m[i].r,alpha=c.a;
    if(alpha==0)continue;
    if(to!=null&&shade>=1&&shade<=5){
     Color32 a=from[shade-1],b=to[shade-1];
     c.r=Clamp(c.r+(b.r-a.r)*alpha/255);c.g=Clamp(c.g+(b.g-a.g)*alpha/255);c.b=Clamp(c.b+(b.b-a.b)*alpha/255);
    }else if(lut!=null&&m[i].g!=0){
     int index=(((c.r>>4)<<8)|((c.g>>4)<<4)|(c.b>>4))*3;
     c.r=Clamp(c.r+lut[index]*alpha/255);c.g=Clamp(c.g+lut[index+1]*alpha/255);c.b=Clamp(c.b+lut[index+2]*alpha/255);
    }
    p[i]=c;
   }
   image.SetPixels32(p);image.filterMode=source.filterMode;image.wrapMode=source.wrapMode;
   image.name="SceneOutfit_"+name;image.Apply(false,true);
   textures[name]=image;Logger.LogInfo("Scene atlas updated: "+name);
   var result=image;image=null;return result;
  }finally{if(image!=null)Destroy(image);if(mask!=null)Destroy(mask);}
 }
 void Update(){
  if(plugin==null||Time.realtimeSinceStartup<nextScan)return;
  nextScan=Time.realtimeSinceStartup+1.5f;
  try{
   int current=SceneManager.GetActiveScene().handle;
   if(current!=sceneHandle){Clear();sceneHandle=current;}
   string outfit=((ConfigEntry<string>)outfitField.GetValue(plugin)).Value??"";
   string hair=((ConfigEntry<string>)hairField.GetValue(plugin)).Value??"";
   string key=outfit+"\n"+hair;
   if(look!=key){Clear();look=key;}
   if(outfit.Length==0&&hair.Length==0)return;
   foreach(MeshRenderer renderer in Resources.FindObjectsOfTypeAll<MeshRenderer>()){
    if(renderer==null||!renderer.gameObject.scene.IsValid()||!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderers.ContainsKey(renderer))continue;
    Material[] old=renderer.sharedMaterials,changed=null;
    for(int i=0;i<old.Length;i++){
     if(old[i]==null)continue;
     Texture replacement=Replacement(old[i].mainTexture,outfit,hair);if(replacement==null)continue;
     if(changed==null)changed=(Material[])old.Clone();
     var mat=new Material(old[i]){hideFlags=HideFlags.HideAndDontSave};mat.mainTexture=replacement;created.Add(mat);changed[i]=mat;
    }
    if(changed!=null){renderers.Add(renderer,old);renderer.sharedMaterials=changed;}
   }
   foreach(SkeletonGraphic g in Resources.FindObjectsOfTypeAll<SkeletonGraphic>()){
    if(g==null||!g.gameObject.scene.IsValid()||!g.isActiveAndEnabled||graphics.ContainsKey(g))continue;
    Texture first=g.mainTexture;if(first==null||!File.Exists(Path.Combine(root,"masks",first.name+".png")))continue;
    var states=new List<GraphicState>();
    string baseName=System.Text.RegularExpressions.Regex.Replace(first.name,@"_2$","");
    foreach(Texture2D source in Resources.FindObjectsOfTypeAll<Texture2D>()){
     if(source==null||(source!=first&&source.name!=baseName&&source.name!=baseName+"_2"))continue;
     Texture replacement=Replacement(source,outfit,hair);if(replacement==null)continue;
     Texture previous;bool had=g.CustomTextureOverride.TryGetValue(source,out previous);
     states.Add(new GraphicState{source=source,previous=previous,had=had});g.CustomTextureOverride[source]=replacement;
    }
    if(states.Count>0)graphics.Add(g,states);
   }
  }catch(Exception e){Logger.LogError(e);nextScan=Time.realtimeSinceStartup+10f;}
 }
 void Clear(){
  foreach(var item in renderers)if(item.Key!=null)item.Key.sharedMaterials=item.Value;
  renderers.Clear();
  foreach(var item in graphics){
   if(item.Key==null)continue;
   foreach(var s in item.Value)if(s.had)item.Key.CustomTextureOverride[s.source]=s.previous;else item.Key.CustomTextureOverride.Remove(s.source);
  }
  graphics.Clear();
  foreach(var m in created)if(m!=null)Destroy(m);created.Clear();
  foreach(var t in textures.Values)if(t!=null)Destroy(t);textures.Clear();
 }
 void OnDestroy(){Clear();}
}