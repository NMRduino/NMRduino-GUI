// NMRduino Windows launcher | GPL-3.0
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyTitle("NMRduino Launcher")]

public class Launcher {
    const string Repo = "NMRduino/NMRduino-GUI";
    const string Releases = "https://github.com/" + Repo + "/releases/download/";
    const string SeedHash = "__SEED_SHA256__";
    static string AppDir = AppDomain.CurrentDomain.BaseDirectory;
    static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NMRduino","Launcher");
    static string Current { get {return Path.Combine(Root,"current.txt");} }
    static string Skip { get {return Path.Combine(Root,"skip.txt");} }
    static string Seed { get {return Path.Combine(AppDir,"nmrduino-3.41-win64.zip");} }
    static readonly Version Baseline = new Version(3,41,0,0);
    static readonly HttpClient Http = new HttpClient { Timeout=TimeSpan.FromSeconds(90) };
    public class Asset { public string name, browser_download_url, digest, state; }
    public class Release { public string tag_name; public bool draft, prerelease; public Asset[] assets; }
    class Package {
        public Version V; public string Tag, FileName, Hash, Url, Sums;
        public bool Local {get{return Url==null;}}
    }
    class Build {
        public Version V; public string Dir;
        public string Exe {get{return Path.Combine(Dir,"nmrduino.exe");}}
        public string Config {get{return Path.Combine(Dir,"_config.ini");}}
    }
    static Version Parse(string tag) {
        Version v;
        if(!Regex.IsMatch(tag??"",@"\Av?\d{1,5}(\.\d{1,5}){1,3}\z") ||
           !Version.TryParse(tag.TrimStart('v'),out v)) return null;
        return new Version(v.Major,v.Minor,Math.Max(v.Build,0),Math.Max(v.Revision,0));
    }
    static string Label(Version v) {return v.ToString(v.Revision!=0?4:v.Build!=0?3:2);}
    static string Read(string path) {return File.Exists(path)?File.ReadAllText(path).Trim():"";}
    static void Write(string path,string text) {
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        File.WriteAllText(tmp,text);
        if(File.Exists(path))File.Replace(tmp,path,null); else File.Move(tmp,path);
    }
    static Build Inspect(string dir) {
        if(String.IsNullOrEmpty(dir)||!Path.IsPathRooted(dir))return null;
        string exe=Path.Combine(dir,"nmrduino.exe");
        if(!File.Exists(exe)||!File.Exists(Path.Combine(dir,"platforms","qwindows.dll")))return null;
        var f=FileVersionInfo.GetVersionInfo(exe);
        if(f.FileMajorPart<3)return null;
        return new Build{Dir=dir,V=new Version(f.FileMajorPart,f.FileMinorPart,f.FileBuildPart,f.FilePrivatePart)};
    }
    static List<Build> Find() {
        var dirs=new List<string>{Read(Current)};
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach(string top in new[]{Root,Path.Combine(local,"Programs","NMRduino"),home,
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Path.Combine(home,"Downloads")}) {
            if(!Directory.Exists(top))continue;
            try {dirs.AddRange(Directory.GetDirectories(top,top==Root||top==Path.Combine(local,"Programs","NMRduino")?"*":"nmrduino*")
                    .Where(x=>!Path.GetFileName(x).StartsWith(".")));}
            catch(IOException){} catch(UnauthorizedAccessException){}
        }
        var result=new List<Build>();
        foreach(string dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase)){
            try {var b=Inspect(dir); if(b!=null)result.Add(b);}catch(Exception){}
        }
        return result;
    }
    static Package Candidate(Release r) {
        Version v=Parse(r.tag_name);
        if(v==null||v<=Baseline||r.draft||r.prerelease||r.assets==null)return null;
        string name="nmrduino-"+r.tag_name.TrimStart('v')+"-win64.zip";
        string prefix=Releases+r.tag_name+"/";
        var zip=r.assets.FirstOrDefault(x=>x.name==name&&x.state=="uploaded"&&x.browser_download_url==prefix+name);
        if(zip==null)return null;
        var sums=r.assets.FirstOrDefault(x=>x.name=="SHA256SUMS.txt"&&x.state=="uploaded"&&x.browser_download_url==prefix+x.name);
        string hash=Regex.IsMatch(zip.digest??"",@"\Asha256:[a-fA-F0-9]{64}\z")?zip.digest.Substring(7):null;
        if(hash==null&&sums==null)return null;
        return new Package{V=v,Tag=r.tag_name,FileName=name,Url=prefix+name,Hash=hash,Sums=sums==null?null:sums.browser_download_url};
    }
    static async Task Fetch(string url,Stream dest,int limit,CancellationToken token) {
        using(var response=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token)){
            response.EnsureSuccessStatusCode();
            if(response.RequestMessage.RequestUri.Scheme!="https")throw new IOException("HTTPS required.");
            using(var src=await response.Content.ReadAsStreamAsync()){
                byte[] buf=new byte[65536]; int n;
                while((n=await src.ReadAsync(buf,0,buf.Length,token))>0){
                    if((limit-=n)<0)throw new IOException("Download exceeds size limit.");
                    dest.Write(buf,0,n);
                }
            }
        }
    }
    static async Task<string> Text(string url,int max,CancellationToken t){
        using(var mem=new MemoryStream()){await Fetch(url,mem,max,t);return Encoding.UTF8.GetString(mem.ToArray());}
    }
    static async Task<Package> Latest(){
        Package best=null;
        using(var t=new CancellationTokenSource(5500)){
            for(int i=1;i<=10;i++){
                string json=await Text("https://api.github.com/repos/"+Repo+"/releases?per_page=100&page="+i,8388608,t.Token);
                var rows=new JavaScriptSerializer{MaxJsonLength=8388608}.Deserialize<Release[]>(json);
                foreach(var r in rows){var p=Candidate(r); if(p!=null&&(best==null||p.V>best.V))best=p;}
                if(rows.Length<100)break;
            }
        }
        return best;
    }
    static string Digest(string f){
        using(var h=SHA256.Create())using(var file=File.OpenRead(f))
            return BitConverter.ToString(h.ComputeHash(file)).Replace("-","").ToLowerInvariant();
    }
    static void Extract(string archive,string dir,Package p){
        if(!String.Equals(Digest(archive),p.Hash,StringComparison.OrdinalIgnoreCase))throw new IOException("SHA-256 verification failed.");
        string prefix=Path.GetFileNameWithoutExtension(p.FileName)+"/";
        long total=0;
        using(var zip=ZipFile.OpenRead(archive)){
            if(zip.Entries.Count>512)throw new IOException("Too many files.");
            foreach(var e in zip.Entries){
                string n=e.FullName.Replace('\\','/');
                if(!n.StartsWith(prefix,StringComparison.Ordinal))throw new IOException("Unexpected ZIP folder.");
                n=n.Substring(prefix.Length);
                if(n.EndsWith("/")||n=="")continue;
                if(n.Split('/').Any(s=>!Regex.IsMatch(s,@"\A[A-Za-z0-9_+-][A-Za-z0-9_+. -]*\z")||s.EndsWith(".")||s.EndsWith(" ")||
                    Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))||
                    n.EndsWith(".ini",StringComparison.OrdinalIgnoreCase))throw new IOException("Unexpected ZIP entry.");
                if(e.Length<0||e.Length>256000000-total)throw new IOException("Archive exceeds size limit.");
                total+=e.Length;
                string file=Path.Combine(dir,n);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using(var input=e.Open())using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write)){
                    byte[] buf=new byte[65536]; int count;long left=e.Length;
                    while((count=input.Read(buf,0,buf.Length))>0){
                        if((left-=count)<0)throw new IOException("Invalid ZIP size.");
                        output.Write(buf,0,count);
                    }
                    if(left!=0)throw new IOException("Incomplete archive.");
                }
            }
        }
        Build b=Inspect(dir);
        if(b==null||b.V!=p.V)throw new IOException("GUI version or Windows plugin mismatch.");
        using(var reader=new BinaryReader(File.OpenRead(b.Exe))){
            reader.BaseStream.Position=60;int offset=reader.ReadInt32();reader.BaseStream.Position=offset;
            if(reader.ReadUInt32()!=0x4550||reader.ReadUInt16()!=0x8664)throw new IOException("Expected an x64 executable.");
        }
    }
    static Package SeedPackage(){
        return new Package{V=Baseline,Hash=SeedHash,FileName=Path.GetFileName(Seed)};
    }
    static async Task<Build> Install(Package p,Build old){
        string stage=Path.Combine(Root,".stage-"+Guid.NewGuid().ToString("N"));
        string dir=Path.Combine(stage,"payload");
        Directory.CreateDirectory(dir);
        try{
            string z=Seed;
            if(!p.Local){
                z=Path.Combine(stage,"update.zip");
                using(var t=new CancellationTokenSource(90000)){
                    if(p.Hash==null){
                        string sums=await Text(p.Sums,65536,t.Token);
                        var m=Regex.Match(sums,@"(?m)^([a-fA-F0-9]{64})[ \t]+\*?"+Regex.Escape(p.FileName)+@"\r?$");
                        if(!m.Success)throw new IOException("Missing Windows checksum.");
                        p.Hash=m.Groups[1].Value;
                    }
                    using(var f=File.Create(z))await Fetch(p.Url,f,96000000,t.Token);
                }
            }
            await Task.Run(()=>Extract(z,dir,p));
            if(Running())throw new IOException("Close the GUI before changing versions.");
            if(old!=null&&File.Exists(old.Config))File.Copy(old.Config,Path.Combine(dir,"_config.ini"));
            string dest=Path.Combine(Root,"GUI-"+Label(p.V));
            if(Directory.Exists(dest))dest+="-"+Guid.NewGuid().ToString("N").Substring(0,8);
            Directory.Move(dir,dest);
            return Inspect(dest);
        }finally{try{Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    static bool Running(){
        var procs=Process.GetProcessesByName("nmrduino");
        foreach(var p in procs)p.Dispose();
        return procs.Length!=0;
    }
    static Window W;
    static StackPanel Actions;
    static bool Locked;
    static Build selected;
    static List<Build> builds;
    static Package latest;
    static bool offline;
    static T Get<T>(string name) where T:class {return (T)W.FindName(name);}
    static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    static void LoadWindow(){
        using(var x=Resource("Window.xaml"))W=(Window)XamlReader.Load(x);
        var img=new BitmapImage();
        using(var s=Resource("logo.png")){img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=s;img.EndInit();}
        Get<Image>("Logo").Source=img;
        using(var s=Resource("icon.ico"))W.Icon=BitmapFrame.Create(s,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        Actions=Get<StackPanel>("Actions");
        Get<Grid>("Heading").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)W.DragMove();};
        Get<Button>("CloseButton").Click+=(s,e)=>W.Close();
        W.KeyDown+=(s,e)=>{if(e.Key==Key.Escape)W.Close();};
        W.Closing+=(s,e)=>{if(Locked)e.Cancel=true;};
    }
    static void Page(string title,string text,bool busy=false){
        Actions.Children.Clear();
        Get<TextBlock>("TitleText").Text=title;
        Get<TextBlock>("Detail").Text=text;
        Get<ProgressBar>("Bar").Visibility=busy?Visibility.Visible:Visibility.Collapsed;
        Get<Button>("CloseButton").IsEnabled=!Locked;
    }
    static void ButtonFor(string label,Action action,bool primary=false){
        var b=new Button{Content=label,IsDefault=primary};
        if(primary){
            b.Background=new SolidColorBrush(Color.FromRgb(170,206,255));
            b.BorderBrush=b.Background;b.Foreground=new SolidColorBrush(Color.FromRgb(16,29,50));
            b.FontWeight=FontWeights.SemiBold;
        }
        b.Click+=(s,e)=>{try{action();}catch(Exception err){Error(err);}};
        Actions.Children.Add(b);
    }
    static void Error(Exception err){
        Locked=false;
        Page("Could not open NMRduino",err.Message);
        if(selected!=null)ButtonFor("Open "+Label(selected.V),()=>Open(selected));
        if(selected==null&&latest!=null&&!latest.Local)ButtonFor("Install 3.41 offline",()=>Update(SeedPackage()));
        ButtonFor("Manage versions",Manage);
    }
    static async void Open(Build b){
        try{
            if(Running()){AlreadyOpen();return;}
            Locked=true;Page("Opening GUI "+Label(b.V),"Checking startup…",true);
            using(var proc=Process.Start(new ProcessStartInfo(b.Exe){WorkingDirectory=b.Dir,UseShellExecute=false})){
                bool ready=await Task.Run(()=>{
                    for(int i=0;i<100;i++){
                        if(proc.WaitForExit(150))return false;
                        proc.Refresh();
                        if(proc.MainWindowHandle!=IntPtr.Zero&&i>=9)return true;
                    }
                    return false;
                });
                if(!ready)throw new IOException("Startup was not confirmed. The previous selection is unchanged. Check for an open GUI before retrying.");
            }
            Write(Current,b.Dir);
            Locked=false;W.Close();
        }catch(Exception e){Error(e);}
    }
    static async void Update(Package p){
        try{
            if(Running()){AlreadyOpen();return;}
            Locked=true;
            Page("Installing GUI "+Label(p.V),p.Local?"Checking the bundled Windows files…":"Downloading and verifying the Windows files…",true);
            var b=await Install(p,selected);
            Open(b);
        }catch(Exception e){Error(e);}
    }
    static void AlreadyOpen(){
        Locked=false;
        Page("NMRduino is already open","Finish the current experiment and close the GUI before changing versions.");
        ButtonFor("Close launcher",()=>W.Close(),true);
    }
    static void Browse(){
        var picker=new Microsoft.Win32.OpenFileDialog{Title="Choose an existing NMRduino GUI",Filter="NMRduino GUI|nmrduino.exe"};
        if(picker.ShowDialog(W)!=true)return;
        if(!Path.GetFileName(picker.FileName).Equals("nmrduino.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose nmrduino.exe.");
        var b=Inspect(Path.GetDirectoryName(picker.FileName));
        if(b==null)throw new IOException("Select a complete extracted distribution with the Windows platform plugin.");
        selected=b;Manage();
    }
    static void Manage(){
        Page("GUI versions",selected==null?"Choose an installation or locate your own copy.":"Selected   "+Label(selected.V)+"\n"+selected.Dir);
        var found=Find();
        if(selected!=null&&!found.Any(b=>b.Dir==selected.Dir))found.Insert(0,selected);
        if(found.Count>0){
            var box=new ComboBox{Margin=new Thickness(0,8,0,3),FontSize=14,Padding=new Thickness(6),MaxDropDownHeight=180};
            foreach(var b in found)box.Items.Add(new ComboBoxItem{Content=Label(b.V)+"   "+Path.GetFileName(b.Dir),ToolTip=b.Dir});
            box.SelectedIndex=Math.Max(0,found.FindIndex(b=>selected!=null&&b.Dir==selected.Dir));
            box.SelectionChanged+=(s,e)=>{if(box.SelectedIndex>=0){selected=found[box.SelectedIndex];Get<TextBlock>("Detail").Text="Selected   "+Label(selected.V)+"\n"+selected.Dir;}};
            Actions.Children.Add(box);
            ButtonFor("Use selected version",()=>Open(found[box.SelectedIndex]),true);
        }
        if(latest!=null&&!found.Any(b=>b.V==latest.V))
            ButtonFor("Install and open "+Label(latest.V),()=>Update(latest),found.Count==0);
        ButtonFor("Locate another installation…",Browse);
        if(Read(Skip)!="")ButtonFor("Restore update reminders",()=>{Write(Skip,"");Manage();});
    }
    static async void Start(bool manage){
        try{
            if(Running()){AlreadyOpen();return;}
            Page("Checking for updates","Looking for installed and available Windows versions…",true);
            Directory.CreateDirectory(Root);
            builds=Find();
            selected=builds.FirstOrDefault(b=>b.Dir==Read(Current))??builds.OrderByDescending(b=>b.V).FirstOrDefault();
            try{latest=await Latest();}catch(Exception){offline=true;}
            if(!W.IsVisible)return;
            if(latest==null)latest=SeedPackage();
            if(manage){Manage();return;}
            if(selected==null){
                Page("Install GUI "+Label(latest.V),latest.Local?"The bundled Windows version is ready to install. You can also select an existing copy.":"Download the latest Windows version or use the bundled offline copy.");
                ButtonFor("Install and open "+Label(latest.V),()=>Update(latest),true);
                if(!latest.Local)ButtonFor("Install 3.41 offline",()=>Update(SeedPackage()));
                ButtonFor("Locate an existing installation…",Browse);
                return;
            }
            bool known=Read(Current)==selected.Dir;
            if(known&&(offline||latest.V<=selected.V||Parse(Read(Skip))==latest.V)){Open(selected);return;}
            if(!offline&&latest.V>selected.V&&Parse(Read(Skip))!=latest.V){
                string note=File.Exists(selected.Config)?" Your portable settings will be copied.":"";
                if(!known)note+="\n"+selected.Dir;
                Page("GUI "+Label(latest.V)+" is available","Installed version   "+Label(selected.V)+"\nYour current version will remain available."+note);
                var existing=builds.FirstOrDefault(b=>b.V==latest.V);
                if(existing!=null)ButtonFor("Open "+Label(existing.V),()=>Open(existing),true);
                else ButtonFor("Update and open",()=>Update(latest),true);
                ButtonFor("Open installed version",()=>Open(selected));
                ButtonFor("Skip this version",()=>{Write(Skip,Label(latest.V));Open(selected);});
            }else{
                Page("GUI "+Label(selected.V)+" found",(offline?"Update check unavailable.\n":"")+selected.Dir);
                ButtonFor("Open installed version",()=>Open(selected),true);
            }
            ButtonFor("Manage versions",Manage);
        }catch(Exception e){Error(e);}
    }
    static void Check(bool ok,string name){
        if(!ok)throw new InvalidDataException(name);
    }
    static void SelfTest(){
        Root=Path.Combine(Path.GetTempPath(),"NMRduino-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        try{
            Check(Parse("3.41")>Parse("3.39")&&Parse("3.41.1")>Baseline&&Parse("windows-launcher-v1")==null,"Tag selection");
            Asset a=new Asset{name="nmrduino-3.42-win64.zip",browser_download_url=Releases+"3.42/nmrduino-3.42-win64.zip",state="uploaded",digest="sha256:"+SeedHash};
            var r=new Release{tag_name="3.42",assets=new Asset[]{a}};
            Check(Candidate(r)!=null,"Eligible release");
            r.prerelease=true;Check(Candidate(r)==null,"Preview exclusion");
            r.prerelease=false;r.assets=new Asset[0];Check(Candidate(r)==null,"Source only");
            var p=SeedPackage();
            string dir=Path.Combine(Root,"test");
            Extract(Seed,dir,p);
            Check(Inspect(dir).V==Baseline,"Executable version");
            Write(Current,"original");Write(Current,dir);
            bool rejected=false;p.Hash=new string('0',64);
            try{Extract(Seed,Path.Combine(Root,"bad"),p);}catch(IOException){rejected=true;}
            Check(rejected&&Read(Current)==dir,"Failed update retains selection");
            string bad=Path.Combine(Root,"unsafe.zip");
            using(var zip=ZipFile.Open(bad,ZipArchiveMode.Create))zip.CreateEntry("nmrduino-3.41-win64/../escape.txt");
            p.Hash=Digest(bad);rejected=false;
            try{Extract(bad,Path.Combine(Root,"bad"),p);}catch(IOException){rejected=true;}
            Check(rejected&&!File.Exists(Path.Combine(Root,"escape.txt")),"Path traversal");
            Page("Test","No changes to installed versions.");ButtonFor("Close",()=>W.Close(),true);
            W.Measure(new Size(482,800));
        }finally{Directory.Delete(Root,true);}
    }
    [STAThread]
    public static int Main(string[] args){
        bool test=args.Contains("--test");
        try{
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("NMRduino-Windows-Launcher/1.0");
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            var app=new Application();
            LoadWindow();
            if(test){SelfTest();File.WriteAllText("Test.txt","PASS - version rules, archive, state, checksum, extraction guard and window resources.");return 0;}
            if(args.Contains("--preview")){Preview();return app.Run(W);}
            bool first;
            using(var gate=new Mutex(true,@"Local\NMRduino.WindowsLauncher",out first)){
                if(!first)return 0;
                W.ContentRendered+=(s,e)=>{if(!started){started=true;Start(args.Contains("--manage"));}};
                return app.Run(W);
            }
        }catch(Exception e){
            if(test)File.WriteAllText("Test.txt",e.ToString());
            else MessageBox.Show(e.Message,"NMRduino");
            return 1;
        }
    }
    static bool started=false;
    static void Preview(){
        Page("GUI 3.42 is available","Installed version   3.41\nYour current version will remain available.");
        ButtonFor("Update and open",()=>W.Close(),true);
        ButtonFor("Open installed version",()=>W.Close());
        ButtonFor("Skip this version",()=>W.Close());
        ButtonFor("Manage versions",()=>W.Close());
    }
}
