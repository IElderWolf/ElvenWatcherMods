using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Spine.Unity;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[BepInPlugin("user.elvenwatcher.sceneoutfits","Elven Watcher Scene Outfits","1.3.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed partial class SceneOutfits : BaseUnityPlugin {
 const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 object plugin;
 static SceneOutfits instance;
 Harmony sceneHooks;
 FieldInfo galleryRenderer;
 FieldInfo shadesField,originalField;
 ConfigEntry<string> outfitSetting,hairSetting;
 ConfigEntry<bool> outfitsInScenes;
 bool lookRefreshQueued;
 MethodInfo findHair;
 string root,look;
 float nextScan;
 int sceneHandle=-1;
 readonly Dictionary<string,short[]> palettes=new Dictionary<string,short[]>();
 readonly Dictionary<string,short[]> armorPalettes=new Dictionary<string,short[]>();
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
  public bool canvasTextureApplied;
  public readonly List<GraphicState> states=new List<GraphicState>();
  public readonly Dictionary<Texture,Texture> pages=new Dictionary<Texture,Texture>();
 }
 readonly Dictionary<SkeletonGraphic,GraphicBinding> graphics=new Dictionary<SkeletonGraphic,GraphicBinding>();
 void Awake(){
  try{
   root=Path.Combine(Path.GetDirectoryName(Info.Location),"assets");
   Type t=Type.GetType("HeroineOutfits.Plugin, HeroineOutfits",true);
   plugin=t.GetField("Instance",Flags).GetValue(null);
   if(plugin==null)throw new Exception("HeroineOutfits is not ready");
   outfitSetting=(ConfigEntry<string>)t.GetField("_outfit",Flags).GetValue(plugin);
   hairSetting=(ConfigEntry<string>)t.GetField("_hair",Flags).GetValue(plugin);
   Type h=t.Assembly.GetType("HeroineOutfits.HairColour",true);
   findHair=h.GetMethod("Find",Flags);shadesField=h.GetField("Shades",Flags);originalField=h.GetField("Original",Flags);
   outfitsInScenes=Config.Bind("General","OutfitsInScenes",false,"Show the chosen outfit in scenes and the CG gallery. Hair colour and the title picture do not depend on it.");
   ReadPalettes(Path.Combine(root,"clothlut.bin"),palettes);
   string armorPath=Path.Combine(root,"armorlut.bin");
   if(File.Exists(armorPath))ReadPalettes(armorPath,armorPalettes);
   string fabricPath=Path.Combine(root,"fabriclut.bin");
   if(File.Exists(fabricPath))ReadPalettes(fabricPath,fabricPalettes);
   string galleryPath=Path.Combine(root,"gallerylut.bin");
   if(File.Exists(galleryPath))ReadPalettes(galleryPath,galleryPalettes);
   instance=this;
   InstallSceneHooks();
   outfitSetting.SettingChanged+=OnLookChanged;
   hairSetting.SettingChanged+=OnLookChanged;
   outfitsInScenes.SettingChanged+=OnLookChanged;
  }catch(Exception e){plugin=null;Logger.LogError(e);}
 }
 Texture2D Load(string path){
  var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
  if(!t.LoadImage(File.ReadAllBytes(path))){Destroy(t);throw new Exception("Invalid image: "+path);}
  t.hideFlags=HideFlags.HideAndDontSave;return t;
 }
 static byte Clamp(int x){return (byte)Math.Max(0,Math.Min(255,x));}
 // With outfits in scenes switched off only the title picture wears one; the rest keeps its own clothes and gets the hair colour.
 Texture2D Dressed(Texture source,string outfit,string hair){
  if(source==null)return null;
  if(!outfitsInScenes.Value&&source.name!="Cover"&&source.name!="Cover_2")outfit="";
  return outfit.Length==0&&hair.Length==0?null:Replacement(source,outfit,hair);
 }
 Texture2D Replacement(Texture source,string outfit,string hair){
  if(source==null)return null;
  string name=source.name;
  if(String.IsNullOrEmpty(name)||Path.GetFileName(name)!=name)return null;
  string maskPath=Path.Combine(root,"masks",name+".png");
  if(!File.Exists(maskPath))return null;
  Texture2D cached;if(textures.TryGetValue(name,out cached)){lastUse[name]=Time.realtimeSinceStartup;return cached;}
  string imagePath=Path.Combine(root,"originals",name+".png");if(!File.Exists(imagePath))return null;
  DropUnused();
  Texture2D image=null;
  try{
   string detailPath=Path.Combine(root,"fabric-masks",name+".png");
   if(!File.Exists(detailPath))detailPath=null;
   Spans spans=ReadSpans(Path.Combine(root,"spans",name+".bin"),maskPath,detailPath);
   if(spans==null)spans=SpansFromMasks(maskPath,detailPath);
   if(spans.width!=source.width||spans.height!=source.height)return null;
   image=Load(imagePath);
   if(image.width!=spans.width||image.height!=spans.height)return null;
   Color32[] p=image.GetPixels32();
   object colour=findHair.Invoke(null,new object[]{hair});
   Color32[] to=colour==null?null:(Color32[])shadesField.GetValue(colour);
   Color32[] from=(Color32[])originalField.GetValue(null);
   short[] lut,armor,plate,fabric;
   palettes.TryGetValue(outfit,out lut);
   armorPalettes.TryGetValue(outfit,out armor);
   armorPalettes.TryGetValue(outfit+"/plate",out plate);
   fabricPalettes.TryGetValue(outfit,out fabric);
   if(name=="HCG_08"||name=="HCG_08_2"){lut=null;armor=null;fabric=null;} // clothing stays as drawn
   PaintSpans(p,spans,from,to,lut,armor,plate,fabric);
   image.SetPixels32(p);image.filterMode=source.filterMode;image.wrapMode=source.wrapMode;
   image.name="SceneOutfit_"+name;image.Apply(false,true);
   textures[name]=image;lastUse[name]=Time.realtimeSinceStartup;Logger.LogInfo("Scene atlas updated: "+name);
   var result=image;image=null;return result;
  }finally{if(image!=null)Destroy(image);}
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
  PatchStart(AccessTools.Method(typeof(SkeletonGraphic),"UpdateMeshSingleCanvasRenderer"),"AfterSingleCanvasMesh",true);
  PatchStart(AccessTools.Method(typeof(SkeletonGraphic),"UpdateMeshMultipleCanvasRenderers"),"AfterMultipleCanvasMeshes",true);
  InstallGalleryHook();
 }
 static Texture TextureForSubmesh(GraphicBinding binding,Material material){
  Texture replacement;
  return material!=null&&material.mainTexture!=null&&binding.pages.TryGetValue(material.mainTexture,out replacement)?replacement:null;
 }
 static void AfterSingleCanvasMesh(SkeletonGraphic __instance,SkeletonRendererInstruction __0){
  var current=instance;
  GraphicBinding binding;
  if(current==null||__instance==null||__0==null||!current.graphics.TryGetValue(__instance,out binding))return;
  var meshes=__0.submeshInstructions;
  if(meshes.Count==0)return;
  Texture replacement=TextureForSubmesh(binding,meshes.Items[0].material);
  if(replacement!=null)current.ApplyCanvasTexture(__instance.canvasRenderer,replacement,binding);
 }
 static void AfterMultipleCanvasMeshes(SkeletonGraphic __instance,SkeletonRendererInstruction __0){
  var current=instance;
  GraphicBinding binding;
  if(current==null||__instance==null||__0==null||!current.graphics.TryGetValue(__instance,out binding))return;
  var meshes=__0.submeshInstructions;
  var canvases=__instance.canvasRenderers;
  if(canvases==null)return;
  int count=Math.Min(meshes.Count,canvases.Count);
  for(int i=0;i<count;i++){
   Texture replacement=TextureForSubmesh(binding,meshes.Items[i].material);
   if(replacement!=null&&canvases[i]!=null)current.ApplyCanvasTexture(canvases[i],replacement,binding);
  }
 }
 void ApplyCanvasTexture(CanvasRenderer canvas,Texture replacement,GraphicBinding binding){
  canvas.SetTexture(replacement);
  if(binding.canvasTextureApplied)return;
  binding.canvasTextureApplied=true;
  Logger.LogInfo("CG canvas texture applied: "+binding.asset.name+"; "+replacement.name);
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
  outfit=outfitSetting.Value??"";
  hair=hairSetting.Value??"";
  string key=outfit+"\n"+hair+(outfitsInScenes.Value?"\n+":"");
  if(sceneHandle!=current||look!=key){Clear();sceneHandle=current;look=key;}
  return outfit.Length!=0||hair.Length!=0;
 }
 void OnLookChanged(object sender,EventArgs args){
  if(lookRefreshQueued||plugin==null||!gameObject.activeInHierarchy)return;
  lookRefreshQueued=true;
  // Refresh after the wardrobe has committed both settings. The optimization
  // plugin may disable Update on this component, so do not depend on polling.
  StartCoroutine(RefreshOnNextFrame());
 }
 IEnumerator RefreshOnNextFrame(){
  yield return null;
  lookRefreshQueued=false;
  RefreshActiveScenes();
 }
 void Update(){
  if(plugin==null||Time.realtimeSinceStartup<nextScan)return;
  nextScan=Time.realtimeSinceStartup+0.25f;
  RefreshActiveScenes();
 }
 void RefreshActiveScenes(){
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
     Texture replacement=Dressed(old[i].mainTexture,outfit,hair);if(replacement==null)continue;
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
   Texture replacement=Dressed(basis.mainTexture,outfit,hair);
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
   Texture replacement=Dressed(source,outfit,hair);
   if(replacement!=null)binding.pages[source]=replacement;
   if(!graphic.allowMultipleCanvasRenderers){
    if(replacement!=null&&binding.states.Count==0){
     binding.states.Add(new GraphicState{single=true,previous=graphic.OverrideTexture,replacement=replacement});
     graphic.OverrideTexture=replacement;
    }
    continue;
   }
   if(replacement==null)continue;
   Texture previous;
   bool had=graphic.CustomTextureOverride.TryGetValue(source,out previous);
   binding.states.Add(new GraphicState{source=source,previous=previous,had=had,replacement=replacement});
   graphic.CustomTextureOverride[source]=replacement;
  }
  graphics.Add(graphic,binding);
  if(binding.states.Count>0){
   graphic.SetVerticesDirty();
   Logger.LogInfo("CG graphic applied: "+asset.name+"; outfit="+outfit+"; hair="+hair+" ("+binding.states.Count+" atlas pages)");
  }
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
  if(graphic!=null&&binding.states.Count>0)graphic.SetVerticesDirty();
  graphics.Remove(graphic);
 }
 void Clear(){
  ClearGallery();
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
  foreach(var t in textures.Values)if(t!=null)Destroy(t);textures.Clear();lastUse.Clear();
 }
 void OnDestroy(){
  if(outfitSetting!=null)outfitSetting.SettingChanged-=OnLookChanged;
  if(hairSetting!=null)hairSetting.SettingChanged-=OnLookChanged;
  if(outfitsInScenes!=null)outfitsInScenes.SettingChanged-=OnLookChanged;
  if(instance==this)instance=null;
  if(sceneHooks!=null)sceneHooks.UnpatchSelf();
  Clear();
 }
}

public sealed partial class SceneOutfits {
 readonly Dictionary<string,short[]> fabricPalettes=new Dictionary<string,short[]>();
 readonly Dictionary<string,short[]> galleryPalettes=new Dictionary<string,short[]>();
 readonly Dictionary<Image,Sprite> gallerySwaps=new Dictionary<Image,Sprite>();
 readonly Dictionary<Sprite,Sprite> galleryPainted=new Dictionary<Sprite,Sprite>();
 MethodInfo collectGalleryImages;
 FieldInfo galleryImages,galleryStreamer;
 float nextGalleryRefresh;

 static void ReadPalettes(string path,Dictionary<string,short[]> destination){
  using(var reader=new BinaryReader(File.OpenRead(path),Encoding.UTF8)){
   int count=reader.ReadInt32();
   for(int i=0;i<count;i++){
    string name=Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    var table=new short[4096*3];
    for(int j=0;j<table.Length;j++)table[j]=reader.ReadInt16();
    destination[name]=table;
   }
  }
 }
 static Color32 PaintCloth(Color32 color,short[] palette,int mask,bool smooth){
  int r=smooth?Math.Max(0,Math.Min(240,color.r-7)):color.r;
  int g=smooth?Math.Max(0,Math.Min(240,color.g-7)):color.g;
  int b=smooth?Math.Max(0,Math.Min(240,color.b-7)):color.b;
  int index=(((r>>4)<<8)|((g>>4)<<4)|(b>>4))*3;
  int opacity=color.a*mask;
  int dr=palette[index],dg=palette[index+1],db=palette[index+2];
  if(smooth){
   dr=PaletteDelta(palette,index,r,g,b);
   dg=PaletteDelta(palette,index+1,r,g,b);
   db=PaletteDelta(palette,index+2,r,g,b);
  }
  color.r=Clamp(color.r+dr*opacity/65025);
  color.g=Clamp(color.g+dg*opacity/65025);
  color.b=Clamp(color.b+db*opacity/65025);
  return color;
 }
 static int PaletteDelta(short[] palette,int index,int r,int g,int b){
  int rs=r<240?768:0,gs=g<240?48:0,bs=b<240?3:0;
  int x=r&15,y=g&15,z=b&15;
  int a=(palette[index]*(16-z)+palette[index+bs]*z)*(16-y);
  int c=(palette[index+gs]*(16-z)+palette[index+gs+bs]*z)*y;
  int d=(palette[index+rs]*(16-z)+palette[index+rs+bs]*z)*(16-y);
  int e=(palette[index+rs+gs]*(16-z)+palette[index+rs+gs+bs]*z)*y;
  return ((a+c)*(16-x)+(d+e)*x)/4096;
 }
 void InstallGalleryHook(){
  Type archive=AccessTools.TypeByName("UI.NekokoUI.MemoryArchive.MemoryArchivePanelControllerSub");
  Type panel=AccessTools.TypeByName("UI.NekokoUI.MemoryArchive.MemoryArchivePanelHandleCmpt");
  if(archive==null||panel==null)return;
  galleryImages=AccessTools.Field(panel,"streamerOriginalSprites");
  galleryStreamer=AccessTools.Field(panel,"appliedStreamerMode");
  collectGalleryImages=AccessTools.Method(archive,"CollectCgImages");
  if(galleryImages!=null&&galleryStreamer!=null&&collectGalleryImages!=null)
   PatchStart(AccessTools.Method(archive,"RefreshStreamerMode"),"AfterGalleryRefresh",true);
 }
 static void AfterGalleryRefresh(Component __0){
  var current=instance;
  if(current==null||current.plugin==null||__0==null||!__0.gameObject.activeInHierarchy)return;
  float now=Time.realtimeSinceStartup;
  if(now<current.nextGalleryRefresh)return;
  current.nextGalleryRefresh=now+.3f;
  try{current.RefreshGallery(__0);}
  catch(Exception error){current.Logger.LogWarning(error);current.nextGalleryRefresh=now+5f;}
 }
 void RefreshGallery(Component panel){
  string outfit,hair;
  RefreshLook(out outfit,out hair);
  short[] leather,green;
  if(!outfitsInScenes.Value||(bool)galleryStreamer.GetValue(panel)||!galleryPalettes.TryGetValue(outfit+"/leather",out leather)
     ||!galleryPalettes.TryGetValue(outfit+"/green",out green))return;
  var images=galleryImages.GetValue(panel) as IDictionary;
  if(images==null){
   collectGalleryImages.Invoke(null,new object[]{panel});
   images=galleryImages.GetValue(panel) as IDictionary;
  }
  if(images==null)return;
  foreach(DictionaryEntry entry in images){
   var image=entry.Key as Image;
   if(image==null||!image.gameObject.activeInHierarchy)continue;
   object data=entry.Value;
   var original=data.GetType().GetField("Item2").GetValue(data) as Sprite;
   if(original==null||image.sprite!=original)continue;
   Sprite painted;
   if(!galleryPainted.TryGetValue(original,out painted)){
    painted=PaintGallerySprite(original,leather,green);
    galleryPainted.Add(original,painted);
   }
   if(painted==null)continue;
   image.sprite=painted;
   gallerySwaps[image]=original;
  }
 }
 Sprite PaintGallerySprite(Sprite original,short[] leather,short[] green){
  string name=original.name;
  if(String.IsNullOrEmpty(name)||Path.GetFileName(name)!=name||name=="BOSS2_BHCG8")return null;
  string sourcePath=Path.Combine(root,"gallery-originals",name+".png");
  string maskPath=Path.Combine(root,"gallery-masks",name+".png");
  if(!File.Exists(sourcePath)||!File.Exists(maskPath))return null;
  Texture2D source=null,mask=null;
  try{
   source=Load(sourcePath);
   mask=Load(maskPath);
   Rect rect=original.rect;
   if(source.width!=mask.width||source.height!=mask.height||
      source.width!=Mathf.RoundToInt(rect.width)||source.height!=Mathf.RoundToInt(rect.height))return null;
   Color32[] colors=source.GetPixels32(),weights=mask.GetPixels32();
   for(int i=0;i<colors.Length;i++){
    Color32 color=colors[i],weight=weights[i];
    if(weight.g==0)continue;
    int index=((54*color.r+183*color.g+19*color.b)>>8)*3;
    int opacity=color.a*weight.g/255;
    int tint=weight.b;
    color.r=Clamp(color.r+(leather[index]*(255-tint)+green[index]*tint)*opacity/65025);
    color.g=Clamp(color.g+(leather[index+1]*(255-tint)+green[index+1]*tint)*opacity/65025);
    color.b=Clamp(color.b+(leather[index+2]*(255-tint)+green[index+2]*tint)*opacity/65025);
    colors[i]=color;
   }
   source.SetPixels32(colors);
   source.filterMode=original.texture.filterMode;
   source.wrapMode=TextureWrapMode.Clamp;
   source.Apply(false,true);
   Vector2 pivot=new Vector2(original.pivot.x/rect.width,original.pivot.y/rect.height);
   var result=Sprite.Create(source,new Rect(0,0,rect.width,rect.height),pivot,
    original.pixelsPerUnit,0,SpriteMeshType.FullRect,original.border);
   result.name="SceneOutfit_"+name;
   result.hideFlags=HideFlags.HideAndDontSave;
   source=null;
   Logger.LogInfo("Gallery outfit applied: "+name);
   return result;
  }finally{if(source!=null)Destroy(source);if(mask!=null)Destroy(mask);}
 }
 void ClearGallery(){
  foreach(var swap in gallerySwaps){
   Sprite painted;
   if(swap.Key!=null&&galleryPainted.TryGetValue(swap.Value,out painted)&&swap.Key.sprite==painted)
    swap.Key.sprite=swap.Value;
  }
  gallerySwaps.Clear();
  foreach(var sprite in galleryPainted.Values){
   if(sprite==null)continue;
   Destroy(sprite.texture);
   Destroy(sprite);
  }
  galleryPainted.Clear();
 }
}

// Painting only what the masks cover, and letting go of the scenes that are over.
public sealed partial class SceneOutfits {
 const int KeepUnused=4;
 const float KeepSeconds=5f;
 readonly Dictionary<string,float> lastUse=new Dictionary<string,float>();

 // The covered pixels of both masks, in the order of GetPixels32. hair, cloth and armor are the channels of masks/, detail is fabric-masks/.
 sealed class Spans {
  public int width,height;
  public int[] starts,lengths;
  public byte[] hair,cloth,armor,detail;
 }
 static void PaintSpans(Color32[] p,Spans s,Color32[] from,Color32[] to,short[] lut,short[] armor,short[] plate,short[] fabric){
  int k=0;
  for(int run=0;run<s.starts.Length;run++){
   int end=s.starts[run]+s.lengths[run];
   for(int i=s.starts[run];i<end;i++,k++){
    Color32 c=p[i];int shade=s.hair[k],alpha=c.a;
    if(alpha==0)continue;
    if(shade>=1&&shade<=5){
     if(to==null)continue;
     Color32 a=from[shade-1],b=to[shade-1];
     c.r=Clamp(c.r+(b.r-a.r)*alpha/255);c.g=Clamp(c.g+(b.g-a.g)*alpha/255);c.b=Clamp(c.b+(b.b-a.b)*alpha/255);
    }else{
     Color32 unpainted=c;
     if(lut!=null&&s.cloth[k]!=0)c=PaintCloth(c,lut,s.cloth[k],true);
     else if(fabric!=null&&s.detail[k]!=0)c=PaintCloth(c,fabric,s.detail[k],true);
     if(armor!=null&&s.armor[k]!=0){
      short[] material=(s.armor[k]&128)!=0&&plate!=null?plate:armor;
      Color32 painted=PaintCloth(unpainted,material,255,true);
      int magnitude=s.armor[k]&127;
      int blend=(magnitude<<1)|(magnitude>>6);
      c.r=Clamp((c.r*(255-blend)+painted.r*blend+127)/255);
      c.g=Clamp((c.g*(255-blend)+painted.g*blend+127)/255);
      c.b=Clamp((c.b*(255-blend)+painted.b*blend+127)/255);
     }
    }
    p[i]=c;
   }
  }
 }
 // assets/spans is made from the masks by tools/scene_spans.py. Each file remembers the masks it was made of: after they are
 // changed it is passed over and the masks themselves are read, as before, only slower.
 Spans ReadSpans(string path,string maskPath,string detailPath){
  try{
   if(!File.Exists(path))return null;
   using(var reader=new BinaryReader(new MemoryStream(File.ReadAllBytes(path)),Encoding.UTF8)){
    if(Encoding.ASCII.GetString(reader.ReadBytes(4))!="EWS1")return null;
    var s=new Spans{width=reader.ReadInt32(),height=reader.ReadInt32()};
    int maskLength=reader.ReadInt32();uint maskSum=reader.ReadUInt32();
    int detailLength=reader.ReadInt32();uint detailSum=reader.ReadUInt32();
    if(!SameFile(maskPath,maskLength,maskSum)||!SameFile(detailPath,detailLength,detailSum)){
     Logger.LogInfo("Masks are newer than spans: "+Path.GetFileName(path));return null;
    }
    int runs=reader.ReadInt32(),pixels=reader.ReadInt32(),area=s.width*s.height;
    if(runs<0||runs>area||pixels<0||pixels>area)return null;
    var data=new byte[runs*8+pixels*4];
    using(var unpacked=new DeflateStream(reader.BaseStream,CompressionMode.Decompress))
     for(int at=0;at<data.Length;){int n=unpacked.Read(data,at,data.Length-at);if(n<=0)return null;at+=n;}
    s.starts=new int[runs];s.lengths=new int[runs];
    Buffer.BlockCopy(data,0,s.starts,0,runs*4);Buffer.BlockCopy(data,runs*4,s.lengths,0,runs*4);
    int total=0,last=0;
    for(int i=0;i<runs;i++){
     int start=s.starts[i],length=s.lengths[i];
     if(start<last||length<=0||length>area-start)return null;
     last=start+length;total+=length;
    }
    if(total!=pixels)return null;
    s.hair=Part(data,runs*8,pixels);s.cloth=Part(data,runs*8+pixels,pixels);
    s.armor=Part(data,runs*8+pixels*2,pixels);s.detail=Part(data,runs*8+pixels*3,pixels);
    return s;
   }
  }catch(Exception e){Logger.LogWarning("Spans not read, masks are used: "+Path.GetFileName(path)+": "+e.Message);return null;}
 }
 static byte[] Part(byte[] data,int at,int count){var part=new byte[count];Buffer.BlockCopy(data,at,part,0,count);return part;}
 static uint[] sums;
 // length 0 stands for "there is no such file"
 static bool SameFile(string path,int length,uint sum){
  if(path==null||length==0)return path==null&&length==0;
  byte[] data=File.ReadAllBytes(path);
  if(data.Length!=length)return false;
  if(sums==null){
   var table=new uint[256];
   for(uint i=0;i<256;i++){uint c=i;for(int j=0;j<8;j++)c=(c&1)!=0?0xEDB88320u^(c>>1):c>>1;table[i]=c;}
   sums=table;
  }
  uint crc=0xFFFFFFFFu;
  for(int i=0;i<data.Length;i++)crc=sums[(crc^data[i])&255]^(crc>>8);
  return (crc^0xFFFFFFFFu)==sum;
 }
 Spans SpansFromMasks(string maskPath,string detailPath){
  Texture2D mask=null,details=null;
  try{
   mask=Load(maskPath);
   var s=new Spans{width=mask.width,height=mask.height};
   Color32[] m=mask.GetPixels32(),d=null;
   if(detailPath!=null){
    details=Load(detailPath);
    if(details.width==mask.width&&details.height==mask.height)d=details.GetPixels32();
   }
   var starts=new List<int>();var lengths=new List<int>();int pixels=0;
   for(int i=0;i<m.Length;){
    if(!Covered(m[i],d,i)){i++;continue;}
    int start=i;while(i<m.Length&&Covered(m[i],d,i))i++;
    starts.Add(start);lengths.Add(i-start);pixels+=i-start;
   }
   s.starts=starts.ToArray();s.lengths=lengths.ToArray();
   s.hair=new byte[pixels];s.cloth=new byte[pixels];s.armor=new byte[pixels];s.detail=new byte[pixels];
   int k=0;
   for(int run=0;run<s.starts.Length;run++)
    for(int i=s.starts[run],end=i+s.lengths[run];i<end;i++,k++){s.hair[k]=m[i].r;s.cloth[k]=m[i].g;s.armor[k]=m[i].b;if(d!=null)s.detail[k]=d[i].r;}
   return s;
  }finally{if(mask!=null)Destroy(mask);if(details!=null)Destroy(details);}
 }
 static bool Covered(Color32 mask,Color32[] details,int i){
  return (mask.r>=1&&mask.r<=5)||mask.g!=0||mask.b!=0||(details!=null&&details[i].r!=0);
 }

 // Called before another scene is painted. A picture goes only when nothing that still exists shows it, some seconds have passed
 // and it is not among the last few, so that going back and forth between scenes stays quick.
 void DropUnused(){
  try{
   if(textures.Count<=KeepUnused)return;
   var used=new HashSet<Texture>();
   List<SkeletonRenderer> goneSkeletons=null;List<SkeletonGraphic> goneGraphics=null;List<Renderer> goneRenderers=null;
   foreach(var item in skeletons){
    if(item.Key==null){if(goneSkeletons==null)goneSkeletons=new List<SkeletonRenderer>();goneSkeletons.Add(item.Key);continue;}
    foreach(var state in item.Value){Use(used,state.replacement);Use(used,state.previous);}
   }
   foreach(var item in graphics){
    if(item.Key==null){if(goneGraphics==null)goneGraphics=new List<SkeletonGraphic>();goneGraphics.Add(item.Key);continue;}
    foreach(var page in item.Value.pages.Values)used.Add(page);
    foreach(var state in item.Value.states){used.Add(state.replacement);if(state.previous!=null)used.Add(state.previous);}
   }
   foreach(var item in renderers){
    if(item.Key==null){if(goneRenderers==null)goneRenderers=new List<Renderer>();goneRenderers.Add(item.Key);continue;}
    foreach(var material in item.Key.sharedMaterials)Use(used,material);
   }
   if(goneSkeletons!=null)foreach(var key in goneSkeletons){
    foreach(var state in skeletons[key]){created.Remove(state.replacement);if(state.replacement!=null)Destroy(state.replacement);}
    skeletons.Remove(key);
   }
   if(goneGraphics!=null)foreach(var key in goneGraphics)graphics.Remove(key);
   if(goneRenderers!=null)foreach(var key in goneRenderers)renderers.Remove(key);
   var unused=new List<string>();
   foreach(var item in textures)if(item.Value==null||!used.Contains(item.Value))unused.Add(item.Key);
   if(unused.Count<=KeepUnused)return;
   unused.Sort((a,b)=>LastUse(b).CompareTo(LastUse(a)));
   float now=Time.realtimeSinceStartup;
   for(int i=KeepUnused;i<unused.Count;i++){
    if(now-LastUse(unused[i])<KeepSeconds)continue;
    Texture2D texture=textures[unused[i]];
    textures.Remove(unused[i]);lastUse.Remove(unused[i]);
    if(texture!=null)Destroy(texture);
    Logger.LogInfo("Scene atlas released: "+unused[i]);
   }
  }catch(Exception e){Logger.LogWarning("Scene atlases are kept: "+e.Message);}
 }
 float LastUse(string name){float at;return lastUse.TryGetValue(name,out at)?at:0f;}
 static void Use(HashSet<Texture> used,Material material){
  if(material==null||!material.HasProperty("_MainTex"))return;
  Texture texture=material.mainTexture;
  if(texture!=null)used.Add(texture);
 }
}
