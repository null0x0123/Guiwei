using System;
using System.IO;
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
        internal string Name = "gw", Target = "", Hash = "";
        internal bool Instant, AddedPath;
        internal bool Enabled { get { return Hash.Length != 0; } }
    }

    internal sealed class CommandAlias
    {
        private readonly string root, folder, config, target;
        private readonly Func<string> readPath;
        private readonly Action<string> writePath;
        private const string Reserved = " con prn aux nul clock console guiwei cd chdir cmd call dir copy del erase type echo exit for goto if md mkdir move path pause popd pushd rd ren rename rmdir set start time title ver vol color date cls assoc break endlocal setlocal shift prompt verify mklink ftype rem more ls pwd cat cp mv rm ps ni ri sl gl gc dir history jobs help clear alias man sleep sort select where write curl wget diff tee sc foreach count gci get command test ";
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

        internal static bool ValidName(string name)
        {
            if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"\A[A-Za-z\u4e00-\u9fff][A-Za-z0-9_\-\u4e00-\u9fff]{0,23}\z"))
                return false;
            string lower = name.ToLowerInvariant();
            return !Reserved.Contains(" " + lower + " ") && !Regex.IsMatch(lower, @"^(com|lpt)[0-9]$");
        }

        internal AliasOptions Load()
        {
            if (!File.Exists(config)) return new AliasOptions();
            var d = File.ReadAllLines(config,Utf8);
            if (d.Length != 6 || d[0] != "Guiwei1" || !ValidName(d[1]) ||
                (d[4].Length != 0 && !Regex.IsMatch(d[4], @"\A[0-9A-F]{64}\z")))
                throw new InvalidDataException("命令配置无效，已保留原文件。");
            return new AliasOptions { Name=d[1], Target=d[2], Instant=d[3]=="1", Hash=d[4], AddedPath=d[5]=="1" };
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

        private void CheckConflict(string name, string userPath)
        {
            string paths = userPath + ";" + Environment.GetEnvironmentVariable("PATH") + ";" +
                Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.Machine);
            foreach (string part in paths.Split(';'))
            {
                string dir = Environment.ExpandEnvironmentVariables(part.Trim().Trim('"'));
                if (dir.Length == 0 || IsFolder(dir) || dir.StartsWith(@"\\") || dir.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                foreach (string ext in new string[]{".exe",".com",".bat",".cmd",".ps1",".vbs",".js"})
                    if (File.Exists(Path.Combine(dir,name+ext)))
                        throw new InvalidOperationException("已有同名命令，请换一个名称。");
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

        internal void Set(string name, bool enabled, bool instant)
        {
            if (!ValidName(name)) throw new ArgumentException("请以字母或汉字开头，限 24 个字，可用数字、横线和下划线，避开系统命令。");
            var old = Load();
            if (old.Enabled && !Same(target,old.Target)) throw new IOException("此命令由另一份归位管理，请先在原程序停用。");
            string oldFile = Path.Combine(folder,old.Name + ".exe");
            string newFile = Path.Combine(folder,name + ".exe");
            bool keep = old.Enabled && enabled && Same(oldFile,newFile) && File.Exists(oldFile);
            if (folder.Contains(";")) throw new IOException("命令目录含分号，无法加入 PATH。");
            Directory.CreateDirectory(root);
            if (Directory.Exists(folder) && (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("命令目录指向其他位置，已取消修改。");
            byte[] previous = null;
            if (old.Enabled && File.Exists(oldFile))
            {
                if (new FileInfo(oldFile).Length > 1048576 || Digest(previous=File.ReadAllBytes(oldFile)) != old.Hash)
                    throw new IOException("原命令文件已改变，已保留文件并取消修改。");
            }
            if (enabled && Directory.Exists(folder))
            {
                foreach (var path in Directory.GetFileSystemEntries(folder))
                    if (previous == null || !Same(path,oldFile))
                        throw new IOException("命令目录有其他文件，已取消修改。");
            }

            string pathBefore = readPath() ?? "";
            string pathAfter = pathBefore;
            bool owned = old.AddedPath;
            if (enabled)
            {
                if (!keep) CheckConflict(name, pathBefore);
                if (!Array.Exists(pathBefore.Split(';'), IsFolder))
                {
                    pathAfter = pathBefore.Length==0 ? folder : pathBefore + ";" + folder;
                    owned = true;
                }
            }
            else if (owned)
            {
                var parts = new System.Collections.Generic.List<string>(pathBefore.Split(';'));
                int index = parts.FindLastIndex(p=>Same(p,folder));
                if (index>=0) parts.RemoveAt(index);
                pathAfter = string.Join(";",parts.ToArray());
                owned = false;
            }

            byte[] payload = !enabled ? null : keep ? previous : Payload();
            bool added=false, removed=false, changed=false;
            try
            {
                if (enabled && !keep)
                {
                    Directory.CreateDirectory(folder);
                    CreateFile(newFile,payload);
                    added=true;
                }
                if (!keep && previous!=null) { File.Delete(oldFile); removed=true; }
                if (pathBefore != pathAfter)
                {
                    if ((readPath() ?? "") != pathBefore) throw new IOException("PATH 正在被其他程序修改，请重试。");
                    writePath(pathAfter);
                    changed=true;
                }
                SaveConfig(config, new string[]{"Guiwei1",name,target,instant?"1":"0",enabled?Digest(payload):"",owned?"1":"0"});
            }
            catch
            {
                if (changed && readPath()==pathAfter) writePath(pathBefore);
                if (added && File.Exists(newFile) && Digest(File.ReadAllBytes(newFile))==Digest(payload)) File.Delete(newFile);
                if (removed && !File.Exists(oldFile)) CreateFile(oldFile,previous);
                throw;
            }
        }

        internal void Uninstall()
        {
            if (!File.Exists(config)) return;
            var old=Load();
            if (!Same(old.Target,target)) return;
            if (old.Enabled) Set(old.Name,false,old.Instant);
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
