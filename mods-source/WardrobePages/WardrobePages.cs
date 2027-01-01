using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

[BepInPlugin("user.elvenwatcher.wardrobepages","Wardrobe Pages","1.0.0")]
[BepInDependency("user.elvenwatcher.heroineoutfits")]
public sealed class WardrobePages : BaseUnityPlugin {
 const BindingFlags F=BindingFlags.Static|BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
 static List<string> looks;
 static ConfigEntry<string> outfit,hair;
 static MethodInfo preview,wear,dye;
 static string[] colors;
 static Color32[][] shades;
 static int page;
 static string last;
 static GUIStyle caption,small;
 static GUISkin skin;
 static WardrobePages self;
 static bool failed;
 Harmony patch;
 static int Pages(int count){return Math.Max(1,(count+9)/10);}
 static int Locate(int index){return Math.Max(0,index)/10;}
 static string Wrap(string name){return name.Length>10?name.Replace(" ","\n"):name;}
 void Awake(){
  self=this;
  try{
   Type t=Type.GetType("HeroineOutfits.Plugin, HeroineOutfits",true);
   object plugin=t.GetField("Instance",F).GetValue(null);
   outfit=(ConfigEntry<string>)t.GetField("_outfit",F).GetValue(plugin);
   hair=(ConfigEntry<string>)t.GetField("_hair",F).GetValue(plugin);
   looks=(List<string>)t.GetMethod("Names",F).Invoke(null,new[]{t.GetField("_root",F).GetValue(plugin)});
   looks.Insert(0,"");
   preview=t.GetMethod("Preview",F);wear=t.GetMethod("Wear",F);dye=t.GetMethod("WearHair",F);
   Type c=t.Assembly.GetType("HeroineOutfits.HairColour",true);
   Array all=(Array)c.GetField("All",F).GetValue(null);
   colors=new string[all.Length+1];shades=new Color32[colors.Length][];
   colors[0]="";shades[0]=(Color32[])c.GetField("Original",F).GetValue(null);
   for(int i=1;i<colors.Length;i++){
    colors[i]=(string)c.GetField("Name",F).GetValue(all.GetValue(i-1));
    shades[i]=(Color32[])c.GetField("Shades",F).GetValue(all.GetValue(i-1));
   }
   if(preview==null||wear==null||dye==null)throw new MissingMethodException();
   patch=new Harmony("user.elvenwatcher.wardrobepages");
   patch.Patch(t.GetMethod("Picker",F),prefix:new HarmonyMethod(typeof(WardrobePages).GetMethod("Draw",F)));
   Logger.LogInfo("Wardrobe ready "+looks.Count+" / "+colors.Length);
  }catch(Exception e){Logger.LogError(e);}
 }
 static bool Draw(object __instance){
  if(failed)return true;
  Color old=GUI.color,bg=GUI.backgroundColor;
  try{
   if(last!=outfit.Value){last=outfit.Value;page=Locate(looks.IndexOf(last));}
   int pages=Pages(looks.Count);
   if(skin!=GUI.skin||caption==null){
    skin=GUI.skin;
    caption=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=11,wordWrap=true,clipping=TextClipping.Clip,padding=new RectOffset(0,0,0,0)};
    small=new GUIStyle(caption){fontSize=10};
   }
   Rect box=GUILayoutUtility.GetRect(540f,332f+34*((colors.Length+3)/4),GUILayout.Width(540f),GUILayout.Height(332f+34*((colors.Length+3)/4)));
   float x=box.x,y=box.y;
   if(GUI.Button(new Rect(x,y,105,28),"Назад"))page=(page+pages-1)%pages;
   if(GUI.Button(new Rect(x+435,y,105,28),"Далее"))page=(page+1)%pages;
   GUI.Label(new Rect(x+105,y,330,28),"Наряды   "+(page+1)+" / "+pages+"    ·    "+(last==""?"Обычный":last),caption);
   int frame=(int)(Time.unscaledTime*8)%8;
   string pick=null,paint=null;
   GUIStyle mark=GUI.skin.FindStyle("selected");
   for(int i=0;i<10&&page*10+i<looks.Count;i++){
    string name=looks[page*10+i];bool active=name==outfit.Value;
    float u=x+(i%5)*108,v=y+31+i/5*122;
    GUI.backgroundColor=active&&mark==null?new Color(1,.78f,.25f):bg;
    if(GUI.Button(new Rect(u,v,106,120),GUIContent.none,active&&mark!=null?mark:GUI.skin.button)&&!active)pick=name;
    GUI.backgroundColor=bg;
    Texture2D tex=(Texture2D)preview.Invoke(__instance,new object[]{name});
    if(tex!=null)GUI.DrawTextureWithTexCoords(new Rect(u+20,v+2,66,88),tex,new Rect(frame/8f,0,.125f,1));
    GUI.Label(new Rect(u+1,v+88,104,31),Wrap(name==""?"Обычный":name),caption);
   }
   GUI.Label(new Rect(x,y+275,540,22),"Цвет волос",caption);
   for(int j=0;j<colors.Length;j++){
    float u=x+j%4*135,v=y+298+j/4*34;bool active=hair.Value==colors[j];
    GUI.backgroundColor=active&&mark==null?new Color(1,.78f,.25f):bg;
    if(GUI.Button(new Rect(u,v,133,32),GUIContent.none,active&&mark!=null?mark:GUI.skin.button)&&!active)paint=colors[j];
    GUI.backgroundColor=bg;
    for(int k=0;k<5;k++){GUI.color=shades[j][k];GUI.DrawTexture(new Rect(u+5+k*4,v+7,4,18),Texture2D.whiteTexture);}
    GUI.color=old;
    GUI.Label(new Rect(u+26,v+1,105,30),Wrap(j==0?"Обычные":colors[j]),small);
   }
   if(GUI.Button(new Rect(x,y+299+34*((colors.Length+3)/4),540,29),"Случайный образ")){
    if(looks.Count>1)outfit.Value=looks[(Math.Max(0,looks.IndexOf(outfit.Value))+UnityEngine.Random.Range(1,looks.Count))%looks.Count];
    paint=colors[UnityEngine.Random.Range(0,colors.Length)];
   }
   if(paint!=null)dye.Invoke(__instance,new object[]{paint});
   else if(pick!=null)wear.Invoke(__instance,new object[]{pick});
  }catch(ExitGUIException){throw;}catch(Exception e){failed=true;self.Logger.LogError(e);}
  finally{GUI.color=old;GUI.backgroundColor=bg;}
  return false;
 }
 void OnDestroy(){if(patch!=null)patch.UnpatchSelf();}
}
