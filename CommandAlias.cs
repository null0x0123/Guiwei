using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Guiwei
{
    // This machine-specific preference is separate from saved desktop layouts.
    internal sealed class AliasOptions
    {
        internal string Name="gw", Undo="", Save="", Target="", Hash="";
        internal bool Instant, AddedPath;
        internal string[] Names
        {
            get { return (Name+","+Undo+","+Save).Split(new[]{','},StringSplitOptions.RemoveEmptyEntries); }
        }
        internal string[] Lines()
        {
            return new[]{"Guiwei3",Name,Target,Instant?"1":"0",Hash,AddedPath?"1":"0",Undo,Save};
        }
        internal static AliasOptions Parse(string restore,string undo,string save,bool validate)
        {
            var groups=new AliasOptions{
                Name=CommandAlias.Normalize(restore,validate),
                Undo=CommandAlias.Normalize(undo,validate),
                Save=CommandAlias.Normalize(save,validate)
            };
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in groups.Names)
                if (!seen.Add(name)) throw new ArgumentException("「"+name+"」不能同时用于多个操作，请为不同操作设置不同的名称。");
            return groups;
        }
        internal bool Enabled { get { return Hash.Length != 0; } }
    }

    internal sealed class CommandAlias
    {
        private readonly string root, folder, config, target;
        private readonly Func<string> readPath;
        private readonly Action<string> writePath;
        private const string Reserved = " con prn aux nul clock console guiwei cd chdir cmd call dir copy del erase type echo exit for goto if md mkdir move path pause popd pushd rd ren rename rmdir set start time title ver vol color date cls assoc break endlocal setlocal shift prompt verify mklink ftype rem more ls pwd cat cp mv rm ps ni ri sl gl gc dir history jobs help clear alias man sleep sort select where write curl wget diff tee sc foreach count gci get command test ";
        // Built-in names are checked even if the current process was not started by a shell.
        private const string PowerShellNames =
            " ac asnp cat cd cfs chdir clc clear clhy cli clp cls clv cnsn compare copy cp cpi cpp curl cvpa dbp del diff dir dnsn ebp echo epal epcsv epsn erase etsn exsn fc fhx fl foreach ft fw gal gbp gc gci gcm gcs gdr gerr ghy gi gjb gl gm gmo gp gps gpv group gsn gsnp gsv gu gv gwmi history icm iex ihy ii ipal ipcsv ipmo ipsn irm ise iwmi iwr kill lp ls man md measure mi mount move mp mv nal ndr ni nmo npssc nsn nv ogv oh popd ps pushd pwd rbp rcjb rcsn rd rdr ren ri rjb rm rmdir rmo rni rnp rp rsn rsnp rujb rv rvpa rwmi sajb sal saps sasv sbp sc select set shcm si sl sleep sls sort sp spjb spps spsv start sujb sv swmi tee trcm type wget where wjb write cd.. switch while do function filter return trap finally throw try catch class enum using param begin end process exit default else elseif in data until dynamicparam continue powershell pwsh ping ipconfig explorer taskkill tasklist notepad regedit winver whoami wmic net netsh shutdown format find findstr ";
        private const string ShellVerbs =
            " add clear close copy enter exit find format get hide join lock move new open optimize pop push redo remove rename reset resize search select set show skip split step switch undo unlock watch connect disconnect read receive send write out export import update test convert convertfrom convertto group measure compare limit sort start stop enable disable restart resume suspend invoke complete register unregister wait resolve save install uninstall publish expand protect unprotect backup checkpoint restore debug trace use run assert approve deny confirm grant revoke request initialize mount dismount repair sync checkpoint ";
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        internal CommandAlias(string app) : this(app, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GuiweiDesktop"),
            ReadUserPath, WriteUserPath) {}

        internal CommandAlias(string app, string baseFolder, Func<string> read, Action<string> write)
        {
            target = app;
            root = baseFolder;
            folder = Path.Combine(root, "Commands");
            config = Path.Combine(root, "command.v1");
            readPath = read;
            writePath = write;
        }

        private static bool SafeName(string name)
        {
            return !string.IsNullOrEmpty(name) && Regex.IsMatch(name,@"\A[A-Za-z\u4e00-\u9fff][A-Za-z0-9_\-\u4e00-\u9fff]{0,23}\z")
                && !Regex.IsMatch(name.ToLowerInvariant(),@"^(con|prn|aux|nul|com[0-9]|lpt[0-9])$");
        }

        internal static bool ValidName(string name)
        {
            if (!SafeName(name)) return false;
            string lower = name.ToLowerInvariant();
            string word = " " + lower + " ";
            int dash = lower.IndexOf('-');
            return !Reserved.Contains(word) && !PowerShellNames.Contains(word) &&
                !(dash > 0 && ShellVerbs.Contains(" " + lower.Substring(0,dash) + " "));
        }

        internal static string Normalize(string text, bool validate)
        {
            var names = (text ?? "").Split(new[]{',','，','、',';','；',' ','\t'},StringSplitOptions.RemoveEmptyEntries);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                if (!SafeName(name)) throw new ArgumentException("「"+name+"」不可用。以字母或汉字开头，单个名称限 24 字，可用数字、横线、下划线。");
                if (validate && !ValidName(name)) throw new ArgumentException("「"+name+"」是系统或终端保留命令，请换个名称。");
                if (!seen.Add(name)) throw new ArgumentException("「"+name+"」重复了，命令名不区分大小写。");
            }
            return string.Join(",",names);
        }

        internal AliasOptions Load()
        {
            if (!File.Exists(config)) return new AliasOptions();
            var d = File.ReadAllLines(config,Utf8);
            bool legacy=d.Length==6 && (d[0]=="Guiwei1" || d[0]=="Guiwei2");
            if ((!legacy && (d.Length!=8 || d[0]!="Guiwei3")) ||
                (d[4].Length!=0 && !Regex.IsMatch(d[4],@"\A[0-9A-F]{64}\z")))
                throw new InvalidDataException("命令配置无效，已保留原文件。");
            var options=AliasOptions.Parse(d[1],legacy?"":d[6],legacy?"":d[7],false);
            options.Target=d[2];
            options.Instant=d[3]=="1";
            options.Hash=d[4];
            options.AddedPath=d[5]=="1";
            if (options.Enabled && options.Names.Length==0) throw new InvalidDataException("已启用的命令配置为空。");
            return options;
        }

        private static bool Same(string a,string b) { return string.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
        private bool IsFolder(string entry)
        {
            return Same(Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"')).TrimEnd('\\'),folder);
        }
        private static string Digest(byte[] data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }

        private static byte[] Payload()
        {
            using (var data = typeof(CommandAlias).Assembly.GetManifestResourceStream("Guiwei.Launcher"))
            using (var memory = new MemoryStream())
            {
                if (data == null) throw new IOException("当前版本缺少命令组件。");
                data.CopyTo(memory);
                return memory.ToArray();
            }
        }

        private void CheckConflicts(string[] names, string userPath)
        {
            var paths = userPath + ";" + Environment.GetEnvironmentVariable("PATH") + ";" +
                Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine) + ";" +
                Environment.SystemDirectory + ";" + Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var exts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var ext in (".exe;.com;.bat;.cmd;.ps1;.vbs;.js;.wsf;.msc;.cpl;"+Environment.GetEnvironmentVariable("PATHEXT")).Split(';'))
                if (Regex.IsMatch(ext,@"^\.[A-Za-z0-9]+$")) exts.Add(ext);
            var searched=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                string key=@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+name+".exe";
                using (var local=Registry.CurrentUser.OpenSubKey(key))
                using (var system=Registry.LocalMachine.OpenSubKey(key))
                    if (local!=null || system!=null) throw new InvalidOperationException("「"+name+"」已有同名应用，请换个名称。");
            }
            foreach (string part in paths.Split(';'))
            {
                string dir = Environment.ExpandEnvironmentVariables(part.Trim().Trim('"'));
                if (dir.Length == 0 || IsFolder(dir) || dir.StartsWith(@"\\") ||
                    dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0 || !searched.Add(dir) || !Directory.Exists(dir)) continue;
                foreach (string name in names)
                    foreach (string ext in exts)
                        if (File.Exists(Path.Combine(dir,name+ext)))
                            throw new InvalidOperationException("「"+name+"」已有同名命令，请换个名称。");
            }
        }

        private static void CreateFile(string path, byte[] bytes)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                stream.Write(bytes,0,bytes.Length);
        }

        private static void SaveConfig(string path, string[] lines)
        {
            string stage = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllLines(stage,lines,Utf8);
                if (File.Exists(path)) File.Replace(stage,path,null);
                else File.Move(stage,path);
            }
            finally { if (File.Exists(stage)) File.Delete(stage); }
        }

        private void CheckFolder()
        {
            if (folder.Contains(";")) throw new IOException("命令目录含分号，无法加入 PATH。");
            foreach (string path in new[]{root,folder,config})
                if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint)!=0)
                    throw new IOException("命令路径指向其他位置，已取消修改。");
        }

        private Dictionary<string,byte[]> Owned(AliasOptions old)
        {
            var owned = new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            if (!old.Enabled) return owned;
            if (!Same(target,old.Target)) throw new IOException("此命令由另一份归位管理，请先在原程序停用。");
            foreach (string name in old.Names)
            {
                string path=Path.Combine(folder,name+".exe");
                if (!File.Exists(path)) continue;
                var info=new FileInfo(path);
                byte[] bytes;
                if (info.Length>1048576 || (info.Attributes & FileAttributes.ReparsePoint)!=0 ||
                    Digest(bytes=File.ReadAllBytes(path))!=old.Hash)
                    throw new IOException("「"+name+"」的文件已被更改，已保留原文件。");
                owned.Add(path,bytes);
            }
            return owned;
        }

        // The installer upgrades all previously owned launchers in its rollback transaction.
        internal void Upgrade(Action<string,byte[]> replace)
        {
            if (!File.Exists(config)) return;
            CheckFolder();
            var old=Load();
            if (!old.Enabled || !Same(target,old.Target)) return;
            var files=Owned(old);
            byte[] bytes=Payload();
            string hash=Digest(bytes);
            if (old.Hash==hash) return;
            // Never add aliases on upgrade. The installer updates only existing owned entries.
            foreach (var file in files.Keys) replace(file,bytes);
            old.Hash=hash;
            replace(config,Utf8.GetBytes(string.Join(Environment.NewLine,old.Lines())+Environment.NewLine));
        }

        internal void Set(string name, string undo, string save, bool enabled, bool instant)
        {
            CheckFolder();
            var old=Load();
            var next=AliasOptions.Parse(name,undo,save,enabled || name!=old.Name || undo!=old.Undo || save!=old.Save);
            string[] names=next.Names;
            if (enabled && names.Length==0) throw new ArgumentException("请至少保留一个命令，或关闭命令行功能。");
            var previous=Owned(old);
            string pathBefore=readPath()??"";
            string pathAfter=pathBefore;
            bool owned=old.AddedPath;
            var wanted=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (enabled)
            {
                CheckConflicts(names,pathBefore);
                foreach (string item in names) wanted.Add(Path.Combine(folder,item+".exe"));
                if (Directory.Exists(folder))
                    foreach (string path in Directory.GetFileSystemEntries(folder))
                        if (!previous.ContainsKey(path)) throw new IOException("命令目录有其他文件，已取消修改。");
                if (!Array.Exists(pathBefore.Split(';'), IsFolder))
                {
                    pathAfter = pathBefore.Length==0 ? folder : pathBefore + ";" + folder;
                    owned = true;
                }
            }
            else if (owned)
            {
                var parts = new List<string>(pathBefore.Split(';'));
                int index = parts.FindLastIndex(p=>Same(p,folder));
                if (index>=0) parts.RemoveAt(index);
                pathAfter = string.Join(";",parts.ToArray());
                owned = false;
            }

            byte[] payload=enabled?Payload():null;
            string hash=enabled?Digest(payload):"";
            var added=new List<string>();
            var removed=new List<string>();
            bool changed=false;
            Directory.CreateDirectory(root);
            try
            {
                if (enabled) Directory.CreateDirectory(folder);
                foreach (var file in previous.Keys)
                    if (!wanted.Contains(file) || hash!=old.Hash) { File.Delete(file); removed.Add(file); }
                foreach (var file in wanted)
                    if (!previous.ContainsKey(file) || hash!=old.Hash) { CreateFile(file,payload); added.Add(file); }
                if (pathBefore != pathAfter)
                {
                    if ((readPath() ?? "") != pathBefore) throw new IOException("PATH 正在被其他程序修改，请重试。");
                    writePath(pathAfter);
                    changed=true;
                }
                next.Target=target;
                next.Instant=instant;
                next.Hash=hash;
                next.AddedPath=owned;
                SaveConfig(config,next.Lines());
            }
            catch
            {
                if (changed && readPath()==pathAfter) writePath(pathBefore);
                foreach (var file in added)
                    if (File.Exists(file) && Digest(File.ReadAllBytes(file))==hash) File.Delete(file);
                foreach (var file in removed)
                    if (!File.Exists(file)) CreateFile(file,previous[file]);
                throw;
            }
        }

        internal void Uninstall()
        {
            if (!File.Exists(config)) return;
            CheckFolder();
            var old=Load();
            if (!Same(old.Target,target)) return;
            if (old.Enabled) Set(old.Name,old.Undo,old.Save,false,old.Instant);
            File.Delete(config);
            if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length==0) Directory.Delete(folder,false);
        }

        private static string ReadUserPath()
        {
            using (var key=Registry.CurrentUser.OpenSubKey("Environment"))
                return key == null ? "" : (string)key.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames);
        }

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr param,string text,uint flags,uint timeout,out IntPtr result);

        private static void WriteUserPath(string path)
        {
            using (var key=Registry.CurrentUser.CreateSubKey("Environment"))
            {
                var kind=key.GetValue("Path",null,RegistryValueOptions.DoNotExpandEnvironmentNames)==null ?
                    RegistryValueKind.ExpandString : key.GetValueKind("Path");
                if (kind!=RegistryValueKind.String && kind!=RegistryValueKind.ExpandString)
                    throw new IOException("无法安全修改现有 PATH。");
                if (path.Length==0) key.DeleteValue("Path",false);
                else key.SetValue("Path",path,kind);
            }
            // Do not stall the WPF dispatcher waiting for unrelated windows to respond.
            System.Threading.ThreadPool.QueueUserWorkItem(delegate {
                IntPtr unused;
                SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,"Environment",2,200,out unused);
            });
        }
    }
}
