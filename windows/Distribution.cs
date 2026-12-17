using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Hud {
 static readonly string InstallRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Aether HUD");
 static string ActiveWatcherExecutable(){
  string running=Application.ExecutablePath;
  string versions=Path.Combine(InstallRoot,"versions")+Path.DirectorySeparatorChar;
  if(!running.StartsWith(versions,StringComparison.OrdinalIgnoreCase))return running;
  try{
   string marker=Path.Combine(InstallRoot,"current-version.txt");
   if(!File.Exists(marker)||new FileInfo(marker).Length>96)return running;
   string version=File.ReadAllText(marker).Trim();
   if(!Regex.IsMatch(version,@"\A[0-9]+\.[0-9]+\.[0-9]+-[0-9a-f]{8}\z"))return running;
   string path=Path.Combine(versions,version,"AetherFlow.exe");
   return File.Exists(path)?path:running;
  }catch(IOException){return running;}catch(UnauthorizedAccessException){return running;}
 }
 internal static string DataDirectory(){
  string directory=AppDomain.CurrentDomain.BaseDirectory;
  string versions=Path.Combine(InstallRoot,"versions")+Path.DirectorySeparatorChar;
  if(!directory.StartsWith(versions,StringComparison.OrdinalIgnoreCase))return directory;
  string data=Path.Combine(InstallRoot,"settings");
  Directory.CreateDirectory(data);
  return data;
 }
 static string InstalledVersion(){
  return typeof(Hud).Assembly.GetName().Version.ToString(3);
 }
 async void CheckForUpdates(Button item){
  item.Enabled=false;
  try{
   string current=InstalledVersion();
   var update=await Task.Run(()=>FindUpdate(current));
   if(IsDisposed||Disposing||item.IsDisposed)return;
   if(update==null){MessageBox.Show("No newer compatible Windows installer found.","Aether HUD");return;}
   if(MessageBox.Show("Download and open the verified Aether HUD "+update.Tag+" installer?",
       "Aether HUD update",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   string setup=await Task.Run(()=>DownloadUpdate(update));
   if(IsDisposed||Disposing)return;
   Process.Start(new ProcessStartInfo(setup){UseShellExecute=true});
  }catch(Exception e){
   if(!IsDisposed&&!Disposing)MessageBox.Show("Could not check or install updates.\n"+e.Message,"Aether HUD");
  }finally{if(!item.IsDisposed)item.Enabled=true;}
 }
 const string ReleaseRoot="https://github.com/Samriel1012/Aether-HUD/releases/download/";
 sealed class UpdateAsset{
  public string Tag,Url,Digest;
  public long Size;
 }
 public sealed class ReleaseInfo{
  public string tag_name {get;set;}
  public bool draft {get;set;}
  public ReleaseAsset[] assets {get;set;}
 }
 public sealed class ReleaseAsset{
  public string name {get;set;}
  public string state {get;set;}
  public string digest {get;set;}
  public string browser_download_url {get;set;}
  public long size {get;set;}
 }
 static readonly Regex ReleaseTag=new Regex(@"\Av(?<version>[0-9]+\.[0-9]+\.[0-9]+)(?:-beta(?:\.[0-9]+)?)?\z");
 static HttpWebRequest Request(string url){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  var request=(HttpWebRequest)WebRequest.Create(url);
  request.UserAgent="Aether-HUD";
  request.Timeout=12000;
  request.ReadWriteTimeout=12000;
  return request;
 }
 static UpdateAsset FindUpdate(string installed){
  var request=Request("https://api.github.com/repos/Samriel1012/Aether-HUD/releases?per_page=30");
  request.Accept="application/vnd.github+json";
  using(var response=request.GetResponse())
  using(var stream=new StreamReader(response.GetResponseStream())){
   return SelectUpdate(stream.ReadToEnd(),installed);
  }
 }
 static UpdateAsset SelectUpdate(string json,string installed){
   var releases=new JavaScriptSerializer().Deserialize<ReleaseInfo[]>(json);
   Version bestVersion;
   if(!Version.TryParse(installed,out bestVersion))throw new InvalidDataException("Invalid installed version.");
   UpdateAsset best=null;
   foreach(var release in releases){
    var match=ReleaseTag.Match(release.tag_name??"");
    Version version;
    if(release.draft||!match.Success||!Version.TryParse(match.Groups["version"].Value,out version)||version<=bestVersion)continue;
    var name="Aether-HUD-v"+version+"-Windows-Setup-x64.exe";
    var url=ReleaseRoot+release.tag_name+"/"+name;
    var asset=(release.assets??new ReleaseAsset[0]).FirstOrDefault(a=>a.name==name&&a.state=="uploaded"
        &&a.browser_download_url==url&&a.size>0&&a.size<=32*1024*1024&&Regex.IsMatch(a.digest??"",@"\Asha256:[a-fA-F0-9]{64}\z"));
    if(asset==null)continue;
    bestVersion=version;
    best=new UpdateAsset{Tag=release.tag_name,Url=url,Digest=asset.digest.Substring(7),Size=asset.size};
   }
   return best;
 }
 static void CheckUpdateSelection(){
  var release=new ReleaseInfo{
   tag_name="v1.2.3-beta",
   assets=new[]{new ReleaseAsset{
    name="Aether-HUD-v1.2.3-Windows-Setup-x64.exe",state="uploaded",size=1024,
    digest="sha256:"+new string('a',64),
    browser_download_url=ReleaseRoot+"v1.2.3-beta/Aether-HUD-v1.2.3-Windows-Setup-x64.exe"
   }}
  };
  var serializer=new JavaScriptSerializer();
  string json=serializer.Serialize(new[]{release});
  if(SelectUpdate(json,"1.2.2")==null||SelectUpdate(json,"1.2.3")!=null)
   throw new InvalidDataException("Windows update version check failed.");
  release.assets[0].digest=null;
  if(SelectUpdate(serializer.Serialize(new[]{release}),"1.2.2")!=null)
   throw new InvalidDataException("Windows update accepted an asset without a checksum.");
  Console.WriteLine("Windows update selection checks passed. Aether HUD v"+InstalledVersion());
 }
 static string DownloadUpdate(UpdateAsset asset){
  string folder=Path.Combine(InstallRoot,"updates",Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  string setup=Path.Combine(folder,"AetherSetup.exe");
  try{
   using(var response=(HttpWebResponse)Request(asset.Url).GetResponse())
   using(var input=response.GetResponseStream())
   using(var output=new FileStream(setup,FileMode.CreateNew,FileAccess.Write)){
    if(response.ResponseUri.Scheme!="https")throw new InvalidDataException("The update was redirected away from HTTPS.");
    var buffer=new byte[64*1024];
    int count;
    long total=0;
    while((count=input.Read(buffer,0,buffer.Length))>0){
     total+=count;
     if(total>asset.Size)throw new InvalidDataException("Update size mismatch.");
     output.Write(buffer,0,count);
    }
    if(total!=asset.Size)throw new InvalidDataException("Incomplete update.");
   }
   using(var hash=SHA256.Create())
   using(var file=File.OpenRead(setup)){
    string digest=BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");
    if(!digest.Equals(asset.Digest,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("GitHub checksum mismatch.");
   }
   return setup;
  }catch{
   if(File.Exists(setup))File.Delete(setup);
   throw;
  }
 }
}
