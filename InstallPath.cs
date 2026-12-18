using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GuiweiSetup
{
    /// <summary>
    /// 安装路径解析与校验的纯函数/可注入探测抽象。
    /// 测试通过传入模拟的探测委托与注册表字符串，不访问真实注册表或文件系统。
    /// </summary>
    internal sealed class InstallPathProbe
    {
        public Func<string, bool> DriveReady;
        public Func<string, int> GetPathKind;
        public Func<string, int> GetDirectoryEntryState;
        public Func<string, bool> CanWriteDirectory;
        public Func<string, bool> CanCreateSubdirectory;
    }

    internal static class InstallPath
    {
        public const int PathMissing = 0;
        public const int PathDirectory = 1;
        public const int PathFile = 2;
        public const int PathInaccessible = 3;

        public const int EntriesEmpty = 0;
        public const int EntriesNonEmpty = 1;
        public const int EntriesError = 2;

        private const string InstallLocationValueName = "InstallLocation";
        private const string ManifestInstalledValueName = "Installed";

        private static string selectedPath;

        /// <summary>默认安装目录：%LOCALAPPDATA%\Programs\GuiweiDesktop，不调用 Product.InstallDir。</summary>
        public static string Default
        {
            get
            {
                return Path.Combine(Product.LocalAppData, "Programs", "GuiweiDesktop");
            }
        }

        /// <summary>
        /// 当前生效安装目录：本次选择 &gt; 已安装的 InstallLocation（只读） &gt; 默认目录。
        /// 旧版安装清单（无 InstallLocation）兼容回落到默认目录。绝不依赖自身 exe 路径。
        /// </summary>
        public static string Current
        {
            get
            {
                string selected = selectedPath;
                if (!string.IsNullOrEmpty(selected))
                {
                    return selected;
                }
                string installedLocation = ReadInstalledLocation();
                bool setupManifestExists = ReadSetupManifestExists();
                return ResolveCurrent(null, installedLocation, setupManifestExists);
            }
        }

        /// <summary>
        /// 启动安装前选择目录：规范化并验证，成功后仅设置本进程 Current，不写注册表、
        /// 不创建、不清理安装目录。验证失败抛出带中文原因的 SetupException。
        /// </summary>
        public static void Select(string path)
        {
            SelectCore(path, CreateSystemProbe(), ReadInstalledLocation(), ReadSetupManifestExists());
        }

        /// <summary>可注入探测与注册表值的 Select，用于离线测试，不访问注册表与真实文件系统。</summary>
        public static void SelectCore(string path, InstallPathProbe probe, string installedLocation, bool setupManifestExists)
        {
            string normalized;
            string error;
            if (!TryValidate(path, probe, installedLocation, setupManifestExists, out normalized, out error))
            {
                throw new SetupException(error == null ? "安装目录无效。" : error);
            }
            selectedPath = normalized;
        }

        /// <summary>清除本次进程选择，使 Current 重新按已安装目录/默认目录解析。</summary>
        public static void ResetSelection()
        {
            selectedPath = null;
        }

        /// <summary>纯函数：按“本次选择 &gt; 已安装目录 &gt; 默认目录”解析当前目录。</summary>
        public static string ResolveCurrent(string selected, string installedLocation, bool setupManifestExists)
        {
            string normalized;
            string error;
            if (TryNormalize(selected, out normalized, out error))
            {
                return normalized;
            }
            return ResolveInstalledDirectory(installedLocation, setupManifestExists);
        }

        /// <summary>
        /// 纯函数：从只读 InstallLocation 解析已安装目录。旧版 Setup 清单存在但没有
        /// InstallLocation 时兼容返回默认目录；无效值同样回落到默认目录。
        /// </summary>
        public static string ResolveInstalledDirectory(string installedLocation, bool setupManifestExists)
        {
            string normalized;
            string error;
            if (TryNormalize(installedLocation, out normalized, out error))
            {
                return normalized;
            }
            return Default;
        }

        /// <summary>
        /// 纯函数：卸载/临时清理副本使用的已安装目录。自身 exe 可能在 %TEMP%，
        /// 因此只读取注册表记录的 InstallLocation，缺省才回落到默认目录。
        /// </summary>
        public static string ResolveUninstallDirectory(string installedLocation, bool setupManifestExists)
        {
            return ResolveInstalledDirectory(installedLocation, setupManifestExists);
        }

        /// <summary>显式忽略自身 exe 路径的重载，避免临时清理副本按自身位置推断安装目录。</summary>
        public static string ResolveUninstallDirectory(string installedLocation, bool setupManifestExists, string ignoredSelfExePath)
        {
            return ResolveInstalledDirectory(installedLocation, setupManifestExists);
        }

        /// <summary>纯函数：规范化并做语法校验（不访问文件系统）。</summary>
        public static bool TryNormalize(string path, out string normalized, out string error)
        {
            normalized = null;
            error = null;

            if (path == null)
            {
                error = "请输入安装目录。";
                return false;
            }
            string text = path.Trim();
            if (text.Length == 0)
            {
                error = "请输入安装目录。";
                return false;
            }

            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < 32 || c == '"' || c == '<' || c == '>' || c == '|' || c == '?' || c == '*')
                {
                    error = "安装目录包含非法字符：" + text;
                    return false;
                }
                if (c == ':' && i != 1)
                {
                    error = "安装目录包含非法字符「:」：" + text;
                    return false;
                }
            }

            if (text.StartsWith("\\\\", StringComparison.Ordinal) || text.StartsWith("//", StringComparison.Ordinal))
            {
                error = "安装目录必须是本机绝对路径（例如 D:\\应用\\归位），不支持网络路径或设备路径：" + text;
                return false;
            }

            if (text.Length < 3 || !IsAsciiLetter(text[0]) || text[1] != ':' || (text[2] != '\\' && text[2] != '/'))
            {
                error = "安装目录必须是包含盘符的本机绝对路径（例如 D:\\应用\\归位），不能使用相对路径：" + text;
                return false;
            }

            string[] rawParts = text.Substring(3).Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < rawParts.Length; i++)
            {
                string rawPart = rawParts[i];
                if (rawPart == ".")
                {
                    continue;
                }
                if (rawPart == "..")
                {
                    continue;
                }
                if (rawPart.EndsWith(" ", StringComparison.Ordinal) || rawPart.EndsWith(".", StringComparison.Ordinal))
                {
                    error = "安装目录中的文件夹名称不能以空格或点结尾：" + text;
                    return false;
                }
                string rawBase = rawPart;
                int rawDot = rawBase.IndexOf('.');
                if (rawDot >= 0)
                {
                    rawBase = rawBase.Substring(0, rawDot);
                }
                rawBase = rawBase.TrimEnd(' ', '.');
                if (IsReservedDeviceName(rawBase))
                {
                    error = "安装目录包含 Windows 保留设备名「" + rawPart + "」：" + text;
                    return false;
                }
            }

            string full;
            try
            {
                full = Path.GetFullPath(text);
            }
            catch (Exception)
            {
                error = "安装目录不是有效的本机路径：" + text;
                return false;
            }

            string root;
            try
            {
                root = Path.GetPathRoot(full);
            }
            catch (Exception)
            {
                root = null;
            }
            if (string.IsNullOrEmpty(root) || root.Length < 2 || !IsAsciiLetter(root[0]) || root[1] != ':')
            {
                error = "安装目录必须是本机绝对路径（例如 D:\\应用\\归位）：" + text;
                return false;
            }

            string trimmed = full.TrimEnd('\\', '/');
            string rootTrimmed = root.TrimEnd('\\', '/');
            if (trimmed.Length <= rootTrimmed.Length || string.Equals(trimmed, rootTrimmed, StringComparison.OrdinalIgnoreCase))
            {
                error = "安装目录不能是磁盘根目录，请指定磁盘中的子文件夹：" + full;
                return false;
            }

            string[] parts = trimmed.Substring(2).Split(new char[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                error = "安装目录不能是磁盘根目录，请指定磁盘中的子文件夹：" + full;
                return false;
            }

            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0 || part == "." || part == "..")
                {
                    error = "安装目录包含无效的文件夹名称：" + full;
                    return false;
                }
                if (part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal))
                {
                    error = "安装目录中的文件夹名称不能以空格或点结尾：" + full;
                    return false;
                }
                for (int j = 0; j < part.Length; j++)
                {
                    char c = part[j];
                    if (c < 32 || c == '"' || c == '<' || c == '>' || c == '|' || c == '?' || c == '*' || c == ':' || c == '\\' || c == '/')
                    {
                        error = "安装目录包含非法字符：" + full;
                        return false;
                    }
                }
                string baseName = part;
                int dot = baseName.IndexOf('.');
                if (dot >= 0)
                {
                    baseName = baseName.Substring(0, dot);
                }
                baseName = baseName.TrimEnd(' ', '.');
                if (IsReservedDeviceName(baseName))
                {
                    error = "安装目录包含 Windows 保留设备名「" + part + "」：" + full;
                    return false;
                }
            }

            string lastName = parts[parts.Length - 1];
            if (lastName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                error = "安装目录不能以 .exe 结尾，请选择文件夹而不是填写程序文件名：" + trimmed;
                return false;
            }

            char drive = trimmed[0];
            if (drive >= 'a' && drive <= 'z')
            {
                trimmed = char.ToUpperInvariant(drive) + trimmed.Substring(1);
            }
            normalized = trimmed;
            return true;
        }

        /// <summary>纯函数：规范化为本机绝对目录，失败抛出 SetupException。</summary>
        public static string Normalize(string path)
        {
            string normalized;
            string error;
            if (!TryNormalize(path, out normalized, out error))
            {
                throw new SetupException(error == null ? "安装目录无效。" : error);
            }
            return normalized;
        }

        /// <summary>
        /// 纯函数：在没有真实注册表/文件系统访问的情况下，完成 Select 的全部规则校验。
        /// 已安装清单存在且选择不同目录时必须拒绝并提示先卸载旧版（保留布局数据）。
        /// 非空文件夹仅在它是当前已安装目录（升级/覆盖安装）时允许，其余交给安装器哈希保护与回滚。
        /// </summary>
        public static bool TryValidate(
            string path,
            InstallPathProbe probe,
            string installedLocation,
            bool setupManifestExists,
            out string normalized,
            out string error)
        {
            normalized = null;
            error = null;
            if (probe == null)
            {
                probe = CreateSystemProbe();
            }

            if (!TryNormalize(path, out normalized, out error))
            {
                return false;
            }

            string installedDir = ResolveInstalledDirectory(installedLocation, setupManifestExists);

            string driveRoot = Path.GetPathRoot(normalized);
            if (probe.DriveReady == null || !probe.DriveReady(driveRoot))
            {
                error = "目标磁盘不存在或未就绪：" + normalized;
                normalized = null;
                return false;
            }

            int kind = probe.GetPathKind == null ? PathMissing : probe.GetPathKind(normalized);
            if (kind == PathFile)
            {
                error = "目标路径是文件而不是文件夹：" + normalized;
                normalized = null;
                return false;
            }
            if (kind == PathInaccessible)
            {
                error = "无法访问目标目录：" + normalized;
                normalized = null;
                return false;
            }

            if (setupManifestExists && !SamePath(normalized, installedDir))
            {
                error = "检测到本机已安装归位旧版本。若要更换安装目录，请先卸载旧版本（卸载会保留布局数据），再重新运行安装程序选择新的目录：" + normalized;
                normalized = null;
                return false;
            }

            if (kind == PathDirectory)
            {
                int entryState = probe.GetDirectoryEntryState == null ? EntriesEmpty : probe.GetDirectoryEntryState(normalized);
                if (entryState == EntriesError)
                {
                    error = "无法读取目标目录内容（目录不可访问或不可写）：" + normalized;
                    normalized = null;
                    return false;
                }
                if (entryState == EntriesNonEmpty && !SamePath(normalized, installedDir))
                {
                    error = "目标文件夹非空，为避免覆盖原有文件，请选择空文件夹或新的安装目录：" + normalized;
                    normalized = null;
                    return false;
                }
                if (probe.CanWriteDirectory == null || !probe.CanWriteDirectory(normalized))
                {
                    error = "目标目录不可写或没有写入权限：" + normalized;
                    normalized = null;
                    return false;
                }
                return true;
            }

            if (kind != PathMissing)
            {
                error = "无法识别目标路径类型：" + normalized;
                normalized = null;
                return false;
            }

            string ancestor = ParentDirectory(normalized);
            while (!string.IsNullOrEmpty(ancestor))
            {
                int ancestorKind = probe.GetPathKind == null ? PathMissing : probe.GetPathKind(ancestor);
                if (ancestorKind == PathFile)
                {
                    error = "路径中的「" + ancestor + "」是文件而不是文件夹，无法在其下创建安装目录。";
                    normalized = null;
                    return false;
                }
                if (ancestorKind == PathInaccessible)
                {
                    error = "无法访问安装位置所在的上级目录：" + ancestor;
                    normalized = null;
                    return false;
                }
                if (ancestorKind == PathDirectory)
                {
                    bool canWrite = probe.CanWriteDirectory != null && probe.CanWriteDirectory(ancestor);
                    bool canSub = probe.CanCreateSubdirectory != null && probe.CanCreateSubdirectory(ancestor);
                    if (!canWrite || !canSub)
                    {
                        error = "安装位置的上级目录不可写或没有权限创建文件夹：" + ancestor;
                        normalized = null;
                        return false;
                    }
                    return true;
                }
                ancestor = ParentDirectory(ancestor);
            }

            error = "安装位置所在的磁盘目录不存在：" + normalized;
            normalized = null;
            return false;
        }

        /// <summary>不区分大小写比较两个已规范化目录（忽略末尾分隔符）。</summary>
        public static bool SamePath(string left, string right)
        {
            if (left == null || right == null)
            {
                return false;
            }
            string l = left.Trim().TrimEnd('\\', '/');
            string r = right.Trim().TrimEnd('\\', '/');
            if (l.Length == 0 || r.Length == 0)
            {
                return false;
            }
            return string.Equals(l, r, StringComparison.OrdinalIgnoreCase);
        }

        public static string ExePathIn(string installDir)
        {
            return Path.Combine(Normalize(installDir), Product.GuiweiFileName);
        }

        public static string UninstallerPathIn(string installDir)
        {
            return Path.Combine(Normalize(installDir), Product.UninstallerFileName);
        }

        public static string ExePath
        {
            get { return Path.Combine(Current, Product.GuiweiFileName); }
        }

        public static string UninstallerPath
        {
            get { return Path.Combine(Current, Product.UninstallerFileName); }
        }

        public static string BuildRunCommand(string installDir)
        {
            return "\"" + ExePathIn(installDir) + "\" --background";
        }

        public static string BuildRunCommand()
        {
            return "\"" + ExePath + "\" --background";
        }

        public static string BuildUninstallCommand(string installDir)
        {
            return "\"" + UninstallerPathIn(installDir) + "\" --uninstall";
        }

        public static string BuildUninstallCommand()
        {
            return "\"" + UninstallerPath + "\" --uninstall";
        }

        public static bool IsOwnedRunCommand(string value, string installDir)
        {
            if (value == null)
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildRunCommand(installDir), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOwnedRunCommand(string value)
        {
            if (value == null)
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildRunCommand(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOwnedUninstallCommand(string value, string installDir)
        {
            if (value == null)
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildUninstallCommand(installDir), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOwnedUninstallCommand(string value)
        {
            if (value == null)
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildUninstallCommand(), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>解析带引号的命令行首个可执行文件路径与后续参数。</summary>
        public static bool TryParseCommandLine(string commandLine, out string executablePath, out string arguments)
        {
            executablePath = null;
            arguments = "";
            if (commandLine == null)
            {
                return false;
            }
            string text = commandLine.Trim();
            if (text.Length == 0)
            {
                return false;
            }
            if (text[0] == '"')
            {
                int end = text.IndexOf('"', 1);
                if (end <= 1)
                {
                    return false;
                }
                executablePath = text.Substring(1, end - 1);
                if (end + 1 < text.Length)
                {
                    arguments = text.Substring(end + 1).Trim();
                }
                return executablePath.Length > 0;
            }
            int space = text.IndexOfAny(new char[] { ' ', '\t' });
            if (space < 0)
            {
                executablePath = text;
                return true;
            }
            executablePath = text.Substring(0, space);
            arguments = text.Substring(space + 1).Trim();
            return executablePath.Length > 0;
        }

        /// <summary>只读打开 HKCU 卸载登记项读取 InstallLocation，从不写入。</summary>
        private static string ReadInstalledLocation()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.UninstallKeyPath, false))
                {
                    if (key == null)
                    {
                        return null;
                    }
                    object value = key.GetValue(InstallLocationValueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value == null)
                    {
                        return null;
                    }
                    string text = Convert.ToString(value, CultureInfo.InvariantCulture);
                    return text == null ? null : text.Trim();
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>只读检查旧版/现有安装清单是否存在，用于兼容默认目录与阻止换目录覆盖。</summary>
        private static bool ReadSetupManifestExists()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.ManifestKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    object installed = key.GetValue(ManifestInstalledValueName, null);
                    if (installed == null)
                    {
                        return false;
                    }
                    try
                    {
                        return Convert.ToInt32(installed, CultureInfo.InvariantCulture) != 0;
                    }
                    catch (Exception)
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static InstallPathProbe CreateSystemProbe()
        {
            InstallPathProbe probe = new InstallPathProbe();
            probe.DriveReady = SystemDriveReady;
            probe.GetPathKind = SystemGetPathKind;
            probe.GetDirectoryEntryState = SystemGetDirectoryEntryState;
            probe.CanWriteDirectory = SystemCanWriteDirectory;
            probe.CanCreateSubdirectory = SystemCanCreateSubdirectory;
            return probe;
        }

        private static bool SystemDriveReady(string root)
        {
            try
            {
                if (string.IsNullOrEmpty(root) || root.Length < 2 || !IsAsciiLetter(root[0]) || root[1] != ':')
                {
                    return false;
                }
                DriveInfo info = new DriveInfo(root);
                if (!info.IsReady)
                {
                    return false;
                }
                if (info.DriveType == DriveType.Network || info.DriveType == DriveType.NoRootDirectory)
                {
                    return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int SystemGetPathKind(string path)
        {
            try
            {
                uint attrs = NativeMethods.GetFileAttributesW(ToNativePath(path));
                if (attrs == NativeMethods.InvalidFileAttributes)
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err == 2 || err == 3 || err == 123)
                    {
                        return PathMissing;
                    }
                    return PathInaccessible;
                }
                if ((attrs & NativeMethods.FileAttributeDirectory) != 0)
                {
                    return PathDirectory;
                }
                return PathFile;
            }
            catch (Exception)
            {
                return PathInaccessible;
            }
        }

        private static int SystemGetDirectoryEntryState(string path)
        {
            try
            {
                if (!Directory.Exists(path))
                {
                    return EntriesError;
                }
                using (IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(path).GetEnumerator())
                {
                    return enumerator.MoveNext() ? EntriesNonEmpty : EntriesEmpty;
                }
            }
            catch (Exception)
            {
                return EntriesError;
            }
        }

        private static bool SystemCanWriteDirectory(string path)
        {
            return NativeCanOpenDirectory(path, NativeMethods.FileAddFile);
        }

        private static bool SystemCanCreateSubdirectory(string path)
        {
            return NativeCanOpenDirectory(path, NativeMethods.FileAddSubdirectory);
        }

        private static bool NativeCanOpenDirectory(string path, uint desiredAccess)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = NativeMethods.CreateFileW(
                    ToNativePath(path),
                    desiredAccess,
                    NativeMethods.FileShareRead | NativeMethods.FileShareWrite | NativeMethods.FileShareDelete,
                    IntPtr.Zero,
                    NativeMethods.OpenExisting,
                    NativeMethods.FileFlagBackupSemantics,
                    IntPtr.Zero);
                if (handle == NativeMethods.InvalidHandleValue)
                {
                    return false;
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (handle != IntPtr.Zero && handle != NativeMethods.InvalidHandleValue)
                {
                    NativeMethods.CloseHandle(handle);
                }
            }
        }

        private static string ParentDirectory(string path)
        {
            try
            {
                return Path.GetDirectoryName(path);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string ToNativePath(string path)
        {
            if (path == null)
            {
                return null;
            }
            if (path.Length >= 248 && !path.StartsWith("\\\\?\\", StringComparison.Ordinal))
            {
                return "\\\\?\\" + path;
            }
            return path;
        }

        private static bool IsAsciiLetter(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static bool IsReservedDeviceName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }
            string upper = name.ToUpperInvariant();
            if (upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL" ||
                upper == "CONIN$" || upper == "CONOUT$")
            {
                return true;
            }
            if (upper.Length == 4)
            {
                string prefix = upper.Substring(0, 3);
                char digit = upper[3];
                if ((prefix == "COM" || prefix == "LPT") && digit >= '1' && digit <= '9')
                {
                    return true;
                }
            }
            if (upper.Length == 4 &&
                (upper.StartsWith("COM", StringComparison.Ordinal) || upper.StartsWith("LPT", StringComparison.Ordinal)))
            {
                char digit = upper[3];
                if (digit == '\u00B9' || digit == '\u00B2' || digit == '\u00B3')
                {
                    return true;
                }
            }
            return false;
        }

        private static class NativeMethods
        {
            public const uint InvalidFileAttributes = 0xFFFFFFFF;
            public const uint FileAttributeDirectory = 0x10;
            public const uint FileAddFile = 0x0002;
            public const uint FileAddSubdirectory = 0x0004;
            public const uint FileShareRead = 0x00000001;
            public const uint FileShareWrite = 0x00000002;
            public const uint FileShareDelete = 0x00000004;
            public const uint OpenExisting = 3;
            public const uint FileFlagBackupSemantics = 0x02000000;
            public static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
            public static extern uint GetFileAttributesW(string lpFileName);

            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, ExactSpelling = true)]
            public static extern IntPtr CreateFileW(
                string lpFileName,
                uint dwDesiredAccess,
                uint dwShareMode,
                IntPtr lpSecurityAttributes,
                uint dwCreationDisposition,
                uint dwFlagsAndAttributes,
                IntPtr hTemplateFile);

            [DllImport("kernel32.dll", SetLastError = true, ExactSpelling = true)]
            public static extern bool CloseHandle(IntPtr hObject);
        }
    }
}
