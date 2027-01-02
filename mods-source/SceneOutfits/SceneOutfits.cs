using System;
using System.Collections;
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
using UnityEngine.UI;

[BepInPlugin("user.elvenwatcher.sceneoutfits","Elven Watcher Scene Outfits","1.2.8")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed partial class SceneOutfits : BaseUnityPlugin {
 const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
 object plugin;
 static SceneOutfits instance;
 Harmony sceneHooks;
 FieldInfo galleryRenderer;
 FieldInfo shadesField,originalField;
 ConfigEntry<string> outfitSetting,hairSetting;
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
  Texture2D image=null,mask=null,details=null;
  try{
   image=Load(imagePath);mask=Load(maskPath);
   if(image.width!=mask.width||image.height!=mask.height||image.width!=source.width||image.height!=source.height)return null;
   Color32[] p=image.GetPixels32(),m=mask.GetPixels32();
   object colour=findHair.Invoke(null,new object[]{hair});
   Color32[] to=colour==null?null:(Color32[])shadesField.GetValue(colour);
   Color32[] from=(Color32[])originalField.GetValue(null);
   short[] lut;palettes.TryGetValue(outfit,out lut);
   short[] armor,plate;
   armorPalettes.TryGetValue(outfit,out armor);
   armorPalettes.TryGetValue(outfit+"/plate",out plate);
   short[] fabric;
   Color32[] detailMask=null;
   bool updatedPalette=fabricPalettes.TryGetValue(outfit,out fabric);
   bool preserveClothing=name=="HCG_08"||name=="HCG_08_2";
   if(preserveClothing){lut=null;armor=null;}
   if(updatedPalette&&!preserveClothing){
    string detailPath=Path.Combine(root,"fabric-masks",name+".png");
    if(File.Exists(detailPath)){
     details=Load(detailPath);
     if(details.width==image.width&&details.height==image.height)detailMask=details.GetPixels32();
    }
   }
   for(int i=0;i<p.Length;i++){
    Color32 c=p[i];int shade=m[i].r,alpha=c.a;
    if(alpha==0)continue;
    if(shade>=1&&shade<=5){
     if(to==null)continue;
     Color32 a=from[shade-1],b=to[shade-1];
     c.r=Clamp(c.r+(b.r-a.r)*alpha/255);c.g=Clamp(c.g+(b.g-a.g)*alpha/255);c.b=Clamp(c.b+(b.b-a.b)*alpha/255);
    }else{
     Color32 unpainted=c;
     if(lut!=null&&m[i].g!=0)c=PaintCloth(c,lut,m[i].g,true);
     else if(detailMask!=null&&detailMask[i].r!=0)c=PaintCloth(c,fabric,detailMask[i].r,true);
     if(armor!=null&&m[i].b!=0){
      short[] material=(m[i].b&128)!=0&&plate!=null?plate:armor;
      Color32 painted=PaintCloth(unpainted,material,255,true);
      int magnitude=m[i].b&127;
      int blend=(magnitude<<1)|(magnitude>>6);
      c.r=Clamp((c.r*(255-blend)+painted.r*blend+127)/255);
      c.g=Clamp((c.g*(255-blend)+painted.g*blend+127)/255);
      c.b=Clamp((c.b*(255-blend)+painted.b*blend+127)/255);
     }
    }
    p[i]=c;
   }
   image.SetPixels32(p);image.filterMode=source.filterMode;image.wrapMode=source.wrapMode;
   image.name="SceneOutfit_"+name;image.Apply(false,true);
   textures[name]=image;Logger.LogInfo("Scene atlas updated: "+name);
   var result=image;image=null;return result;
  }finally{if(image!=null)Destroy(image);if(mask!=null)Destroy(mask);if(details!=null)Destroy(details);}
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
  string key=outfit+"\n"+hair;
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
  foreach(var t in textures.Values)if(t!=null)Destroy(t);textures.Clear();
 }
 void OnDestroy(){
  if(outfitSetting!=null)outfitSetting.SettingChanged-=OnLookChanged;
  if(hairSetting!=null)hairSetting.SettingChanged-=OnLookChanged;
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
  if((bool)galleryStreamer.GetValue(panel)||!galleryPalettes.TryGetValue(outfit+"/leather",out leather)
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
