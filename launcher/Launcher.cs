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
 const string Asset="ElvenWatcherMods-Installer.zip";
 readonly TextBox game=new TextBox(), token=new TextBox();
 readonly Button browse=new Button(), update=new Button(), play=new Button();
 readonly CheckBox auto=new CheckBox();
 readonly Label status=new Label();
 readonly ProgressBar progress=new ProgressBar();
 bool busy;
 readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ElvenWatcherLauncher");
 Launcher(){
  Text="Elven Watcher Launcher";ClientSize=new Size(650,260);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  Controls.Add(new Label{Text="Elven Watcher Launcher",Font=new Font(Font.FontFamily,16,FontStyle.Bold),Location=new Point(18,12),Size=new Size(600,32)});
  Controls.Add(new Label{Text="Папка игры",Location=new Point(20,52),AutoSize=true});
  game.Location=new Point(20,73);game.Size=new Size(510,24);Controls.Add(game);
  browse.Text="Обзор…";browse.Location=new Point(540,71);browse.Size=new Size(90,27);Controls.Add(browse);
  Controls.Add(new Label{Text="GitHub-токен для приватного репозитория",Location=new Point(20,105),AutoSize=true});
  token.Location=new Point(20,126);token.Size=new Size(350,24);token.UseSystemPasswordChar=true;token.Text=Environment.GetEnvironmentVariable("GITHUB_TOKEN")??"";Controls.Add(token);
  auto.Text="Автообновление";auto.Checked=true;auto.Location=new Point(395,126);auto.Size=new Size(220,24);Controls.Add(auto);
  status.Location=new Point(20,157);status.Size=new Size(610,22);status.Text="Готово к проверке.";Controls.Add(status);
  progress.Location=new Point(20,183);progress.Size=new Size(610,15);Controls.Add(progress);
  update.Text="Проверить / обновить";update.Location=new Point(320,213);update.Size=new Size(155,32);Controls.Add(update);
  play.Text="Запустить игру";play.Location=new Point(485,213);play.Size=new Size(145,32);Controls.Add(play);
  try{var f=Path.Combine(settings,"game-path.txt");if(File.Exists(f))game.Text=File.ReadAllText(f).Trim();}catch{}
  if(!Valid(game.Text))game.Text=FindGame()??"";
  browse.Click+=delegate{using(var d=new FolderBrowserDialog()){if(Directory.Exists(game.Text))d.SelectedPath=game.Text;d.Description="Выберите папку Elven Watcher";if(d.ShowDialog(this)==DialogResult.OK)game.Text=d.SelectedPath;}};
  update.Click+=async delegate{await Check();};
  play.Click+=delegate{if(!Valid(game.Text)){MessageBox.Show(this,"Укажите папку игры.");return;}SavePath();try{Process.Start(new ProcessStartInfo("steam://rungameid/2630420"){UseShellExecute=true});}catch(Exception e){MessageBox.Show(this,e.Message);}};
  Shown+=async delegate{if(auto.Checked&&Valid(game.Text)&&token.Text.Length>0)await Check();};
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(busy)e.Cancel=true;};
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
 void Busy(bool b){busy=b;game.Enabled=token.Enabled=browse.Enabled=update.Enabled=play.Enabled=auto.Enabled=!b;}
 async Task Check(){
  if(busy)return;
  if(!Valid(game.Text)){MessageBox.Show(this,"Укажите папку с Elven Watcher.exe.");return;}
  if(token.Text.Trim().Length==0){MessageBox.Show(this,"Введите GitHub-токен с доступом Contents: read к репозиторию.");return;}
  string folder=Path.GetFullPath(game.Text.Trim()),auth=token.Text.Trim();
  SavePath();Busy(true);progress.Value=0;status.Text="Проверяю релиз GitHub…";
  string temp=Path.Combine(Path.GetTempPath(),"ElvenWatcherMods-"+Guid.NewGuid().ToString("N"));
  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   using(var http=new HttpClient()){
    http.Timeout=TimeSpan.FromMinutes(30);http.DefaultRequestHeaders.UserAgent.ParseAdd("ElvenWatcherLauncher/1.0");
    http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",auth);
    string api="https://api.github.com/repos/"+Repo;
    string json=await http.GetStringAsync(api+"/releases/latest");
    var serializer=new JavaScriptSerializer();serializer.MaxJsonLength=4000000;
    var release=serializer.Deserialize<Dictionary<string,object>>(json);
    string tag=Convert.ToString(release["tag_name"]);
    long zipId=0,hashId=0;
    foreach(object item in (IEnumerable)release["assets"]){
     var a=(Dictionary<string,object>)item;string n=Convert.ToString(a["name"]);
     if(n==Asset)zipId=Convert.ToInt64(a["id"]);
     if(n==Asset+".sha256")hashId=Convert.ToInt64(a["id"]);
    }
    if(zipId==0||hashId==0)throw new Exception("В релизе отсутствует архив или SHA-256.");
    string marker=Path.Combine(folder,@"BepInEx\config\ElvenWatcherMods.version");
    if(File.Exists(marker)&&File.ReadAllText(marker).Trim()==tag){status.Text="Установлена актуальная версия "+tag;return;}
    if(Process.GetProcessesByName("Elven Watcher").Length>0){status.Text="Закройте игру для обновления до "+tag;return;}
    Directory.CreateDirectory(temp);string zip=Path.Combine(temp,Asset),expected;
    using(var req=new HttpRequestMessage(HttpMethod.Get,api+"/releases/assets/"+hashId)){
     req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
     using(var response=await http.SendAsync(req)){response.EnsureSuccessStatusCode();expected=(await response.Content.ReadAsStringAsync()).Trim().Split((char[])null,StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant();}
    }
    if(!Regex.IsMatch(expected,"^[0-9a-f]{64}$"))throw new Exception("Некорректная контрольная сумма.");
    using(var req=new HttpRequestMessage(HttpMethod.Get,api+"/releases/assets/"+zipId)){
     req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
     using(var response=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead)){
      response.EnsureSuccessStatusCode();long total=response.Content.Headers.ContentLength??0,done=0;
      using(var input=await response.Content.ReadAsStreamAsync())using(var output=File.Create(zip)){
       byte[] buf=new byte[1048576];int n;
       while((n=await input.ReadAsync(buf,0,buf.Length))>0){await output.WriteAsync(buf,0,n);done+=n;if(done>2100000000L)throw new Exception("Архив слишком велик.");if(total>0)progress.Value=(int)Math.Min(80,done*80/total);status.Text="Загрузка "+(done/1048576)+" МБ";}
      }
     }
    }
    if(Hash(zip)!=expected)throw new Exception("SHA-256 архива не совпадает.");
    if(Process.GetProcessesByName("Elven Watcher").Length>0)throw new Exception("Закройте игру перед установкой.");
    status.Text="Устанавливаю файлы…";progress.Value=85;
    await Task.Run(()=>Install(zip,folder,tag));
    progress.Value=100;status.Text="Установлена версия "+tag;
   }
  }catch(Exception e){status.Text="Обновление не завершено.";MessageBox.Show(this,"Ошибка: "+e.Message+Environment.NewLine+"Для приватного репозитория нужен токен с доступом Contents: read.","Elven Watcher");}
  finally{try{if(Directory.Exists(temp))Directory.Delete(temp,true);}catch{}Busy(false);}
 }
 static void Install(string zip,string folder,string tag){
  string root=Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
  string backup=Path.Combine(folder,"ElvenWatcherMods-backup",DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
  var files=new List<KeyValuePair<string,string>>();var changed=new List<KeyValuePair<string,string>>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  using(var z=ZipFile.OpenRead(zip)){
   long total=0;
   foreach(var e in z.Entries){
    const string prefix="ElvenWatcherMods/manual/";
    if(!e.FullName.StartsWith(prefix,StringComparison.Ordinal)||e.FullName.EndsWith("/"))continue;
    string rel=e.FullName.Substring(prefix.Length).Replace('/','\\');
    if(!(rel.StartsWith(@"BepInEx\",StringComparison.OrdinalIgnoreCase)||rel=="winhttp.dll"||rel=="doorstop_config.ini"||rel==".doorstop_version"))throw new Exception("Недопустимый файл архива.");
    string dest=Path.GetFullPath(Path.Combine(root,rel));
    if(!dest.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Path.IsPathRooted(rel)||!seen.Add(dest))throw new Exception("Недопустимый путь архива.");
    for(string p=Path.GetDirectoryName(dest);p!=null&&p.Length>=root.TrimEnd('\\').Length;p=Path.GetDirectoryName(p)){
     if(Directory.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new Exception("Символические ссылки не поддерживаются.");
     if(String.Equals(p,root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))break;
    }
    if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new Exception("Недопустимая ссылка.");
    total+=e.Length;if(total>2500000000L||files.Count>=5000)throw new Exception("Архив слишком велик.");
    files.Add(new KeyValuePair<string,string>(e.FullName,dest));
   }
   if(!files.Exists(x=>x.Value.EndsWith(@"BepInEx\core\BepInEx.dll",StringComparison.OrdinalIgnoreCase)))throw new Exception("Неполный архив.");
   try{
    foreach(var item in files){
     string dest=item.Value,rel=dest.Substring(root.Length);
     if(File.Exists(dest)&&rel.StartsWith(@"BepInEx\config\",StringComparison.OrdinalIgnoreCase))continue;
     string bak=null;
     if(File.Exists(dest)){bak=Path.Combine(backup,rel);Directory.CreateDirectory(Path.GetDirectoryName(bak));File.Copy(dest,bak,false);}
     Directory.CreateDirectory(Path.GetDirectoryName(dest));changed.Add(new KeyValuePair<string,string>(dest,bak));
     using(var input=z.GetEntry(item.Key).Open())using(var output=File.Create(dest))input.CopyTo(output);
    }
    string mark=Path.Combine(folder,@"BepInEx\config\ElvenWatcherMods.version");
    Directory.CreateDirectory(Path.GetDirectoryName(mark));File.WriteAllText(mark,tag);
   }catch{
    for(int i=changed.Count-1;i>=0;i--)try{var c=changed[i];if(c.Value!=null)File.Copy(c.Value,c.Key,true);else if(File.Exists(c.Key))File.Delete(c.Key);}catch{}
    throw;
   }
  }
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Launcher());}
}