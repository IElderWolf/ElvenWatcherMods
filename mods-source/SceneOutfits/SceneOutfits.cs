using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Spine.Unity;
using UnityEngine;
using UnityEngine.SceneManagement;

[BepInPlugin("user.elvenwatcher.sceneoutfits","Elven Watcher Scene Outfits","1.2.2")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class SceneOutfits : BaseUnityPlugin {
 const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 object plugin;
 static SceneOutfits instance;
 Harmony sceneHooks;
 FieldInfo galleryRenderer;
 FieldInfo outfitField,hairField,shadesField,originalField;
 MethodInfo findHair;
 string root,look;
 float nextScan;
 int sceneHandle=-1;
 readonly Dictionary<string,short[]> palettes=new Dictionary<string,short[]>();
 readonly Dictionary<string,Texture2D> textures=new Dictionary<string,Texture2D>();
 readonly Dictionary<Renderer,Material[]> renderers=new Dictionary<Renderer,Material[]>();
 readonly List<Material> created=new List<Material>();
  sealed class GraphicState {
  public Texture source, previous, replacement;
  public bool had, single;
 }
 sealed class MaterialState {
  public Material source, previous, replacement;
  public bool had;
 }
 readonly Dictionary<SkeletonRenderer,List<MaterialState>> skeletons =
  new Dictionary<SkeletonRenderer,List<MaterialState>>();
 sealed class GraphicBinding {
  public SkeletonDataAsset asset;
  public Spine.Skeleton skeleton;
  public readonly List<GraphicState> states=new List<GraphicState>();
 }
 readonly Dictionary<SkeletonGraphic,GraphicBinding> graphics=new Dictionary<SkeletonGraphic,GraphicBinding>();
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
   instance=this;
   InstallSceneHooks();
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
   if(image.width!=mask.width||image.height!=mask.height||image.width!=source.width||image.height!=source.height)return null;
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
 void InstallSceneHooks(){
  sceneHooks=new Harmony("user.elvenwatcher.sceneoutfits.start");
  Type gallery=AccessTools.TypeByName("SpineToolkit.BaseSpineController");
  if(gallery!=null){
   galleryRenderer=AccessTools.Field(gallery,"skeletonRenderer");
   PatchStart(AccessTools.Method(gallery,"PlayFirstAnimation",Type.EmptyTypes), "BeforeGalleryAnimation", false);
   PatchStart(AccessTools.Method(gallery,"PlayAnimation",new[]{typeof(int)}), "BeforeGalleryAnimation", false);
  }
  PatchStart(AccessTools.Method(typeof(SkeletonRenderer),"Initialize",new[]{typeof(bool),typeof(bool)}),
   "AfterRendererInitialize", true);
  var settlement=AccessTools.TypeByName("UI.NekokoUI.BattleSettlement.BattleSettlementControllerSub");
  if(settlement!=null)PatchStart(AccessTools.Method(settlement,"UpdateSpine"),"AfterGallerySelection",true);
 }
 void PatchStart(MethodInfo target,string callback,bool postfix){
  if(target==null){Logger.LogWarning("Missing scene hook: "+callback);return;}
  try{
   var hook=new HarmonyMethod(typeof(SceneOutfits).GetMethod(callback,Flags));
   if(postfix)sceneHooks.Patch(target,postfix:hook);
   else sceneHooks.Patch(target,prefix:hook);
  }catch(Exception e){Logger.LogWarning(callback+": "+e.Message);}
 }
 static void BeforeGalleryAnimation(Component __instance){
  var current=instance;
  if(current==null||current.plugin==null||__instance==null)return;
  try{
   if(current.galleryRenderer!=null)
    current.ApplyStartingRenderer(current.galleryRenderer.GetValue(__instance) as SkeletonRenderer);
   foreach(var renderer in __instance.GetComponentsInChildren<SkeletonRenderer>(true))
    current.ApplyStartingRenderer(renderer);
   foreach(var graphic in __instance.GetComponentsInChildren<SkeletonGraphic>(true))
    current.ApplyStartingGraphic(graphic);
  }catch(Exception e){current.Logger.LogWarning(e);}
 }
 static void AfterRendererInitialize(SkeletonRenderer __instance){
  var current=instance;
  if(current==null||current.plugin==null)return;
  try{current.ApplyStartingRenderer(__instance);}catch(Exception e){current.Logger.LogWarning(e);}
 }
 static void AfterGallerySelection(object __0){
  var current=instance;
  if(current==null||current.plugin==null||__0==null)return;
  try{
   object controller=AccessTools.Field(__0.GetType(),"uiSpineController").GetValue(__0);
   if(controller==null)return;
   var graphic=AccessTools.Field(controller.GetType(),"skeletonGraphic").GetValue(controller) as SkeletonGraphic;
   current.ApplyStartingGraphic(graphic);
  }catch(Exception e){current.Logger.LogWarning(e);}
 }
 void ApplyStartingRenderer(SkeletonRenderer renderer){
  if(renderer==null||!renderer.gameObject.scene.IsValid()||renderer.Skeleton==null)return;
  string outfit,hair;
  if(!RefreshLook(out outfit,out hair)||skeletons.ContainsKey(renderer))return;
  BindSkeleton(renderer,outfit,hair);
 }
 void ApplyStartingGraphic(SkeletonGraphic graphic){
  if(graphic==null||!graphic.gameObject.scene.IsValid()||!graphic.IsValid)return;
  string outfit,hair;
  if(!RefreshLook(out outfit,out hair))return;
  BindGraphic(graphic,outfit,hair);
 }
 bool RefreshLook(out string outfit,out string hair){
  int current=SceneManager.GetActiveScene().handle;
  outfit=((ConfigEntry<string>)outfitField.GetValue(plugin)).Value??"";
  hair=((ConfigEntry<string>)hairField.GetValue(plugin)).Value??"";
  string key=outfit+"\n"+hair;
  if(sceneHandle!=current||look!=key){Clear();sceneHandle=current;look=key;}
  return outfit.Length!=0||hair.Length!=0;
 }
 void Update(){
  if(plugin==null||Time.realtimeSinceStartup<nextScan)return;
  nextScan=Time.realtimeSinceStartup+0.25f;
  try{
   string outfit,hair;
   if(!RefreshLook(out outfit,out hair))return;
   foreach(SkeletonRenderer skeleton in UnityEngine.Object.FindObjectsOfType<SkeletonRenderer>()){
    if(skeleton.isActiveAndEnabled&&!skeletons.ContainsKey(skeleton))
     BindSkeleton(skeleton,outfit,hair);
   }
   foreach(MeshRenderer renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>()){
    if(renderer.GetComponent<SkeletonRenderer>()!=null)continue;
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
   foreach(SkeletonGraphic graphic in UnityEngine.Object.FindObjectsOfType<SkeletonGraphic>()){
    if(graphic.isActiveAndEnabled&&graphic.IsValid)
     BindGraphic(graphic,outfit,hair);
   }
  }catch(Exception e){Logger.LogError(e);nextScan=Time.realtimeSinceStartup+10f;}
 }
 static IEnumerable<Material> AtlasMaterials(SkeletonDataAsset data){
  if(data==null||data.atlasAssets==null)yield break;
  var seen=new HashSet<Material>();
  foreach(var atlas in data.atlasAssets){
   if(atlas==null)continue;
   foreach(var material in atlas.Materials)
    if(material!=null&&seen.Add(material))yield return material;
  }
 }
 void BindSkeleton(SkeletonRenderer skeleton,string outfit,string hair){
  var states=new List<MaterialState>();
  foreach(var material in AtlasMaterials(skeleton.skeletonDataAsset)){
   Material previous;
   bool had=skeleton.CustomMaterialOverride.TryGetValue(material,out previous);
   Material basis=previous!=null?previous:material;
   Texture replacement=Replacement(basis.mainTexture,outfit,hair);
   if(replacement==null)continue;
   var clone=new Material(basis){hideFlags=HideFlags.HideAndDontSave};
   clone.mainTexture=replacement;
   created.Add(clone);
   states.Add(new MaterialState{source=material,previous=previous,replacement=clone,had=had});
   skeleton.CustomMaterialOverride[material]=clone;
  }
  if(states.Count>0)skeletons.Add(skeleton,states);
 }
 void BindGraphic(SkeletonGraphic graphic,string outfit,string hair){
  var asset=graphic.SkeletonDataAsset;
  var skeleton=graphic.Skeleton;
  GraphicBinding previousBinding;
  if(graphics.TryGetValue(graphic,out previousBinding)){
   if(previousBinding.asset==asset&&ReferenceEquals(previousBinding.skeleton,skeleton))return;
   UnbindGraphic(graphic,previousBinding);
  }
  if(asset==null||skeleton==null)return;
  var binding=new GraphicBinding{asset=asset,skeleton=skeleton};
  var seen=new HashSet<Texture>();
  foreach(var material in AtlasMaterials(asset)){
   Texture source=material.mainTexture;
   if(source==null||!seen.Add(source))continue;
   Texture replacement=Replacement(source,outfit,hair);
   if(!graphic.allowMultipleCanvasRenderers){
    if(replacement!=null){
     binding.states.Add(new GraphicState{single=true,previous=graphic.OverrideTexture,replacement=replacement});
     graphic.OverrideTexture=replacement;
    }
    break;
   }
   if(replacement==null)continue;
   Texture previous;
   bool had=graphic.CustomTextureOverride.TryGetValue(source,out previous);
   binding.states.Add(new GraphicState{source=source,previous=previous,had=had,replacement=replacement});
   graphic.CustomTextureOverride[source]=replacement;
  }
  graphics.Add(graphic,binding);
  if(binding.states.Count>0)
   Logger.LogInfo("CG graphic applied: "+asset.name+" ("+binding.states.Count+" atlas pages)");
 }
 void UnbindGraphic(SkeletonGraphic graphic,GraphicBinding binding){
  if(graphic!=null){
   foreach(var state in binding.states){
    if(state.single){
     if(graphic.OverrideTexture==state.replacement)graphic.OverrideTexture=state.previous;
     continue;
    }
    Texture current;
    if(!graphic.CustomTextureOverride.TryGetValue(state.source,out current)||current!=state.replacement)continue;
    if(state.had)graphic.CustomTextureOverride[state.source]=state.previous;
    else graphic.CustomTextureOverride.Remove(state.source);
   }
  }
  graphics.Remove(graphic);
 }
 void Clear(){
  foreach(var item in skeletons){
   if(item.Key==null)continue;
   foreach(var state in item.Value){
    Material current;
    if(!item.Key.CustomMaterialOverride.TryGetValue(state.source,out current)||current!=state.replacement)continue;
    if(state.had)item.Key.CustomMaterialOverride[state.source]=state.previous;
    else item.Key.CustomMaterialOverride.Remove(state.source);
   }
  }
  skeletons.Clear();
  foreach(var item in renderers)if(item.Key!=null)item.Key.sharedMaterials=item.Value;
  renderers.Clear();
  foreach(var item in new List<KeyValuePair<SkeletonGraphic,GraphicBinding>>(graphics))UnbindGraphic(item.Key,item.Value);
  graphics.Clear();
  foreach(var m in created)if(m!=null)Destroy(m);created.Clear();
  foreach(var t in textures.Values)if(t!=null)Destroy(t);textures.Clear();
 }
 void OnDestroy(){if(instance==this)instance=null;if(sceneHooks!=null)sceneHooks.UnpatchSelf();Clear();}
}