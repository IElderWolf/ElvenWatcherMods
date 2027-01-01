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
  Text="Elven Watcher Launcher 1.1";ClientSize=new Size(650,260);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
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

  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   using(var http=new HttpClient()){
    http.Timeout=TimeSpan.FromMinutes(30);http.DefaultRequestHeaders.UserAgent.ParseAdd("ElvenWatcherLauncher/1.1");
    http.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",auth);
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
    if(File.Exists(marker)&&File.ReadAllText(marker).Trim()==tag){status.Text="Установлена актуальная версия "+tag;return;}
    EnsureGameClosed();
    string archive=Asset;
    const string planName="ElvenWatcherMods-delta.json";
    if(assets.ContainsKey(planName)&&sizes[planName]<=2097152){
     status.Text="Проверяю возможность быстрой установки…";
     try{
      var plan=serializer.Deserialize<DeltaPlan>(await ReadAssetText(http,api,assets[planName]));
      if(plan!=null&&plan.targetTag==tag&&plan.unchanged!=null&&plan.unchanged.Count>0&&
         plan.archive!=null&&assets.ContainsKey(plan.archive)&&assets.ContainsKey(plan.archive+".sha256")&&
         assets.ContainsKey(Asset)&&sizes[plan.archive]<sizes[Asset]&&
         await Task.Run(()=>MatchesBaseline(folder,plan.unchanged)))
       archive=plan.archive;
     }catch(Exception){status.Text="Подготавливаю полную установку…";}
    }
    if(!assets.ContainsKey(archive)||!assets.ContainsKey(archive+".sha256"))
     throw new Exception("В релизе отсутствует архив или SHA-256.");
    string contents=(await ReadAssetText(http,api,assets[archive+".sha256"])).Trim();
    string expected=Regex.Match(contents,@"\A[0-9a-fA-F]{64}(?=\s|$)").Value.ToLowerInvariant();
    if(expected.Length!=64)throw new Exception("Некорректная контрольная сумма.");
    string downloads=Path.Combine(settings,"downloads");
    Directory.CreateDirectory(downloads);
    string partial=Path.Combine(downloads,expected+".part");
    long size=sizes[archive];
    if(size<=0||size>2100000000L)throw new Exception("Некорректный размер архива.");
    using(var output=new FileStream(partial,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.Read)){
     if(output.Length>size)output.SetLength(0);
     if(output.Length<size)await Download(http,api,assets[archive],output,size,archive!=Asset);
    }
    status.Text="Проверяю контрольную сумму…";
    if(await Task.Run(()=>Hash(partial))!=expected){
     File.Delete(partial);
     throw new Exception("SHA-256 архива не совпадает. Запустите загрузку повторно.");
    }
    EnsureGameClosed();
    status.Text="Устанавливаю файлы…";progress.Value=85;
    await Task.Run(()=>Install(partial,folder,tag,archive!=Asset));
    try{File.Delete(partial);}catch(IOException){}
    progress.Value=100;status.Text="Установлена версия "+tag;
   }
  }catch(Exception e){status.Text="Обновление не завершено.";MessageBox.Show(this,"Ошибка: "+e.Message+Environment.NewLine+"Для приватного репозитория нужен токен с доступом Contents: read.","Elven Watcher");}
  finally{Busy(false);}
 }
 sealed class DeltaPlan{
  public string targetTag{get;set;}
  public string archive{get;set;}
  public Dictionary<string,string> unchanged{get;set;}
 }
 static void EnsureGameClosed(){
  if(Process.GetProcessesByName("Elven Watcher").Length>0)
   throw new Exception("Закройте игру перед обновлением.");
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
     if(data.Length+count>2097152)throw new InvalidDataException("Файл обновления слишком велик.");
     data.Write(buffer,0,count);
    }
    return System.Text.Encoding.UTF8.GetString(data.ToArray()).TrimStart('\uFEFF');
   }
  }
 }
 async Task Download(HttpClient http,string api,long id,FileStream output,long size,bool delta){
  long offset=output.Length;
  using(var request=AssetRequest(api,id)){
   if(offset>0)request.Headers.Range=new RangeHeaderValue(offset,null);
   using(var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead)){
    response.EnsureSuccessStatusCode();
    if(response.StatusCode==HttpStatusCode.PartialContent){
     var range=response.Content.Headers.ContentRange;
     if(range==null||range.From!=offset||range.To!=size-1||range.Length!=size)
      throw new IOException("Сервер вернул неверный диапазон загрузки.");
    }else if(response.StatusCode==HttpStatusCode.OK){
     output.SetLength(0);offset=0;
    }else throw new IOException("Неожиданный ответ сервера.");
    output.Position=offset;
    long received=offset;
    var elapsed=Stopwatch.StartNew();
    long lastUpdate=-250;
    using(var input=await response.Content.ReadAsStreamAsync()){
     byte[] buffer=new byte[1048576];int count;
     while((count=await input.ReadAsync(buffer,0,buffer.Length))>0){
      if(received+count>size)throw new IOException("Сервер прислал лишние данные.");
      await output.WriteAsync(buffer,0,count);received+=count;
      if(elapsed.ElapsedMilliseconds-lastUpdate>=250||received==size){
       lastUpdate=elapsed.ElapsedMilliseconds;
       progress.Value=(int)(received*80/size);
       double speed=(received-offset)/1048576d/Math.Max(0.1,elapsed.Elapsed.TotalSeconds);
       status.Text=String.Format("{0} {1:F1} / {2:F1} МиБ   ·   {3:F1} МиБ/с",
        delta?"Обновление":"Загрузка",received/1048576d,size/1048576d,speed);
      }
     }
    }
    if(received!=size)throw new IOException("Загрузка прервалась. При повторе лаунчер продолжит с сохранённого места, если GitHub поддержит запрос диапазона.");
   }
  }
 }
 static void Install(string zip,string folder,string tag,bool delta){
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
    if(!dest.StartsWith(root,StringComparison.OrdinalIgnoreCase)||Path.IsPathRooted(rel)||rel.IndexOf(':')>=0||!seen.Add(dest))throw new Exception("Недопустимый путь архива.");
    for(string p=Path.GetDirectoryName(dest);p!=null&&p.Length>=root.TrimEnd('\\').Length;p=Path.GetDirectoryName(p)){
     if(Directory.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new Exception("Символические ссылки не поддерживаются.");
     if(String.Equals(p,root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))break;
    }
    if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new Exception("Недопустимая ссылка.");
    total+=e.Length;if(total>2500000000L||files.Count>=5000)throw new Exception("Архив слишком велик.");
    files.Add(new KeyValuePair<string,string>(e.FullName,dest));
   }
   if(files.Count==0)throw new InvalidDataException("Пакет пуст.");
   if(!delta&&!files.Exists(x=>x.Value.EndsWith(@"BepInEx\core\BepInEx.dll",StringComparison.OrdinalIgnoreCase)))throw new Exception("Неполный архив.");
   var times=new Dictionary<string,DateTime>(StringComparer.Ordinal);
   var stamp=z.GetEntry("ElvenWatcherMods/file-times.tsv");
   if(stamp!=null){
    if(stamp.Length>2097152)throw new InvalidDataException("Список дат слишком велик.");
    using(var reader=new StreamReader(stamp.Open())){
     string line;
     while((line=reader.ReadLine())!=null){
      int separator=line.IndexOf('\t');long ticks;
      if(separator<1||!Int64.TryParse(line.Substring(0,separator),out ticks))
       throw new InvalidDataException("Некорректная дата файла.");
      times.Add("ElvenWatcherMods/manual/"+line.Substring(separator+1),new DateTime(ticks,DateTimeKind.Utc));
     }
    }
   }
   try{
    foreach(var item in files){
     string dest=item.Value,rel=dest.Substring(root.Length);
     if(File.Exists(dest)&&rel.StartsWith(@"BepInEx\config\",StringComparison.OrdinalIgnoreCase))continue;
     string bak=null;
     if(File.Exists(dest)){bak=Path.Combine(backup,rel);Directory.CreateDirectory(Path.GetDirectoryName(bak));File.Copy(dest,bak,false);File.SetLastWriteTimeUtc(bak,File.GetLastWriteTimeUtc(dest));}
     Directory.CreateDirectory(Path.GetDirectoryName(dest));changed.Add(new KeyValuePair<string,string>(dest,bak));
     using(var input=z.GetEntry(item.Key).Open())using(var output=File.Create(dest))input.CopyTo(output);
     DateTime written;if(times.TryGetValue(item.Key,out written))File.SetLastWriteTimeUtc(dest,written);
    }
    string mark=Path.Combine(folder,@"BepInEx\config\ElvenWatcherMods.version");
    Directory.CreateDirectory(Path.GetDirectoryName(mark));File.WriteAllText(mark,tag);
   }catch{
    for(int i=changed.Count-1;i>=0;i--)try{var c=changed[i];if(c.Value!=null){File.Copy(c.Value,c.Key,true);File.SetLastWriteTimeUtc(c.Key,File.GetLastWriteTimeUtc(c.Value));}else if(File.Exists(c.Key))File.Delete(c.Key);}catch{}
    throw;
   }
  }
 }
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Launcher());}
}