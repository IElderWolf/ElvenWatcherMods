using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Collections.Generic;
using System.Collections;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Diagnostics;
using Microsoft.Win32;
using System.Text.RegularExpressions;

class Launcher : Form {
 const string Repo="IElderWolf/ElvenWatcherMods";
 const string Version="1.3";
 const string Asset="ElvenWatcherMods-Installer.zip";
 readonly TextBox game=new TextBox();
 readonly Button browse=new Button(), update=new Button(), play=new Button();
 readonly CheckBox auto=new CheckBox();
 readonly Label status=new Label();
 readonly ProgressMeter progress=new ProgressMeter();
 bool busy;
 readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ElvenWatcherLauncher");
 readonly Label installedVersion=new Label(), publishedVersion=new Label();
 readonly TextBox activity=new TextBox();
 readonly Button language=new Button();
 readonly LinkLabel releaseLink=new LinkLabel();
 readonly Dictionary<Control,string> words=new Dictionary<Control,string>();
 string published="—",statusText="";
 object[] statusParts=new object[0];

 readonly Color ink=Color.FromArgb(242,227,195), muted=Color.FromArgb(197,180,146);
 readonly Color surface=Color.FromArgb(40,34,32), field=Color.FromArgb(24,21,23);
 readonly Color moss=Color.FromArgb(232,190,110);
 static readonly Color background=Color.FromArgb(23,20,24);
 Launcher(){
  ReadLanguage();
  Text="Elven Watcher Launcher "+Version;
  Font=new Font("Segoe UI",10f);
  AutoScaleDimensions=new SizeF(96,96);
  AutoScaleMode=AutoScaleMode.Dpi;
  BackColor=background;ForeColor=ink;
  ClientSize=new Size(800,613);
  FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  SuspendLayout();
  var stripe=new Sigil{ForeColor=moss,Location=new Point(28,27),Size=new Size(32,47)};
  Controls.Add(stripe);
  var title=TextAt("Elven Watcher",75,16,505,49,27,ink,true);
  title.Font=new Font("Georgia",27,FontStyle.Bold);Controls.Add(title);
  Controls.Add(Words("Лаунчер модов",78,66,345,22,10,muted,false));
  releaseLink.SetBounds(594,64,178,23);releaseLink.TextAlign=ContentAlignment.MiddleRight;
  releaseLink.LinkColor=moss;releaseLink.ActiveLinkColor=ink;releaseLink.VisitedLinkColor=moss;
  releaseLink.LinkClicked+=delegate{Process.Start(new ProcessStartInfo("https://github.com/"+Repo+"/releases/latest"){UseShellExecute=true});};
  Controls.Add(Say(releaseLink,"Релизы на GitHub"));
  var engraving=new Engraving{ForeColor=Color.FromArgb(118,88,61),Location=new Point(509,24),Size=new Size(263,31)};
  Controls.Add(engraving);

  var setup=Card(28,104,744,90);
  setup.Controls.Add(Words("Папка игры",17,10,432,23,10,ink,true));
  setup.Controls.Add(Input(game,17,40,563));
  StyleButton(browse,"Обзор…",594,38,133,34,false);
  setup.Controls.Add(browse);
  Say(auto,"Обновлять при запуске");auto.Checked=true;
  auto.Location=new Point(492,9);auto.Size=new Size(232,28);
  setup.Controls.Add(auto);

  var download=Card(28,208,744,132);
  download.Controls.Add(Words("Обновление модов",17,10,430,28,13,ink,true));
  installedVersion.SetBounds(17,44,341,22);
  publishedVersion.SetBounds(372,44,355,22);
  foreach(Label version in new[]{installedVersion,publishedVersion}){
   version.ForeColor=muted;version.AutoEllipsis=true;download.Controls.Add(version);
  }
  status.SetBounds(17,73,710,24);status.ForeColor=ink;status.AutoEllipsis=true;
  ShowStatus("Готово к проверке.");
  download.Controls.Add(status);
  progress.SetBounds(17,107,710,8);
  progress.AccessibleName=T("Ход обновления");
  download.Controls.Add(progress);

  var journal=Card(28,354,744,170);
  journal.Controls.Add(Words("Журнал загрузки",17,9,430,26,12,ink,true));
  activity.SetBounds(17,43,710,111);
  activity.Font=new Font("Consolas",9.5f);activity.ReadOnly=true;activity.Multiline=true;activity.WordWrap=true;
  activity.BorderStyle=BorderStyle.None;activity.BackColor=field;activity.ForeColor=ink;
  activity.ScrollBars=ScrollBars.Vertical;activity.AccessibleName=T("Журнал загрузки");
  journal.Controls.Add(activity);

  StyleButton(update,"Проверить обновления",28,546,232,41,false);
  StyleButton(play,"Запустить игру",550,546,222,41,true);
  StyleButton(language,"Русский",345,546,120,41,false);
  language.Click+=delegate{SwitchLanguage();};
  Controls.Add(update);Controls.Add(language);Controls.Add(play);
  AcceptButton=update;
  try{
   var saved=Path.Combine(settings,"game-path.txt");
   if(File.Exists(saved))game.Text=File.ReadAllText(saved).Trim();
  }catch(IOException){}
  if(!Valid(game.Text))game.Text=FindGame()??"";
  ShowPublished();
  RefreshInstalled();
  game.TextChanged+=delegate{RefreshInstalled();};
  browse.Click+=delegate{
   using(var dialog=new FolderBrowserDialog()){
    if(Directory.Exists(game.Text))dialog.SelectedPath=game.Text;
    dialog.Description=T("Выберите папку Elven Watcher");
    if(dialog.ShowDialog(this)==DialogResult.OK)game.Text=dialog.SelectedPath;
   }
  };
  update.Click+=async delegate{await Check(true);};
  play.Click+=delegate{
   if(!Valid(game.Text)){MessageBox.Show(this,T("Укажите папку игры."));return;}
   SavePath();try{Process.Start(new ProcessStartInfo("steam://rungameid/2630420"){UseShellExecute=true});}
   catch(Exception e){MessageBox.Show(this,e.Message);}
  };
  Shown+=async delegate{if(auto.Checked&&Valid(game.Text))await Check();};
  FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy)e.Cancel=true;};
  Log(T("Готово к проверке обновлений."));
  Retranslate();
  ResumeLayout(false);
 }
 // The texts are written in Russian; with English chosen they are looked up in the table. The choice is kept in language.txt next to
 // the game path; before the first choice the language of the mods is taken, and English if there is none.
 static bool english=true;
 static string T(string text){string found;return english&&Table.TryGetValue(text,out found)?found:text;}
 void ReadLanguage(){
  try{
   string chosen=Path.Combine(settings,"language.txt");
   if(File.Exists(chosen)){english=File.ReadAllText(chosen).Trim()!="ru";return;}
   string path=Path.Combine(settings,"game-path.txt");
   if(!File.Exists(path))return;
   string mods=Path.Combine(File.ReadAllText(path).Trim(),"BepInEx","config","user.elvenwatcher.tweaks.cfg");
   if(File.Exists(mods))english=!Regex.IsMatch(File.ReadAllText(mods),@"^Language\s*=\s*Русский\s*$",RegexOptions.Multiline);
  }catch(Exception){}
 }
 void SwitchLanguage(){
  english=!english;
  try{Directory.CreateDirectory(settings);File.WriteAllText(Path.Combine(settings,"language.txt"),english?"en":"ru");}catch(Exception){}
  Retranslate();
 }
 void Retranslate(){
  foreach(var item in words)item.Key.Text=T(item.Value);
  language.Text=english?"Русский":"English";
  releaseLink.LinkArea=new LinkArea(0,releaseLink.Text.Length);
  ShowStatus(statusText,statusParts);ShowPublished();RefreshInstalled();
  game.AccessibleName=T("Папка игры");progress.AccessibleName=T("Ход обновления");activity.AccessibleName=T("Журнал загрузки");
 }
 Control Say(Control control,string text){words[control]=text;control.Text=T(text);return control;}
 Control Words(string text,int x,int y,int width,int height,float size,Color color,bool bold){
  return Say(TextAt("",x,y,width,height,size,color,bold),text);
 }
 // Names of packages come from the release in Russian.
 static string PackageName(string label){
  const string dot=" · ";
  int at=label.IndexOf(dot,StringComparison.Ordinal);
  return at<0?T(label):T(label.Substring(0,at))+dot+T(label.Substring(at+dot.Length));
 }
 static readonly Dictionary<string,string> Table=new Dictionary<string,string>(StringComparer.Ordinal){
  {"Лаунчер модов","Mod launcher"},
  {"Релизы на GitHub","Releases on GitHub"},
  {"Папка игры","Game folder"},
  {"Обзор…","Browse…"},
  {"Обновлять при запуске","Update on startup"},
  {"Обновление модов","Mod update"},
  {"Готово к проверке.","Ready to check."},
  {"Ход обновления","Update progress"},
  {"Журнал загрузки","Download log"},
  {"Проверить обновления","Check for updates"},
  {"Запустить игру","Start the game"},
  {"Выберите папку Elven Watcher","Choose the Elven Watcher folder"},
  {"Укажите папку игры.","Choose the game folder first."},
  {"Готово к проверке обновлений.","Ready to check for updates."},
  {"Установлено","Installed"},
  {"Укажите папку с Elven Watcher.exe.","Choose the folder with Elven Watcher.exe."},
  {"Проверяю релиз GitHub…","Checking the GitHub release…"},
  {"На GitHub","On GitHub"},
  {"Установлена актуальная версия {0}","The latest version {0} is installed"},
  {"Проверяю возможность загрузить дельту…","Checking whether a partial download is possible…"},
  {"Подготавливаю полную установку…","Preparing a full installation…"},
  {"В релизе отсутствует архив или SHA-256.","The release has no archive or SHA-256."},
  {"Некорректная контрольная сумма.","The checksum is not valid."},
  {"Полный архив","Full archive"},
  {"Дельта-обновление","Partial update"},
  {"Устанавливаю файлы…","Installing files…"},
  {"Установлена версия {0}","Version {0} is installed"},
  {"Обновление не завершено.","The update was not finished."},
  {"Список пакетов слишком велик.","The package list is too large."},
  {"Неверный список пакетов модов.","The list of mod packages is not valid."},
  {"Не удалось проверить пакет модов.","A mod package could not be verified."},
  {"Контрольная сумма пакета отличается от данных GitHub.","The package checksum differs from the one on GitHub."},
  {"Пакеты слишком велики.","The packages are too large."},
  {"Дубликат или ошибка в списке файлов.","The file list has a duplicate or an error."},
  {"Сверяю установленные пакеты…","Comparing installed packages…"},
  {"Все пакеты актуальны.","All packages are up to date."},
  {"К обновлению {0} из {1} пакетов, всего {2:F1} МиБ.","{0} of {1} packages to update, {2:F1} MiB in total."},
  {"{0} · {1:F1} МиБ","{0} · {1:F1} MiB"},
  {"Устанавливаю выбранные пакеты…","Installing the downloaded packages…"},
  {"Некорректный размер архива.","The archive size is not valid."},
  {"Пакет уже загружен: ","Package already downloaded: "},
  {"Проверяю SHA-256 · {0}","Checking SHA-256 · {0}"},
  {"SHA-256 пакета не совпадает. Запустите загрузку повторно.","The package SHA-256 does not match. Start the download again."},
  {"SHA-256 подтверждён · ","SHA-256 confirmed · "},
  {"Закройте игру перед обновлением.","Close the game before updating."},
  {"Файл обновления слишком велик.","The update file is too large."},
  {"Продолжаю {0} с {1:F1} МиБ.","Resuming {0} from {1:F1} MiB."},
  {"Начинаю загрузку · ","Starting download · "},
  {"Сервер вернул неверный диапазон загрузки.","The server returned a wrong download range."},
  {"Сервер начал передачу пакета с начала.","The server started the package from the beginning."},
  {"Неожиданный ответ сервера.","Unexpected answer from the server."},
  {"Сервер прислал лишние данные.","The server sent more data than expected."},
  {"{0} {1:F1} / {2:F1} МиБ   ·   {3:F1} МиБ/с","{0} {1:F1} / {2:F1} MiB   ·   {3:F1} MiB/s"},
  {"Загрузка прервалась. При повторе лаунчер продолжит с сохранённого места, если GitHub поддержит запрос диапазона.","The download was interrupted. Next time the launcher will resume from where it stopped, if GitHub allows it."},
  {"Недопустимый путь пакета.","The package has a forbidden path."},
  {"Пакет не может записать файл через символическую ссылку.","A package cannot write a file through a symbolic link."},
  {"Пакет не может заменить символическую ссылку.","A package cannot replace a symbolic link."},
  {"Список дат слишком велик.","The list of dates is too large."},
  {"Некорректная дата файла.","A file date is not valid."},
  {"Повторяющийся или служебный файл в пакетах.","The packages contain a repeated or reserved file."},
  {"Архив слишком велик.","The archive is too large."},
  {"Пакет пуст.","The package is empty."},
  {"Неполный архив.","The archive is incomplete."},
  {"Базовые файлы и настройки","Base files"},
  {"Наряд","Outfit"},
  {"Аметист","Amethyst"},
  {"Багровая","Crimson"},
  {"Бездонная сирена","Abyssal Siren"},
  {"Боевая","Battle"},
  {"Вампир","Vampire"},
  {"Гранатовая корона","Garnet Crown"},
  {"Грозовой опал","Storm Opal"},
  {"Звёздная бездна","Starry Abyss"},
  {"Золотая","Golden"},
  {"Императрица","Empress"},
  {"Кровавая роза","Blood Rose"},
  {"Ледяная","Ice"},
  {"Лунный фарфор","Lunar Porcelain"},
  {"Медный рассвет","Copper Dawn"},
  {"Нефритовая стража","Jade Guard"},
  {"Паладин","Paladin"},
  {"Пламя","Flame"},
  {"Полуночный прилив","Midnight Tide"},
  {"Призрачный лотос","Ghost Lotus"},
  {"Сакура","Sakura"},
  {"Сапфир","Sapphire"},
  {"Солнечный феникс","Solar Phoenix"},
  {"Тень","Shadow"},
  {"Чёрная","Black"},
 };
 Panel Card(int x,int y,int width,int height){
  var panel=new FramedPanel{Location=new Point(x,y),Size=new Size(width,height),BackColor=surface,ForeColor=ink};
  Controls.Add(panel);return panel;
 }
 Label TextAt(string text,int x,int y,int width,int height,float size,Color color,bool bold){
  return new Label{Text=text,Location=new Point(x,y),Size=new Size(width,height),ForeColor=color,
   Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
 }
 Panel Input(TextBox box,int x,int y,int width){
  var panel=new Panel{Location=new Point(x,y),Size=new Size(width,32),BackColor=field};
  box.BorderStyle=BorderStyle.None;box.BackColor=field;box.ForeColor=ink;
  box.Location=new Point(9,6);box.Width=width-18;
  box.AccessibleName=T("Папка игры");
  panel.Controls.Add(box);return panel;
 }
 sealed class ProgressMeter : Control{
  int value;
  public int Value {
   get{return value;}
   set{this.value=Math.Max(0,Math.Min(100,value));AccessibleDescription=this.value+"%";Invalidate();}
  }
  public ProgressMeter(){AccessibleRole=AccessibleRole.ProgressBar;DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){
   using(var dark=new SolidBrush(Color.FromArgb(19,16,18)))
   using(var track=new Pen(Color.FromArgb(117,87,56)))
   using(var fill=new SolidBrush(Color.FromArgb(231,186,104))){
    e.Graphics.FillRectangle(dark,ClientRectangle);
    e.Graphics.FillRectangle(fill,1,1,(Width-2)*value/100,Height-2);
    e.Graphics.DrawRectangle(track,0,0,Width-1,Height-1);
   }
  }
 }
 sealed class FramedPanel : Panel{
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   using(var outline=new Pen(Color.FromArgb(100,75,53)))
   using(var accent=new Pen(Color.FromArgb(169,127,72))){
    int right=Width-1,bottom=Height-1;
    e.Graphics.DrawRectangle(outline,0,0,right,bottom);
    e.Graphics.DrawLine(accent,1,1,10,1);e.Graphics.DrawLine(accent,1,1,1,9);
    e.Graphics.DrawLine(accent,right-1,1,right-10,1);e.Graphics.DrawLine(accent,right-1,1,right-1,9);
    e.Graphics.DrawLine(accent,1,bottom-1,10,bottom-1);e.Graphics.DrawLine(accent,1,bottom-1,1,bottom-9);
    e.Graphics.DrawLine(accent,right-1,bottom-1,right-10,bottom-1);e.Graphics.DrawLine(accent,right-1,bottom-1,right-1,bottom-9);
   }
  }
 }
 sealed class Sigil : Control{
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   e.Graphics.ScaleTransform(Width/32f,Height/47f);
   using(var brass=new Pen(ForeColor,2))
   using(var dark=new SolidBrush(Color.FromArgb(67,48,36)))
   using(var light=new SolidBrush(ForeColor)){
    var edge=new[]{new Point(16,2),new Point(30,15),new Point(30,31),new Point(16,45),new Point(2,31),new Point(2,15)};
    e.Graphics.FillPolygon(dark,edge);e.Graphics.DrawPolygon(brass,edge);
    e.Graphics.FillRectangle(light,15,11,2,25);
    e.Graphics.FillRectangle(light,13,16,6,4);
    e.Graphics.FillRectangle(light,10,20,5,3);e.Graphics.FillRectangle(light,17,20,5,3);
    e.Graphics.FillRectangle(light,7,23,6,3);e.Graphics.FillRectangle(light,19,23,6,3);
   }
  }
 }
 sealed class Engraving : Control{
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   int mid=Width/2,y=Height/2;
   using(var line=new Pen(ForeColor))
   using(var accent=new Pen(Color.FromArgb(184,142,82))){
    e.Graphics.DrawLine(line,0,y,mid-21,y);e.Graphics.DrawLine(line,mid+21,y,Width-1,y);
    for(int offset=-14;offset<=14;offset+=14){
     int x=mid+offset, d=offset==0?6:3;
     e.Graphics.DrawPolygon(accent,new[]{new Point(x,y-d),new Point(x+d,y),new Point(x,y+d),new Point(x-d,y)});
    }
   }
  }
 }
 void StyleButton(Button button,string text,int x,int y,int width,int height,bool primary){
  Say(button,text);button.SetBounds(x,y,width,height);
  button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=primary?0:1;
  button.FlatAppearance.BorderColor=Color.FromArgb(120,90,57);
  button.BackColor=primary?moss:Color.FromArgb(60,45,38);
  button.ForeColor=primary?background:ink;
  button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(248,211,140):Color.FromArgb(83,62,48);
  button.UseVisualStyleBackColor=false;
 }
 void RefreshInstalled(){
  string installed="—";
  try{
   string target=game.Text.Trim();
   if(Valid(target)){
    string marker=Path.Combine(target,@"BepInEx\config\ElvenWatcherMods.version");
    if(File.Exists(marker))installed=File.ReadAllText(marker).Trim();
   }
  }catch(Exception){}
  installedVersion.Text=T("Установлено")+"  ·  "+installed;
 }
 void Log(string message){
  activity.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+message+Environment.NewLine);
  if(activity.TextLength>90000){activity.Select(0,25000);activity.SelectedText="";}
  activity.SelectionStart=activity.TextLength;activity.ScrollToCaret();
 }

 static bool Valid(string p){return !String.IsNullOrWhiteSpace(p)&&File.Exists(Path.Combine(p,"Elven Watcher.exe"));}
 static string FindGame(){
  var roots=new List<string>();
  try{using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))if(k!=null)roots.Add(Convert.ToString(k.GetValue("SteamPath")));}catch{}
  roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam"));
  foreach(var root in roots.ToArray())try{
   if(String.IsNullOrEmpty(root))continue;
   string f=Path.Combine(root,"steamapps","libraryfolders.vdf");
   if(File.Exists(f))foreach(Match m in Regex.Matches(File.ReadAllText(f),"\"path\"\\s*\"([^\"]+)\""))roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
  }catch{}
  foreach(var root in roots)try{if(!String.IsNullOrEmpty(root)){var p=Path.Combine(root,"steamapps","common","Elven Watcher");if(Valid(p))return p;}}catch{}
  foreach(var d in DriveInfo.GetDrives())try{if(d.IsReady&&d.DriveType==DriveType.Fixed)foreach(var sub in new[]{@"Steam\steamapps\common\Elven Watcher",@"SteamLibrary\steamapps\common\Elven Watcher"}){var p=Path.Combine(d.RootDirectory.FullName,sub);if(Valid(p))return p;}}catch{}
  return null;
 }
 void SavePath(){try{Directory.CreateDirectory(settings);File.WriteAllText(Path.Combine(settings,"game-path.txt"),Path.GetFullPath(game.Text));}catch{}}
 static string Hash(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 void Busy(bool b){busy=b;game.Enabled=browse.Enabled=update.Enabled=play.Enabled=auto.Enabled=!b;}
 async Task Check(bool force=false){
  if(busy)return;
  if(!Valid(game.Text)){MessageBox.Show(this,T("Укажите папку с Elven Watcher.exe."));return;}

  string folder=Path.GetFullPath(game.Text.Trim()),auth=(Environment.GetEnvironmentVariable("GITHUB_TOKEN")??"").Trim();
  SavePath();Busy(true);progress.Value=0;SetStatus("Проверяю релиз GitHub…");

  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   using(var http=new HttpClient()){
    http.Timeout=TimeSpan.FromMinutes(30);http.DefaultRequestHeaders.UserAgent.ParseAdd("ElvenWatcherLauncher/"+Version);
    if(auth.Length>0)http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",auth);
    string api="https://api.github.com/repos/"+Repo;
    string json=await http.GetStringAsync(api+"/releases/latest");
    var serializer=new JavaScriptSerializer();serializer.MaxJsonLength=4000000;
    var release=serializer.Deserialize<Dictionary<string,object>>(json);
    string tag=Convert.ToString(release["tag_name"]);
    var assets=new Dictionary<string,long>(StringComparer.Ordinal);
    var sizes=new Dictionary<string,long>(StringComparer.Ordinal);
    foreach(object item in (IEnumerable)release["assets"]){
     var a=(Dictionary<string,object>)item;
     string name=Convert.ToString(a["name"]);
     assets[name]=Convert.ToInt64(a["id"]);
     sizes[name]=Convert.ToInt64(a["size"]);
    }
    string marker=Path.Combine(folder,@"BepInEx\config\ElvenWatcherMods.version");
    published=tag;ShowPublished();
    bool current=File.Exists(marker)&&File.ReadAllText(marker).Trim()==tag;
    if(current&&!force){progress.Value=100;SetStatus("Установлена актуальная версия {0}",tag);return;}
    EnsureGameClosed();
    if(await TryModules(http,api,release,serializer,tag,folder))return;
    if(current){progress.Value=100;SetStatus("Установлена актуальная версия {0}",tag);return;}
    string archive=Asset;
    const string planName="ElvenWatcherMods-delta.json";
    if(assets.ContainsKey(planName)&&sizes[planName]<=2097152){
     SetStatus("Проверяю возможность загрузить дельту…");
     try{
      var plan=serializer.Deserialize<DeltaPlan>(await ReadAssetText(http,api,assets[planName]));
      if(plan!=null&&plan.targetTag==tag&&plan.unchanged!=null&&plan.unchanged.Count>0&&
         plan.archive!=null&&assets.ContainsKey(plan.archive)&&assets.ContainsKey(plan.archive+".sha256")&&
         assets.ContainsKey(Asset)&&sizes[plan.archive]<sizes[Asset]&&
         await Task.Run(()=>MatchesBaseline(folder,plan.unchanged)))
       archive=plan.archive;
     }catch(Exception){SetStatus("Подготавливаю полную установку…");}
    }
    if(!assets.ContainsKey(archive)||!assets.ContainsKey(archive+".sha256"))
     throw new Exception(T("В релизе отсутствует архив или SHA-256."));
    string contents=(await ReadAssetText(http,api,assets[archive+".sha256"])).Trim();
    string expected=Regex.Match(contents,@"\A[0-9a-fA-F]{64}(?=\s|$)").Value.ToLowerInvariant();
    if(expected.Length!=64)throw new Exception(T("Некорректная контрольная сумма."));
    long size=sizes[archive];
    string label=T(archive==Asset?"Полный архив":"Дельта-обновление");
    string partial=await FetchPackage(http,api,assets[archive],size,expected,label,0,size);
    EnsureGameClosed();
    SetStatus("Устанавливаю файлы…");progress.Value=85;
    await Task.Run(()=>Install(partial,folder,tag,archive!=Asset));
    ForgetDownload(partial);
    RefreshInstalled();progress.Value=100;SetStatus("Установлена версия {0}",tag);
   }
  }catch(Exception e){SetStatus("Обновление не завершено.");Log(e.Message);if(force)MessageBox.Show(this,e.Message,"Elven Watcher");}
  finally{Busy(false);}
 }
 sealed class PackageIndex{
  public int format{get;set;}
  public string tag{get;set;}
  public List<ModPackage> modules{get;set;}
 }
 sealed class ModPackage{
  public string label{get;set;}
  public string asset{get;set;}
  public string sha256{get;set;}
  public long size{get;set;}
  public Dictionary<string,string> files{get;set;}
  public Dictionary<string,long> fileTimes{get;set;}
 }
 async Task<bool> TryModules(HttpClient http,string api,Dictionary<string,object> release,
                            JavaScriptSerializer serializer,string tag,string folder){
  string indexName="ElvenWatcherMods-modules-"+tag+".json";
  var assets=new Dictionary<string,Dictionary<string,object>>(StringComparer.Ordinal);
  long releaseId=Convert.ToInt64(release["id"]);
  // List endpoint is paginated. The release's embedded asset array can be abbreviated.
  for(int page=1;page<=10;page++){
   string json=await http.GetStringAsync(api+"/releases/"+releaseId+"/assets?per_page=100&page="+page);
   var batch=serializer.Deserialize<List<Dictionary<string,object>>>(json);
   foreach(var asset in batch)assets[Convert.ToString(asset["name"])]=asset;
   if(batch.Count<100)break;
  }
  Dictionary<string,object> indexAsset;
  if(!assets.TryGetValue(indexName,out indexAsset))return false;
  if(Convert.ToInt64(indexAsset["size"])>2097152)throw new InvalidDataException(T("Список пакетов слишком велик."));
  string indexText=await ReadAssetText(http,api,Convert.ToInt64(indexAsset["id"]));
  var index=serializer.Deserialize<PackageIndex>(indexText);
  if(index==null||index.format!=1||index.tag!=tag||index.modules==null||index.modules.Count==0||index.modules.Count>500)
   throw new InvalidDataException(T("Неверный список пакетов модов."));
  string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
  var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var names=new HashSet<string>(StringComparer.Ordinal);
  long total=0;
  foreach(var package in index.modules){
   Dictionary<string,object> item;
   if(package==null||String.IsNullOrWhiteSpace(package.label)||package.asset==null||
      !names.Add(package.asset)||!assets.TryGetValue(package.asset,out item)||
      !Regex.IsMatch(package.asset,@"\Amods-[a-f0-9]{16}-[a-f0-9]{16}\.zip\z")||
      package.sha256==null||!Regex.IsMatch(package.sha256,@"\A[0-9a-f]{64}\z")||
      package.size<=0||package.size>2100000000L||package.size!=Convert.ToInt64(item["size"])||
      package.files==null||package.files.Count==0)
    throw new InvalidDataException(T("Не удалось проверить пакет модов."));
   object digest;
   if(item.TryGetValue("digest",out digest)&&digest!=null&&Convert.ToString(digest)!="sha256:"+package.sha256)
    throw new InvalidDataException(T("Контрольная сумма пакета отличается от данных GitHub."));
   total+=package.size;
   if(total>2500000000L)throw new InvalidDataException(T("Пакеты слишком велики."));
   foreach(var file in package.files){
    string path=ResolveInstallPath(root,file.Key);
    if(!paths.Add(path)||paths.Count>5000||file.Value==null||!Regex.IsMatch(file.Value,@"\A[0-9a-f]{64}\z"))
     throw new InvalidDataException(T("Дубликат или ошибка в списке файлов."));
   }
  }
  SetStatus("Сверяю установленные пакеты…");
  List<ModPackage> updates=await Task.Run(()=>SelectPackages(folder,index.modules));
  if(updates.Count==0){
   WriteVersion(folder,tag);RefreshInstalled();progress.Value=100;SetStatus("Все пакеты актуальны.");
   return true;
  }
  long bytes=0;foreach(var item in updates)bytes+=item.size;
  Log(String.Format(T("К обновлению {0} из {1} пакетов, всего {2:F1} МиБ."),updates.Count,index.modules.Count,bytes/1048576d));
  var archives=new List<string>();
  long completed=0;
  foreach(var package in updates){
   EnsureGameClosed();
   string label=PackageName(package.label);
   SetStatus("{0} · {1:F1} МиБ",label,package.size/1048576d);
   long id=Convert.ToInt64(assets[package.asset]["id"]);
   archives.Add(await FetchPackage(http,api,id,package.size,package.sha256,label,completed,bytes));
   completed+=package.size;
  }
  EnsureGameClosed();
  progress.Value=85;
  SetStatus("Устанавливаю выбранные пакеты…");
  await Task.Run(()=>InstallMany(archives,folder,tag,true));
  foreach(string archive in archives)ForgetDownload(archive);
  RefreshInstalled();progress.Value=100;
  SetStatus("Установлена версия {0}",tag);
  return true;
 }
 static List<ModPackage> SelectPackages(string folder,List<ModPackage> packages){
  string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
  var selected=new List<ModPackage>();
  foreach(var package in packages){
   foreach(var file in package.files){
    string path=ResolveInstallPath(root,file.Key);
    long ticks;
    bool matchesTime=package.fileTimes==null||!package.fileTimes.TryGetValue(file.Key,out ticks)||
                     File.GetLastWriteTimeUtc(path).Ticks==ticks;
    if(File.Exists(path)&&(IsConfig(file.Key)||(matchesTime&&Hash(path)==file.Value)))continue;
    selected.Add(package);break;
   }
  }
  return selected;
 }
 static bool IsConfig(string path){
  return path.StartsWith("BepInEx/config/",StringComparison.OrdinalIgnoreCase);
 }
 async Task<string> FetchPackage(HttpClient http,string api,long id,long size,string expected,string label,long completed,long total){
  string downloads=Path.Combine(settings,"downloads");
  Directory.CreateDirectory(downloads);
  string partial=Path.Combine(downloads,expected+".part");
  if(size<=0||size>2100000000L)throw new Exception(T("Некорректный размер архива."));
  using(var output=new FileStream(partial,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
   if(output.Length>size)output.SetLength(0);
   if(output.Length<size)await Download(http,api,id,output,size,label,completed,total);
   else Log(T("Пакет уже загружен: ")+label);
  }
  ShowStatus("Проверяю SHA-256 · {0}",label);
  if(await Task.Run(()=>Hash(partial))!=expected){
   File.Delete(partial);
   throw new Exception(T("SHA-256 пакета не совпадает. Запустите загрузку повторно."));
  }
  Log(T("SHA-256 подтверждён · ")+label);
  return partial;
 }
 static void ForgetDownload(string path){
  try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void SetStatus(string text,params object[] parts){ShowStatus(text,parts);Log(status.Text);}
 void ShowStatus(string text,params object[] parts){
  statusText=text;statusParts=parts;
  status.Text=parts.Length==0?T(text):String.Format(T(text),parts);
 }
 void ShowPublished(){publishedVersion.Text=T("На GitHub")+"  ·  "+published;}

 sealed class DeltaPlan{
  public string targetTag{get;set;}
  public string archive{get;set;}
  public Dictionary<string,string> unchanged{get;set;}
 }
 static void EnsureGameClosed(){
  if(Process.GetProcessesByName("Elven Watcher").Length>0)
   throw new Exception(T("Закройте игру перед обновлением."));
 }
 static bool MatchesBaseline(string folder,Dictionary<string,string> files){
  string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
  foreach(var item in files){
   string relative=item.Key.Replace('/','\\');
   if(Path.IsPathRooted(relative)||relative.IndexOf(':')>=0)return false;
   string path=Path.GetFullPath(Path.Combine(root,relative));
   if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))return false;
   if(Hash(path)!=item.Value)return false;
  }
  return true;
 }
 static HttpRequestMessage AssetRequest(string api,long id){
  var request=new HttpRequestMessage(HttpMethod.Get,api+"/releases/assets/"+id);
  request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
  return request;
 }
 static async Task<string> ReadAssetText(HttpClient http,string api,long id){
  using(var request=AssetRequest(api,id))
  using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead)){
   response.EnsureSuccessStatusCode();
   using(var input=await response.Content.ReadAsStreamAsync())
   using(var data=new MemoryStream()){
    byte[] buffer=new byte[8192];int count;
    while((count=await input.ReadAsync(buffer,0,buffer.Length))>0){
     if(data.Length+count>2097152)throw new InvalidDataException(T("Файл обновления слишком велик."));
     data.Write(buffer,0,count);
    }
    return System.Text.Encoding.UTF8.GetString(data.ToArray()).TrimStart('\uFEFF');
   }
  }
 }
 async Task Download(HttpClient http,string api,long id,FileStream output,long size,string label,long completed,long total){
  long offset=output.Length;
  Log(offset>0?String.Format(T("Продолжаю {0} с {1:F1} МиБ."),label,offset/1048576d):T("Начинаю загрузку · ")+label);
  using(var request=AssetRequest(api,id)){
   if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
   using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead)){
    response.EnsureSuccessStatusCode();
    if(response.StatusCode==HttpStatusCode.PartialContent){
     var range=response.Content.Headers.ContentRange;
     if(range==null||range.From!=offset||range.To!=size-1||range.Length!=size)
      throw new IOException(T("Сервер вернул неверный диапазон загрузки."));
    }else if(response.StatusCode==HttpStatusCode.OK){
     if(offset>0)Log(T("Сервер начал передачу пакета с начала."));
     output.SetLength(0);offset=0;
    }else throw new IOException(T("Неожиданный ответ сервера."));
    output.Position=offset;
    long received=offset;
    var elapsed=Stopwatch.StartNew();
    long lastUpdate=-250,lastLog=0;
    using(var input=await response.Content.ReadAsStreamAsync()){
     byte[] buffer=new byte[1048576];int count;
     while((count=await input.ReadAsync(buffer,0,buffer.Length))>0){
      if(received+count>size)throw new IOException(T("Сервер прислал лишние данные."));
      await output.WriteAsync(buffer,0,count);received+=count;
      if(elapsed.ElapsedMilliseconds-lastUpdate>=250||received==size){
       lastUpdate=elapsed.ElapsedMilliseconds;
       progress.Value=(int)((completed+received)*80/total);
       double speed=(received-offset)/1048576d/Math.Max(0.1,elapsed.Elapsed.TotalSeconds);
       ShowStatus("{0} {1:F1} / {2:F1} МиБ   ·   {3:F1} МиБ/с",
        label,received/1048576d,size/1048576d,speed);
       if(lastUpdate-lastLog>=5000||received==size){lastLog=lastUpdate;Log(status.Text);}
      }
     }
    }
    if(received!=size)throw new IOException(T("Загрузка прервалась. При повторе лаунчер продолжит с сохранённого места, если GitHub поддержит запрос диапазона."));
   }
  }
 }
 const string ManualPrefix="ElvenWatcherMods/manual/";
 sealed class InstallEntry{
  public ZipArchiveEntry Entry;
  public string Destination;
  public string Relative;
  public DateTime? Written;
 }
 static string ResolveInstallPath(string root,string name){
  string relative=name.Replace('/','\\');
  if(Path.IsPathRooted(relative)||relative.IndexOf(':')>=0||
     !(relative.StartsWith(@"BepInEx\",StringComparison.OrdinalIgnoreCase)||
       relative=="winhttp.dll"||relative=="doorstop_config.ini"||relative==".doorstop_version"))
   throw new InvalidDataException(T("Недопустимый путь пакета."));
  string destination=Path.GetFullPath(Path.Combine(root,relative));
  if(!destination.StartsWith(root,StringComparison.OrdinalIgnoreCase))
   throw new InvalidDataException(T("Недопустимый путь пакета."));
  string boundary=root.TrimEnd('\\');
  for(string directory=Path.GetDirectoryName(destination);directory!=null&&directory.Length>=boundary.Length;directory=Path.GetDirectoryName(directory)){
   if(Directory.Exists(directory)&&(File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)
    throw new IOException(T("Пакет не может записать файл через символическую ссылку."));
   if(String.Equals(directory,boundary,StringComparison.OrdinalIgnoreCase))break;
  }
  if(File.Exists(destination)&&(File.GetAttributes(destination)&FileAttributes.ReparsePoint)!=0)
   throw new IOException(T("Пакет не может заменить символическую ссылку."));
  return destination;
 }
 static void WriteVersion(string folder,string tag){
  string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
  string marker=ResolveInstallPath(root,"BepInEx/config/ElvenWatcherMods.version");
  Directory.CreateDirectory(Path.GetDirectoryName(marker));
  string temp=marker+"."+Guid.NewGuid().ToString("N");
  try{
   File.WriteAllText(temp,tag);
   if(File.Exists(marker))File.Replace(temp,marker,null);
   else File.Move(temp,marker);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 static Dictionary<string,DateTime> ArchiveTimes(ZipArchive archive){
  var times=new Dictionary<string,DateTime>(StringComparer.Ordinal);
  var stamp=archive.GetEntry("ElvenWatcherMods/file-times.tsv");
  if(stamp==null)return times;
  if(stamp.Length>2097152)throw new InvalidDataException(T("Список дат слишком велик."));
  using(var reader=new StreamReader(stamp.Open())){
   string line;
   while((line=reader.ReadLine())!=null){
    int separator=line.IndexOf('\t');long ticks;
    if(separator<1||!Int64.TryParse(line.Substring(0,separator),out ticks))
     throw new InvalidDataException(T("Некорректная дата файла."));
    times.Add(ManualPrefix+line.Substring(separator+1),new DateTime(ticks,DateTimeKind.Utc));
   }
  }
  return times;
 }
 static void Install(string zip,string folder,string tag,bool delta){
  InstallMany(new[]{zip},folder,tag,delta);
 }
 static void InstallMany(IEnumerable<string> packages,string folder,string tag,bool delta){
  string root=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
  string backup=Path.Combine(folder,"ElvenWatcherMods-backup",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N"));
  var open=new List<ZipArchive>();
  var files=new List<InstallEntry>();
  var changed=new List<KeyValuePair<string,string>>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{
   long total=0;
   foreach(string package in packages){
    var archive=ZipFile.OpenRead(package);open.Add(archive);
    var times=ArchiveTimes(archive);
    foreach(var entry in archive.Entries){
     if(!entry.FullName.StartsWith(ManualPrefix,StringComparison.Ordinal)||entry.FullName.EndsWith("/"))continue;
     string relative=entry.FullName.Substring(ManualPrefix.Length);
     string destination=ResolveInstallPath(root,relative);
     if(!seen.Add(destination)||String.Equals(relative,"BepInEx/config/ElvenWatcherMods.version",StringComparison.OrdinalIgnoreCase))
      throw new InvalidDataException(T("Повторяющийся или служебный файл в пакетах."));
     total+=entry.Length;
     if(total>2500000000L||files.Count>=5000)throw new InvalidDataException(T("Архив слишком велик."));
     DateTime written;
     files.Add(new InstallEntry{Entry=entry,Destination=destination,Relative=relative,
      Written=times.TryGetValue(entry.FullName,out written)?(DateTime?)written:null});
    }
   }
   if(files.Count==0)throw new InvalidDataException(T("Пакет пуст."));
   if(!delta&&!seen.Contains(Path.Combine(root,@"BepInEx\core\BepInEx.dll")))throw new InvalidDataException(T("Неполный архив."));
   try{
    foreach(var file in files){
     string destination=file.Destination;
     if(File.Exists(destination)&&IsConfig(file.Relative))continue;
     string saved=null;
     if(File.Exists(destination)){
      saved=Path.Combine(backup,destination.Substring(root.Length));
      Directory.CreateDirectory(Path.GetDirectoryName(saved));
      File.Copy(destination,saved,false);
      File.SetLastWriteTimeUtc(saved,File.GetLastWriteTimeUtc(destination));
     }
     Directory.CreateDirectory(Path.GetDirectoryName(destination));
     changed.Add(new KeyValuePair<string,string>(destination,saved));
     using(var input=file.Entry.Open())
     using(var output=File.Create(destination))input.CopyTo(output);
     if(file.Written.HasValue)File.SetLastWriteTimeUtc(destination,file.Written.Value);
    }
    WriteVersion(folder,tag);
   }catch{
    for(int i=changed.Count-1;i>=0;i--){
     var file=changed[i];
     try{
      if(file.Value!=null){File.Copy(file.Value,file.Key,true);File.SetLastWriteTimeUtc(file.Key,File.GetLastWriteTimeUtc(file.Value));}
      else if(File.Exists(file.Key))File.Delete(file.Key);
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    throw;
   }
  }finally{foreach(var archive in open)archive.Dispose();}
 }

 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Launcher());}
}