using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GuiweiSetup
{
    public class Setup
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args == null)
            {
                args = new string[0];
            }

            if (args.Length > 0 && string.Equals(args[0], "--verify", StringComparison.Ordinal))
            {
                return RunVerify(args);
            }

            // Same transaction as the wizard. Never create a new installation or relocate one.
            if (args.Length == 1 && string.Equals(args[0], "--upgrade", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var previous = RegistryUtil.ReadManifest();
                    if (!previous.Exists || !File.Exists(Product.ExePath) ||
                        !VerifyHelper.FileMatchesHex(Product.ExePath, previous.GuiweiExeHash) ||
                        !File.Exists(Product.UninstallerPath) ||
                        !VerifyHelper.FileMatchesHex(Product.UninstallerPath, previous.UninstallerHash)) return 2;
                    InstallPath.Select(InstallPath.Current);
                    var state = InstallEngine.GetInitialState();
                    if (!state.ExistingInstall || state.RunConflict) return 2;
                    var result = InstallEngine.Install(state.DesktopOurs, state.StartupOurs, null);
                    return result.Warnings.Count == 0 ? 0 : 3;
                }
                catch { return 1; }
            }

            if (args.Length > 0 && string.Equals(args[0], "--cleanup", StringComparison.Ordinal))
            {
                int waitPid = 0;
                if (args.Length > 1)
                {
                    int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out waitPid);
                }
                return UninstallEngine.Cleanup(waitPid);
            }

            bool uninstallMode = false;
            if (args.Length > 0)
            {
                if (string.Equals(args[0], "--uninstall", StringComparison.Ordinal))
                {
                    uninstallMode = true;
                }
            }
            else
            {
                try
                {
                    string selfPath = ProcessHelper.GetSelfExePath();
                    string installedUninstaller = Product.UninstallerPath;
                    if (!string.IsNullOrEmpty(selfPath) &&
                        string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(installedUninstaller), StringComparison.OrdinalIgnoreCase))
                    {
                        uninstallMode = true;
                    }
                }
                catch
                {
                }
            }

            SetupWindow window = null;
            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnMainWindowClose;
                window = new SetupWindow(uninstallMode);
                app.Run(window);
                return window.ExitCodeValue;
            }
            catch (Exception ex)
            {
                try
                {
                    MessageBox.Show("归位安装程序无法启动：\n\n" + ex.Message, "归位", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch
                {
                }
                return 1;
            }
        }

        private static int RunVerify(string[] args)
        {
            if (args == null || args.Length != 2)
            {
                return 1;
            }

            try
            {
                string sourcePath = args[1];
                if (string.IsNullOrEmpty(sourcePath))
                {
                    return 1;
                }

                byte[] payload = VerifyHelper.ReadEmbeddedPayload();
                if (payload == null || !VerifyHelper.HasMz(payload))
                {
                    return 1;
                }

                byte[] source = File.ReadAllBytes(sourcePath);
                if (!VerifyHelper.HasMz(source))
                {
                    return 1;
                }

                byte[] payloadHash = VerifyHelper.Sha256(payload);
                byte[] sourceHash = VerifyHelper.Sha256(source);
                return VerifyHelper.FixedEquals(payloadHash, sourceHash) ? 0 : 1;
            }
            catch
            {
                return 1;
            }
        }
    }

    internal static class Product
    {
        public const string Name = "归位";
        public const string Version = "1.10.1";
        public const string PayloadResource = "Guiwei.Payload";
        public const string GuiweiFileName = "Guiwei.exe";
        public const string UninstallerFileName = "Uninstall.exe";
        public const string RunValueName = "GuiweiDesktop";
        public const string ManifestKeyPath = @"Software\GuiweiDesktop\Setup";
        public const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GuiweiDesktop";
        public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ShortcutBaseName = "归位";

        public static string LocalAppData
        {
            get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
        }

        public static string InstallDir
        {
            get { return InstallPath.Current; }
        }

        public static string ExePath
        {
            get { return Path.Combine(InstallDir, GuiweiFileName); }
        }

        public static string UninstallerPath
        {
            get { return Path.Combine(InstallDir, UninstallerFileName); }
        }

        public static string DataDir
        {
            get { return Path.Combine(LocalAppData, "GuiweiDesktop", "Data"); }
        }

        public static string DesktopShortcutPath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    ShortcutBaseName + ".lnk");
            }
        }

        public static string StartMenuDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    ShortcutBaseName);
            }
        }

        public static string StartMenuShortcutPath
        {
            get { return Path.Combine(StartMenuDir, ShortcutBaseName + ".lnk"); }
        }

        public static string SettingsShortcutPath
        {
            get { return Path.Combine(StartMenuDir, ShortcutBaseName + "设置.lnk"); }
        }

        public static string BuildRunCommand()
        {
            return "\"" + ExePath + "\" --background";
        }

        public static string BuildUninstallCommand()
        {
            return "\"" + UninstallerPath + "\" --uninstall";
        }

        public static bool IsOwnedRunCommand(string value)
        {
            if (value == null)
            {
                return false;
            }
            return string.Equals(value.Trim(), BuildRunCommand(), StringComparison.OrdinalIgnoreCase);
        }
    }

    internal sealed class SetupException : Exception
    {
        public bool RollbackClean { get; private set; }

        public SetupException(string message)
            : base(message)
        {
            RollbackClean = true;
        }

        public SetupException(string message, Exception inner)
            : base(message, inner)
        {
            RollbackClean = true;
        }

        public SetupException(string message, Exception inner, bool rollbackClean)
            : base(message, inner)
        {
            RollbackClean = rollbackClean;
        }
    }

    internal sealed class SetupManifest
    {
        public bool Exists;
        public string Version = "";
        public string GuiweiExeHash = "";
        public string UninstallerHash = "";
        public bool DesktopShortcut;
        public bool StartMenuShortcut;
        public bool SettingsShortcut;
        public bool StartMenuFolderCreated;
        public bool StartupEnabled;
        public bool StartupOwned;
        public bool GuiweiExeOwned;
        public bool UninstallerOwned;
        public bool InstallDirCreatedByUs;
    }

    internal sealed class InstallResult
    {
        public bool DesktopShortcutCreated;
        public bool DesktopConflict;
        public bool StartMenuShortcutCreated;
        public bool SettingsShortcutCreated;
        public bool StartMenuConflict;
        public bool StartupEnabled;
        public List<string> Warnings = new List<string>();
    }

    internal sealed class InstallationState
    {
        public bool ExistingInstall;
        public bool DesktopDefault;
        public bool StartupDefault;
        public bool DesktopOurs;
        public bool StartupOurs;
        public bool RunConflict;
    }

    internal static class VerifyHelper
    {
        public static byte[] ReadEmbeddedPayload()
        {
            try
            {
                Assembly assembly = Assembly.GetExecutingAssembly();
                using (Stream stream = assembly.GetManifestResourceStream(Product.PayloadResource))
                {
                    if (stream == null)
                    {
                        return null;
                    }
                    using (MemoryStream memory = new MemoryStream())
                    {
                        byte[] buffer = new byte[81920];
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            memory.Write(buffer, 0, read);
                        }
                        return memory.ToArray();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        public static bool HasMz(byte[] data)
        {
            return data != null && data.Length >= 2 && data[0] == (byte)'M' && data[1] == (byte)'Z';
        }

        public static byte[] Sha256(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return sha.ComputeHash(data);
            }
        }

        public static byte[] Sha256File(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                return sha.ComputeHash(stream);
            }
        }

        public static string ToHex(byte[] data)
        {
            StringBuilder builder = new StringBuilder(data.Length * 2);
            for (int i = 0; i < data.Length; i++)
            {
                builder.Append(data[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return builder.ToString();
        }

        public static bool FixedEquals(byte[] left, byte[] right)
        {
            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }
            int diff = 0;
            for (int i = 0; i < left.Length; i++)
            {
                diff |= left[i] ^ right[i];
            }
            return diff == 0;
        }

        public static bool IsSha256Hex(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }
            string text = value.Trim();
            if (text.Length != 64)
            {
                return false;
            }
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    return false;
                }
            }
            return true;
        }

        public static bool HexEquals(string left, string right)
        {
            if (left == null || right == null)
            {
                return false;
            }
            return string.Equals(left.Trim(), right.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool FileMatchesHex(string path, string expectedHex)
        {
            if (!IsSha256Hex(expectedHex))
            {
                return false;
            }
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }
                string actual = ToHex(Sha256File(path));
                return HexEquals(actual, expectedHex);
            }
            catch
            {
                return false;
            }
        }
    }

    internal sealed class InstallTransaction
    {
        private sealed class Entry
        {
            public string Description;
            public Action Undo;
        }

        private readonly List<Entry> entries = new List<Entry>();

        public void Add(string description, Action undo)
        {
            Entry entry = new Entry();
            entry.Description = description;
            entry.Undo = undo;
            entries.Add(entry);
        }

        public List<string> Rollback()
        {
            List<string> failures = new List<string>();
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Entry entry = entries[i];
                try
                {
                    if (entry.Undo != null)
                    {
                        entry.Undo();
                    }
                }
                catch (Exception ex)
                {
                    failures.Add(entry.Description + "：" + ex.Message);
                }
            }
            entries.Clear();
            return failures;
        }
    }

    internal sealed class RegValueSnapshot
    {
        public string Name;
        public object Value;
        public RegistryValueKind Kind;
    }

    internal sealed class RegistrySnapshot
    {
        public bool Existed;
        public List<RegValueSnapshot> Values = new List<RegValueSnapshot>();
    }

    internal static class RegistryUtil
    {
        private static readonly string[] UninstallValueNames = new string[]
        {
            "DisplayName", "DisplayVersion", "Publisher", "DisplayIcon", "InstallLocation",
            "UninstallString", "NoModify", "NoRepair", "Comments"
        };

        private static readonly string[] ManifestValueNames = new string[]
        {
            "Installed", "Version", "DesktopShortcut", "StartMenuShortcut", "SettingsShortcut",
            "StartMenuFolderCreated", "StartupEnabled", "StartupOwned", "GuiweiExeOwned", "UninstallerOwned",
            "GuiweiExeHash", "UninstallerHash", "InstallDirCreatedByUs"
        };

        private static int ReadInt(RegistryKey key, string name, int defaultValue)
        {
            object value = key.GetValue(name, null);
            if (value == null)
            {
                return defaultValue;
            }
            try
            {
                return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return defaultValue;
            }
        }

        public static SetupManifest ReadManifest()
        {
            SetupManifest manifest = new SetupManifest();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.ManifestKeyPath, false))
                {
                    if (key == null)
                    {
                        return manifest;
                    }
                    object installed = key.GetValue("Installed", null);
                    if (installed == null)
                    {
                        return manifest;
                    }
                    manifest.Exists = true;
                    manifest.Version = Convert.ToString(key.GetValue("Version", ""), CultureInfo.InvariantCulture);
                    if (manifest.Version == null)
                    {
                        manifest.Version = "";
                    }
                    manifest.GuiweiExeHash = Convert.ToString(key.GetValue("GuiweiExeHash", ""), CultureInfo.InvariantCulture);
                    if (manifest.GuiweiExeHash == null)
                    {
                        manifest.GuiweiExeHash = "";
                    }
                    manifest.GuiweiExeHash = manifest.GuiweiExeHash.Trim();
                    manifest.UninstallerHash = Convert.ToString(key.GetValue("UninstallerHash", ""), CultureInfo.InvariantCulture);
                    if (manifest.UninstallerHash == null)
                    {
                        manifest.UninstallerHash = "";
                    }
                    manifest.UninstallerHash = manifest.UninstallerHash.Trim();
                    manifest.DesktopShortcut = ReadInt(key, "DesktopShortcut", 0) != 0;
                    manifest.StartMenuShortcut = ReadInt(key, "StartMenuShortcut", 0) != 0;
                    manifest.SettingsShortcut = ReadInt(key, "SettingsShortcut", 0) != 0;
                    manifest.StartMenuFolderCreated = ReadInt(key, "StartMenuFolderCreated", 0) != 0;
                    manifest.StartupEnabled = ReadInt(key, "StartupEnabled", 0) != 0;
                    manifest.StartupOwned = ReadInt(key, "StartupOwned", 0) != 0;
                    manifest.GuiweiExeOwned = ReadInt(key, "GuiweiExeOwned", 1) != 0;
                    manifest.UninstallerOwned = ReadInt(key, "UninstallerOwned", 1) != 0;
                    manifest.InstallDirCreatedByUs = ReadInt(key, "InstallDirCreatedByUs", 1) != 0;
                }
            }
            catch
            {
                manifest = new SetupManifest();
            }
            return manifest;
        }

        public static void WriteManifestTransactional(SetupManifest manifest, InstallTransaction tx)
        {
            RegistrySnapshot snapshot = BackupKey(Product.ManifestKeyPath);
            tx.Add("还原安装清单", delegate { RestoreKey(Product.ManifestKeyPath, snapshot); });
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Product.ManifestKeyPath))
            {
                if (key == null)
                {
                    throw new SetupException("无法写入安装清单。");
                }
                key.SetValue("Installed", 1, RegistryValueKind.DWord);
                key.SetValue("Version", manifest.Version, RegistryValueKind.String);
                key.SetValue("GuiweiExeHash", manifest.GuiweiExeHash == null ? "" : manifest.GuiweiExeHash, RegistryValueKind.String);
                key.SetValue("UninstallerHash", manifest.UninstallerHash == null ? "" : manifest.UninstallerHash, RegistryValueKind.String);
                key.SetValue("DesktopShortcut", manifest.DesktopShortcut ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("StartMenuShortcut", manifest.StartMenuShortcut ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("SettingsShortcut", manifest.SettingsShortcut ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("StartMenuFolderCreated", manifest.StartMenuFolderCreated ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("StartupEnabled", manifest.StartupEnabled ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("StartupOwned", manifest.StartupOwned ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("GuiweiExeOwned", manifest.GuiweiExeOwned ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("UninstallerOwned", manifest.UninstallerOwned ? 1 : 0, RegistryValueKind.DWord);
                key.SetValue("InstallDirCreatedByUs", manifest.InstallDirCreatedByUs ? 1 : 0, RegistryValueKind.DWord);
            }
        }

        public static void WriteUninstallEntryTransactional(InstallTransaction tx)
        {
            RegistrySnapshot snapshot = BackupKey(Product.UninstallKeyPath);
            tx.Add("还原卸载注册表项", delegate { RestoreKey(Product.UninstallKeyPath, snapshot); });
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Product.UninstallKeyPath))
            {
                if (key == null)
                {
                    throw new SetupException("无法写入卸载信息。");
                }
                key.SetValue("DisplayName", Product.Name, RegistryValueKind.String);
                key.SetValue("DisplayVersion", Product.Version, RegistryValueKind.String);
                key.SetValue("Publisher", Product.Name, RegistryValueKind.String);
                key.SetValue("DisplayIcon", "\"" + Product.ExePath + "\",0", RegistryValueKind.String);
                key.SetValue("InstallLocation", Product.InstallDir, RegistryValueKind.String);
                key.SetValue("UninstallString", Product.BuildUninstallCommand(), RegistryValueKind.String);
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                key.SetValue("Comments", "归位 v1.10.1 桌面图标布局工具", RegistryValueKind.String);
            }
        }

        public static RegistrySnapshot BackupKey(string keyPath)
        {
            RegistrySnapshot snapshot = new RegistrySnapshot();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, false))
            {
                if (key == null)
                {
                    return snapshot;
                }
                snapshot.Existed = true;
                string[] names = key.GetValueNames();
                for (int i = 0; i < names.Length; i++)
                {
                    RegValueSnapshot value = new RegValueSnapshot();
                    value.Name = names[i];
                    value.Value = key.GetValue(names[i], null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    value.Kind = key.GetValueKind(names[i]);
                    snapshot.Values.Add(value);
                }
            }
            return snapshot;
        }

        public static void RestoreKey(string keyPath, RegistrySnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            if (!snapshot.Existed)
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(keyPath, true))
                {
                    if (key != null)
                    {
                        string[] names = key.GetValueNames();
                        for (int i = 0; i < names.Length; i++)
                        {
                            key.DeleteValue(names[i], false);
                        }
                    }
                }
                try
                {
                    Registry.CurrentUser.DeleteSubKey(keyPath, false);
                }
                catch
                {
                }
                return;
            }

            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(keyPath))
            {
                if (key == null)
                {
                    throw new SetupException("无法还原注册表项：" + keyPath);
                }
                List<string> existingNames = new List<string>(key.GetValueNames());
                for (int i = 0; i < existingNames.Count; i++)
                {
                    bool found = false;
                    for (int j = 0; j < snapshot.Values.Count; j++)
                    {
                        if (string.Equals(snapshot.Values[j].Name, existingNames[i], StringComparison.OrdinalIgnoreCase))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found)
                    {
                        key.DeleteValue(existingNames[i], false);
                    }
                }
                for (int i = 0; i < snapshot.Values.Count; i++)
                {
                    RegValueSnapshot value = snapshot.Values[i];
                    if (value.Value == null)
                    {
                        key.DeleteValue(value.Name, false);
                    }
                    else
                    {
                        key.SetValue(value.Name, value.Value, value.Kind);
                    }
                }
            }
        }

        public static bool TryGetRunValue(out string value)
        {
            value = null;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.RunKeyPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    object raw = key.GetValue(Product.RunValueName, null);
                    if (raw == null)
                    {
                        return false;
                    }
                    value = Convert.ToString(raw, CultureInfo.InvariantCulture);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetRunValueRaw(string data)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Product.RunKeyPath))
            {
                if (key == null)
                {
                    throw new SetupException("无法写入开机自启设置。");
                }
                key.SetValue(Product.RunValueName, data, RegistryValueKind.String);
            }
        }

        public static void DeleteRunValueRaw()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.RunKeyPath, true))
            {
                if (key != null)
                {
                    key.DeleteValue(Product.RunValueName, false);
                }
            }
        }

        public static void SetRunValueTransactional(string data, InstallTransaction tx)
        {
            string previousValue;
            bool existed = TryGetRunValue(out previousValue);
            tx.Add("还原开机自启项", delegate
            {
                if (existed)
                {
                    SetRunValueRaw(previousValue);
                }
                else
                {
                    DeleteRunValueRaw();
                }
            });
            SetRunValueRaw(data);
        }

        public static void DeleteRunValueTransactional(InstallTransaction tx)
        {
            string previousValue;
            bool existed = TryGetRunValue(out previousValue);
            tx.Add("还原开机自启项", delegate
            {
                if (existed)
                {
                    SetRunValueRaw(previousValue);
                }
                else
                {
                    DeleteRunValueRaw();
                }
            });
            DeleteRunValueRaw();
        }

        public static bool CleanupUninstallEntry()
        {
            bool ok = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.UninstallKeyPath, true))
                {
                    if (key != null)
                    {
                        for (int i = 0; i < UninstallValueNames.Length; i++)
                        {
                            key.DeleteValue(UninstallValueNames[i], false);
                        }
                    }
                }
            }
            catch
            {
                ok = false;
            }

            try
            {
                bool canDeleteKey = false;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.UninstallKeyPath, false))
                {
                    if (key != null && key.SubKeyCount == 0 && key.ValueCount == 0)
                    {
                        canDeleteKey = true;
                    }
                }
                if (canDeleteKey)
                {
                    Registry.CurrentUser.DeleteSubKey(Product.UninstallKeyPath, false);
                }
            }
            catch
            {
                ok = false;
            }
            return ok;
        }

        public static bool CleanupManifestKey()
        {
            bool ok = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.ManifestKeyPath, true))
                {
                    if (key != null)
                    {
                        for (int i = 0; i < ManifestValueNames.Length; i++)
                        {
                            key.DeleteValue(ManifestValueNames[i], false);
                        }
                    }
                }
            }
            catch
            {
                ok = false;
            }

            try
            {
                bool canDeleteKey = false;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Product.ManifestKeyPath, false))
                {
                    if (key != null && key.SubKeyCount == 0 && key.ValueCount == 0)
                    {
                        canDeleteKey = true;
                    }
                }
                if (canDeleteKey)
                {
                    Registry.CurrentUser.DeleteSubKey(Product.ManifestKeyPath, false);
                }

                bool canDeleteParent = false;
                using (RegistryKey parent = Registry.CurrentUser.OpenSubKey(@"Software\GuiweiDesktop", false))
                {
                    if (parent != null && parent.SubKeyCount == 0 && parent.ValueCount == 0)
                    {
                        canDeleteParent = true;
                    }
                }
                if (canDeleteParent)
                {
                    Registry.CurrentUser.DeleteSubKey(@"Software\GuiweiDesktop", false);
                }
            }
            catch
            {
                ok = false;
            }
            return ok;
        }
    }

    internal sealed class ShortcutInfo
    {
        public string TargetPath = "";
        public string Arguments = "";
    }

    internal static class ShortcutHelper
    {
        private const int SHCNE_CREATE = 0x00000002;
        private const int SHCNE_DELETE = 0x00000004;
        private const uint SHCNF_PATHW = 0x0005;
        private const uint SHCNF_FLUSHNOWAIT = 0x2000;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern void SHChangeNotify(int change, uint flags, string path, IntPtr unused);

        // WScript saves a temporary .lnk. Explorer may miss the rename on redirected desktops.
        public static void NotifyIcon(string path)
        {
            const int SHCNE_UPDATEITEM=0x00002000;
            SHChangeNotify(SHCNE_UPDATEITEM,SHCNF_PATHW | SHCNF_FLUSHNOWAIT,path,IntPtr.Zero);
        }

        public static void NotifyDesktopLink(bool created)
        {
            SHChangeNotify(created ? SHCNE_CREATE : SHCNE_DELETE,
                SHCNF_PATHW | SHCNF_FLUSHNOWAIT, Product.DesktopShortcutPath, IntPtr.Zero);
            if(created) NotifyIcon(Product.DesktopShortcutPath);
        }

        private static void ReleaseCom(object instance)
        {
            try
            {
                if (instance != null && Marshal.IsComObject(instance))
                {
                    Marshal.FinalReleaseComObject(instance);
                }
            }
            catch
            {
            }
        }

        private static string FriendlyMessage(Exception ex)
        {
            TargetInvocationException invocation = ex as TargetInvocationException;
            if (invocation != null && invocation.InnerException != null)
            {
                return invocation.InnerException.Message;
            }
            return ex.Message;
        }

        public static ShortcutInfo Read(string lnkPath)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    return null;
                }
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                string target = Convert.ToString(
                    shellType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, shortcut, null),
                    CultureInfo.InvariantCulture);
                string args = Convert.ToString(
                    shellType.InvokeMember("Arguments", BindingFlags.GetProperty, null, shortcut, null),
                    CultureInfo.InvariantCulture);
                ShortcutInfo info = new ShortcutInfo();
                info.TargetPath = target == null ? "" : target;
                info.Arguments = args == null ? "" : args;
                return info;
            }
            catch
            {
                return null;
            }
            finally
            {
                ReleaseCom(shortcut);
                ReleaseCom(shell);
            }
        }

        public static bool Matches(ShortcutInfo info, string expectedTarget, string expectedArgs)
        {
            if (info == null || string.IsNullOrEmpty(info.TargetPath))
            {
                return false;
            }

            string actualTarget;
            string wantedTarget;
            try
            {
                actualTarget = Path.GetFullPath(info.TargetPath);
                wantedTarget = Path.GetFullPath(expectedTarget);
            }
            catch
            {
                return false;
            }

            if (!string.Equals(actualTarget, wantedTarget, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string actualArgs = (info.Arguments == null ? "" : info.Arguments).Trim();
            string wantedArgs = (expectedArgs == null ? "" : expectedArgs).Trim();
            return string.Equals(actualArgs, wantedArgs, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsOurs(string lnkPath, string expectedArgs)
        {
            if (!File.Exists(lnkPath))
            {
                return false;
            }
            ShortcutInfo info = Read(lnkPath);
            return Matches(info, Product.ExePath, expectedArgs);
        }

        public static void Create(string lnkPath, string targetPath, string args, string workingDir, string description, string iconLocation)
        {
            object shell = null;
            object shortcut = null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null)
                {
                    throw new SetupException("系统中找不到创建快捷方式所需的 Windows 组件。");
                }
                shell = Activator.CreateInstance(shellType);
                shortcut = shellType.InvokeMember(
                    "CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                shellType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                shellType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { args == null ? "" : args });
                shellType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir == null ? "" : workingDir });
                shellType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description == null ? "" : description });
                shellType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { iconLocation == null ? "" : iconLocation });
                shellType.InvokeMember("WindowStyle", BindingFlags.SetProperty, null, shortcut, new object[] { 1 });
                shellType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
            }
            catch (SetupException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new SetupException("创建快捷方式失败：" + FriendlyMessage(ex), ex);
            }
            finally
            {
                ReleaseCom(shortcut);
                ReleaseCom(shell);
            }
        }
    }

    internal static class ProcessHelper
    {
        public static string GetSelfExePath()
        {
            try
            {
                string main = Process.GetCurrentProcess().MainModule.FileName;
                if (!string.IsNullOrEmpty(main))
                {
                    return main;
                }
            }
            catch
            {
            }
            try
            {
                string location = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(location))
                {
                    return location;
                }
            }
            catch
            {
            }
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GuiweiSetup.exe");
        }

        public static bool IsProcessRunningFrom(string exePath)
        {
            if (string.IsNullOrEmpty(exePath))
            {
                return false;
            }

            string target;
            try
            {
                target = Path.GetFullPath(exePath);
            }
            catch
            {
                return false;
            }

            string processName = Path.GetFileNameWithoutExtension(exePath);
            Process[] processes = null;
            try
            {
                processes = Process.GetProcessesByName(processName);
                for (int i = 0; i < processes.Length; i++)
                {
                    Process process = processes[i];
                    try
                    {
                        string modulePath = process.MainModule.FileName;
                        string fullModulePath;
                        try
                        {
                            fullModulePath = Path.GetFullPath(modulePath);
                        }
                        catch
                        {
                            continue;
                        }
                        if (string.Equals(fullModulePath, target, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        try
                        {
                            process.Dispose();
                        }
                        catch
                        {
                        }
                    }
                }
                return false;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (processes != null)
                {
                    for (int i = 0; i < processes.Length; i++)
                    {
                        try
                        {
                            processes[i].Dispose();
                        }
                        catch
                        {
                        }
                    }
                }
            }
        }

        private static bool CanOpenExclusive(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool WaitForFileRelease(string exePath, int timeoutMs, Action tick)
        {
            Stopwatch watch = Stopwatch.StartNew();
            while (true)
            {
                if (!IsProcessRunningFrom(exePath))
                {
                    if (!File.Exists(exePath) || CanOpenExclusive(exePath))
                    {
                        return true;
                    }
                }
                if (watch.ElapsedMilliseconds >= timeoutMs)
                {
                    return false;
                }
                if (tick != null)
                {
                    try
                    {
                        tick();
                    }
                    catch
                    {
                    }
                }
                Thread.Sleep(120);
            }
        }

        public static void EnsureNotRunning(string exePath, Action<string> progress)
        {
            if (!File.Exists(exePath) || !IsProcessRunningFrom(exePath))
            {
                return;
            }

            try
            {
                ProcessStartInfo info = new ProcessStartInfo(exePath, "--exit");
                info.UseShellExecute = false;
                info.WorkingDirectory = Path.GetDirectoryName(exePath);
                Process started = Process.Start(info);
                if (started != null)
                {
                    started.Dispose();
                }
            }
            catch
            {
            }

            Action tick = delegate
            {
                if (progress != null)
                {
                    progress("正在等待归位退出…");
                }
            };
            if (!WaitForFileRelease(exePath, 10000, tick))
            {
                throw new SetupException("归位正在运行，已请求它退出，但程序文件仍被占用。请手动退出归位后重试。");
            }
        }
    }

    internal static class InstallEngine
    {
        internal static bool IsDefaultInstallDir()
        {
            try
            {
                string current = Product.InstallDir;
                string fallback = InstallPath.Default;
                if (string.IsNullOrEmpty(current) || string.IsNullOrEmpty(fallback))
                {
                    return false;
                }
                string fullCurrent = Path.GetFullPath(current).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string fullFallback = Path.GetFullPath(fallback).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(fullCurrent, fullFallback, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static void TryDeleteEmptyDirectory(string dir)
        {
            if (!Directory.Exists(dir))
            {
                return;
            }
            string[] entries = Directory.GetFileSystemEntries(dir);
            if (entries.Length == 0)
            {
                Directory.Delete(dir, false);
            }
        }

        public static InstallationState GetInitialState()
        {
            InstallationState state = new InstallationState();
            state.DesktopDefault = true;
            state.StartupDefault = true;
            try
            {
                SetupManifest manifest = RegistryUtil.ReadManifest();
                bool exeExists = File.Exists(Product.ExePath);
                bool exeOurs = false;
                if (exeExists)
                {
                    if (manifest.Exists && VerifyHelper.IsSha256Hex(manifest.GuiweiExeHash))
                    {
                        exeOurs = VerifyHelper.FileMatchesHex(Product.ExePath, manifest.GuiweiExeHash);
                    }
                    else if (!manifest.Exists)
                    {
                        byte[] payload = VerifyHelper.ReadEmbeddedPayload();
                        if (payload != null)
                        {
                            string payloadHash = VerifyHelper.ToHex(VerifyHelper.Sha256(payload));
                            string fileHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(Product.ExePath));
                            exeOurs = string.Equals(payloadHash, fileHash, StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }

                bool existingInstall = manifest.Exists || exeOurs;
                state.ExistingInstall = existingInstall;

                bool desktopOurs = ShortcutHelper.IsOurs(Product.DesktopShortcutPath, "");
                state.DesktopOurs = desktopOurs;
                if (existingInstall)
                {
                    state.DesktopDefault = manifest.Exists ? (manifest.DesktopShortcut && desktopOurs) : desktopOurs;
                }
                else
                {
                    state.DesktopDefault = true;
                }

                string runValue;
                bool runExists = RegistryUtil.TryGetRunValue(out runValue);
                bool runOurs = runExists && Product.IsOwnedRunCommand(runValue);
                state.StartupOurs = runOurs;
                state.RunConflict = runExists && !runOurs;
                if (existingInstall)
                {
                    state.StartupDefault = runOurs;
                }
                else
                {
                    state.StartupDefault = !state.RunConflict;
                }
            }
            catch
            {
                state.DesktopDefault = true;
                state.StartupDefault = true;
            }
            return state;
        }

        private static void ReplaceFileWithRetry(string tempPath, string targetPath, bool targetExists)
        {
            Exception last = null;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                try
                {
                    if (targetExists)
                    {
                        try
                        {
                            File.Replace(tempPath, targetPath, null, true);
                        }
                        catch (PlatformNotSupportedException)
                        {
                            File.Copy(tempPath, targetPath, true);
                            File.Delete(tempPath);
                        }
                        catch (IOException)
                        {
                            File.Copy(tempPath, targetPath, true);
                            File.Delete(tempPath);
                        }
                    }
                    else
                    {
                        File.Move(tempPath, targetPath);
                    }
                    return;
                }
                catch (IOException ex)
                {
                    last = ex;
                    Thread.Sleep(140);
                }
                catch (UnauthorizedAccessException ex)
                {
                    last = ex;
                    Thread.Sleep(140);
                }
            }
            throw new SetupException("替换文件失败：" + targetPath + "：" + (last != null ? last.Message : "未知错误"), last);
        }

        private static void WriteBytesTransactional(string path, byte[] data, InstallTransaction tx)
        {
            bool existed = File.Exists(path);
            string tempPath = path + ".guiwei-" + Guid.NewGuid().ToString("N") + ".tmp";

            if (existed)
            {
                byte[] backup = File.ReadAllBytes(path);
                FileAttributes attributes = File.GetAttributes(path);
                tx.Add("还原文件 " + Path.GetFileName(path), delegate
                {
                    try
                    {
                        if (File.Exists(path))
                        {
                            File.SetAttributes(path, FileAttributes.Normal);
                        }
                    }
                    catch
                    {
                    }
                    File.WriteAllBytes(path, backup);
                    try
                    {
                        File.SetAttributes(path, attributes);
                    }
                    catch
                    {
                    }
                });
                if ((attributes & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                }
            }
            else
            {
                tx.Add("删除文件 " + Path.GetFileName(path), delegate
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                });
            }

            try
            {
                using (FileStream stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(data, 0, data.Length);
                    stream.Flush(true);
                }
                ReplaceFileWithRetry(tempPath, path, existed);
            }
            catch (SetupException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new SetupException("无法写入 " + path + "：" + ex.Message, ex);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                }
            }
        }

        // Explorer caches icons by their location. A new image gets a new path on upgrade.
        private static string PrepareBrand(InstallTransaction tx)
        {
            byte[] bytes;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Guiwei.Brand"))
            using (var buffer = new MemoryStream())
            {
                if (stream == null) throw new SetupException("安装包中缺少应用图标。");
                stream.CopyTo(buffer);
                bytes = buffer.ToArray();
            }
            string hash = VerifyHelper.ToHex(VerifyHelper.Sha256(bytes)).ToUpperInvariant();
            string dir = Path.Combine(Product.LocalAppData, "GuiweiDesktop", "Icons");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                tx.Add("清理图标缓存目录", delegate { TryDeleteEmptyDirectory(dir); });
            }
            string path = Path.Combine(dir, "Guiwei-" + hash.Substring(0,16) + ".ico");
            if (File.Exists(path))
            {
                if (!VerifyHelper.HexEquals(hash,VerifyHelper.ToHex(VerifyHelper.Sha256File(path))))
                    path = Path.Combine(dir, "Guiwei-" + hash + "-" + Guid.NewGuid().ToString("N") + ".ico");
                else return path;
            }
            WriteBytesTransactional(path,bytes,tx);
            return path;
        }

        private static bool ApplyShortcut(
            InstallTransaction tx,
            string lnkPath,
            string expectedArgs,
            bool wantCreate,
            List<string> warnings,
            string locationLabel,
            string brandPath,
            out bool conflict)
        {
            conflict = false;
            bool existed = File.Exists(lnkPath);
            ShortcutInfo info = existed ? ShortcutHelper.Read(lnkPath) : null;
            bool ours = existed && ShortcutHelper.Matches(info, Product.ExePath, expectedArgs);

            if (!wantCreate)
            {
                if (ours)
                {
                    byte[] backup = File.ReadAllBytes(lnkPath);
                    tx.Add("还原快捷方式 " + Path.GetFileName(lnkPath), delegate { File.WriteAllBytes(lnkPath, backup); });
                    File.Delete(lnkPath);
                }
                return false;
            }

            if (existed && !ours)
            {
                conflict = true;
                warnings.Add(locationLabel + "已存在同名快捷方式「" + Path.GetFileName(lnkPath) + "」，已保留原文件，未覆盖。");
                return false;
            }

            string dir = Path.GetDirectoryName(lnkPath);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
                tx.Add("移除新建的文件夹 " + dir, delegate { TryDeleteEmptyDirectory(dir); });
            }

            string tempPath = Path.Combine(dir, "~GuiweiSetup_" + Guid.NewGuid().ToString("N") + ".lnk");
            if (existed)
            {
                byte[] backup = File.ReadAllBytes(lnkPath);
                tx.Add("还原快捷方式 " + Path.GetFileName(lnkPath), delegate { File.WriteAllBytes(lnkPath, backup); });
            }
            else
            {
                tx.Add("删除快捷方式 " + Path.GetFileName(lnkPath), delegate
                {
                    if (File.Exists(lnkPath))
                    {
                        File.Delete(lnkPath);
                    }
                });
            }

            try
            {
                string description = string.Equals(expectedArgs, "--settings", StringComparison.Ordinal) ? "归位设置" : "归位";
                ShortcutHelper.Create(
                    tempPath,
                    Product.ExePath,
                    expectedArgs,
                    Product.InstallDir,
                    description,
                    brandPath + ",0");
                ReplaceFileWithRetry(tempPath, lnkPath, existed);
                if (!ShortcutHelper.IsOurs(lnkPath, expectedArgs))
                {
                    throw new SetupException(locationLabel + "快捷方式保存后校验失败，请检查文件夹权限。");
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                }
            }
            return true;
        }

        public static InstallResult Install(bool wantDesktopShortcut, bool wantStartup, Action<string> progress)
        {
            if (progress == null)
            {
                progress = delegate(string message) { };
            }

            SetupManifest previous = RegistryUtil.ReadManifest();

            byte[] payload = VerifyHelper.ReadEmbeddedPayload();
            if (payload == null || !VerifyHelper.HasMz(payload))
            {
                throw new SetupException("安装包不完整：找不到有效的内嵌程序数据。");
            }

            string selfPath;
            byte[] selfBytes;
            try
            {
                selfPath = ProcessHelper.GetSelfExePath();
                selfBytes = File.ReadAllBytes(selfPath);
            }
            catch (Exception ex)
            {
                throw new SetupException("无法读取安装器自身，安装未开始：" + ex.Message, ex);
            }

            string localAppData = Product.LocalAppData;
            if (string.IsNullOrEmpty(localAppData))
            {
                throw new SetupException("无法确定当前用户的本地应用数据目录，安装未开始。");
            }

            if (Directory.Exists(Product.ExePath))
            {
                throw new SetupException("安装位置中存在同名文件夹，无法继续安装。");
            }
            if (Directory.Exists(Product.UninstallerPath))
            {
                throw new SetupException("卸载程序位置被同名文件夹占用，无法继续安装。");
            }
            if (File.Exists(Product.InstallDir))
            {
                throw new SetupException("安装位置被同名文件占用，无法继续安装。");
            }

            string payloadHash = VerifyHelper.ToHex(VerifyHelper.Sha256(payload));
            string selfHash = VerifyHelper.ToHex(VerifyHelper.Sha256(selfBytes));

            bool exeExists = File.Exists(Product.ExePath);
            bool uninstallerExists = File.Exists(Product.UninstallerPath);
            bool exeOurs = false;
            bool uninstallerOurs = false;

            if (exeExists)
            {
                try
                {
                    string existingHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(Product.ExePath));
                    if (previous.Exists && VerifyHelper.IsSha256Hex(previous.GuiweiExeHash))
                    {
                        exeOurs = VerifyHelper.HexEquals(existingHash, previous.GuiweiExeHash);
                        if (!exeOurs)
                        {
                            throw new SetupException("安装位置中的 Guiwei.exe 与安装清单记录的哈希不一致。为避免覆盖其他文件，安装已停止。");
                        }
                    }
                    else if (previous.Exists)
                    {
                        exeOurs = VerifyHelper.HexEquals(existingHash, payloadHash);
                        if (!exeOurs)
                        {
                            throw new SetupException("安装位置中的 Guiwei.exe 与安装清单记录不一致。为避免覆盖其他文件，安装已停止。");
                        }
                    }
                    else
                    {
                        exeOurs = VerifyHelper.HexEquals(existingHash, payloadHash);
                    }
                }
                catch (SetupException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new SetupException("无法读取安装位置中的现有文件，安装未开始：" + ex.Message, ex);
                }
            }

            if (uninstallerExists)
            {
                try
                {
                    string existingHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(Product.UninstallerPath));
                    if (previous.Exists && VerifyHelper.IsSha256Hex(previous.UninstallerHash))
                    {
                        uninstallerOurs = VerifyHelper.HexEquals(existingHash, previous.UninstallerHash);
                        if (!uninstallerOurs)
                        {
                            throw new SetupException("安装位置中的 Uninstall.exe 与安装清单记录的哈希不一致。为避免覆盖其他文件，安装已停止。");
                        }
                    }
                    else if (previous.Exists)
                    {
                        uninstallerOurs = VerifyHelper.HexEquals(existingHash, selfHash);
                        if (!uninstallerOurs)
                        {
                            throw new SetupException("安装位置中的 Uninstall.exe 与安装清单记录不一致。为避免覆盖其他文件，安装已停止。");
                        }
                    }
                    else
                    {
                        uninstallerOurs = VerifyHelper.HexEquals(existingHash, selfHash);
                    }
                }
                catch (SetupException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    throw new SetupException("无法读取安装位置中的现有卸载程序，安装未开始：" + ex.Message, ex);
                }
            }

            if (exeExists && !exeOurs)
            {
                throw new SetupException("安装位置已存在同名文件 Guiwei.exe。为避免覆盖无关文件，安装已停止。");
            }
            if (uninstallerExists && !uninstallerOurs)
            {
                throw new SetupException("安装位置已存在同名文件 Uninstall.exe。为避免覆盖无关文件，安装已停止。");
            }

            string runValue;
            bool runExists = RegistryUtil.TryGetRunValue(out runValue);
            bool runOurs = runExists && Product.IsOwnedRunCommand(runValue);
            if (wantStartup && runExists && !runOurs)
            {
                throw new SetupException("开机自启项「GuiweiDesktop」已被其他程序占用。为避免覆盖原有启动项，安装已停止。");
            }

            progress("正在检查运行状态…");
            if (exeExists)
            {
                ProcessHelper.EnsureNotRunning(Product.ExePath, progress);
            }

            InstallTransaction tx = new InstallTransaction();
            try
            {
                string installDir = Product.InstallDir;
                bool installDirExisted = Directory.Exists(installDir);
                bool installDirCreatedByUs = IsDefaultInstallDir() &&
                    (!installDirExisted || (previous.Exists && previous.InstallDirCreatedByUs));
                if (!installDirExisted)
                {
                    progress("正在准备安装目录…");
                    Directory.CreateDirectory(installDir);
                }
                if (!installDirExisted && installDirCreatedByUs)
                {
                    tx.Add("移除新建的安装目录", delegate { TryDeleteEmptyDirectory(installDir); });
                }

                progress("正在安装归位程序…");
                WriteBytesTransactional(Product.ExePath, payload, tx);
                WriteBytesTransactional(Product.UninstallerPath, selfBytes, tx);

                progress("正在创建快捷方式…");
                List<string> warnings = new List<string>();
                bool startMenuExisted = Directory.Exists(Product.StartMenuDir);
                bool startMenuCreatedNow = false;
                if (!startMenuExisted)
                {
                    Directory.CreateDirectory(Product.StartMenuDir);
                    startMenuCreatedNow = true;
                    tx.Add("移除新建的开始菜单文件夹", delegate { TryDeleteEmptyDirectory(Product.StartMenuDir); });
                }
                bool startMenuFolderCreatedByUs = previous.Exists
                    ? (previous.StartMenuFolderCreated || startMenuCreatedNow)
                    : startMenuCreatedNow;

                string brandPath = PrepareBrand(tx);
                bool desktopConflict = false;
                bool desktopOwned = ApplyShortcut(
                    tx, Product.DesktopShortcutPath, "", wantDesktopShortcut, warnings, "桌面", brandPath, out desktopConflict);
                bool startMenuConflict = false;
                bool startMenuOwned = ApplyShortcut(
                    tx, Product.StartMenuShortcutPath, "", true, warnings, "开始菜单", brandPath, out startMenuConflict);
                bool settingsConflict = false;
                bool settingsOwned = ApplyShortcut(
                    tx, Product.SettingsShortcutPath, "--settings", true, warnings, "开始菜单", brandPath, out settingsConflict);

                progress("正在写入开机自启与卸载信息…");
                bool startupOwned = false;
                if (wantStartup)
                {
                    RegistryUtil.SetRunValueTransactional(Product.BuildRunCommand(), tx);
                    startupOwned = true;
                }
                else if (runOurs)
                {
                    RegistryUtil.DeleteRunValueTransactional(tx);
                }

                new Guiwei.CommandAlias(Product.ExePath).Upgrade(delegate(string path, byte[] bytes)
                {
                    WriteBytesTransactional(path,bytes,tx);
                });
                SetupManifest next = new SetupManifest();
                next.Exists = true;
                next.Version = Product.Version;
                next.DesktopShortcut = desktopOwned;
                next.StartMenuShortcut = startMenuOwned;
                next.SettingsShortcut = settingsOwned;
                next.StartMenuFolderCreated = startMenuFolderCreatedByUs;
                next.StartupEnabled = wantStartup;
                next.StartupOwned = startupOwned;
                next.GuiweiExeOwned = true;
                next.UninstallerOwned = true;
                next.GuiweiExeHash = payloadHash;
                next.UninstallerHash = selfHash;
                next.InstallDirCreatedByUs = installDirCreatedByUs;

                RegistryUtil.WriteManifestTransactional(next, tx);
                RegistryUtil.WriteUninstallEntryTransactional(tx);

                InstallResult result = new InstallResult();
                result.DesktopShortcutCreated = desktopOwned;
                result.DesktopConflict = desktopConflict;
                result.StartMenuShortcutCreated = startMenuOwned;
                result.SettingsShortcutCreated = settingsOwned;
                result.StartMenuConflict = startMenuConflict || settingsConflict;
                result.StartupEnabled = startupOwned;
                result.Warnings = warnings;
                if(startMenuOwned) ShortcutHelper.NotifyIcon(Product.StartMenuShortcutPath);
                if(settingsOwned) ShortcutHelper.NotifyIcon(Product.SettingsShortcutPath);
                if (desktopOwned)
                {
                    ShortcutHelper.NotifyDesktopLink(true);
                }
                progress("安装完成");
                return result;
            }
            catch (Exception ex)
            {
                List<string> failures = tx.Rollback();
                bool clean = failures.Count == 0;
                string message = ex.Message;
                if (!clean)
                {
                    message += "\n\n以下更改未能自动还原：" + string.Join("，", failures.ToArray());
                }
                throw new SetupException(message, ex, clean);
            }
        }
    }

    internal static class UninstallEngine
    {
        public static void PrepareAndLaunchCleanup(Action<string> progress)
        {
            if (progress == null)
            {
                progress = delegate(string message) { };
            }

            progress("正在检查正在运行的程序…");
            if (File.Exists(Product.ExePath))
            {
                ProcessHelper.EnsureNotRunning(Product.ExePath, progress);
            }

            progress("正在准备清理程序…");
            string selfPath;
            try
            {
                selfPath = ProcessHelper.GetSelfExePath();
            }
            catch (Exception ex)
            {
                throw new SetupException("无法确定卸载程序位置，卸载未开始：" + ex.Message, ex);
            }

            string tempDir = Path.GetTempPath();
            if (string.IsNullOrEmpty(tempDir) || !Directory.Exists(tempDir))
            {
                throw new SetupException("无法访问当前用户的临时目录，卸载未开始。");
            }

            string sourcePath = selfPath;
            try
            {
                SetupManifest manifest = RegistryUtil.ReadManifest();
                if (IsValidManifest(manifest))
                {
                    string selfHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(selfPath));
                    if (!VerifyHelper.HexEquals(selfHash, manifest.UninstallerHash))
                    {
                        if (VerifyHelper.FileMatchesHex(Product.UninstallerPath, manifest.UninstallerHash))
                        {
                            sourcePath = Product.UninstallerPath;
                        }
                    }
                }
            }
            catch
            {
            }

            string tempExe = Path.Combine(tempDir, "GuiweiSetup_" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                File.Copy(sourcePath, tempExe, false);
            }
            catch (Exception ex)
            {
                try
                {
                    if (File.Exists(tempExe))
                    {
                        File.Delete(tempExe);
                    }
                }
                catch
                {
                }
                throw new SetupException("无法创建临时清理程序，卸载未开始：" + ex.Message, ex);
            }

            try
            {
                int pid = Process.GetCurrentProcess().Id;
                ProcessStartInfo info = new ProcessStartInfo(tempExe, "--cleanup " + pid.ToString(CultureInfo.InvariantCulture));
                info.UseShellExecute = false;
                info.WorkingDirectory = tempDir;
                Process started = Process.Start(info);
                if (started == null)
                {
                    throw new SetupException("无法启动临时清理程序，卸载未开始。");
                }
                started.Dispose();
            }
            catch (SetupException)
            {
                TryDeleteFile(tempExe);
                throw;
            }
            catch (Exception ex)
            {
                TryDeleteFile(tempExe);
                throw new SetupException("无法启动临时清理程序，卸载未开始：" + ex.Message, ex);
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }

        private static void WaitForProcessExit(int pid)
        {
            if (pid <= 0)
            {
                return;
            }
            try
            {
                int selfPid = Process.GetCurrentProcess().Id;
                if (pid == selfPid)
                {
                    return;
                }
                using (Process process = Process.GetProcessById(pid))
                {
                    if (process.Id != selfPid)
                    {
                        process.WaitForExit(15000);
                    }
                }
            }
            catch
            {
            }
        }

        private static bool DeleteFileWithRetry(string path, int attempts)
        {
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                try
                {
                    if (!File.Exists(path))
                    {
                        return true;
                    }
                    FileAttributes attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReadOnly) != 0)
                    {
                        File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
                    }
                    File.Delete(path);
                    return true;
                }
                catch (IOException)
                {
                    Thread.Sleep(150);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(150);
                }
            }
            return !File.Exists(path);
        }

        private static bool IsValidManifest(SetupManifest manifest)
        {
            return manifest != null &&
                manifest.Exists &&
                VerifyHelper.IsSha256Hex(manifest.GuiweiExeHash) &&
                VerifyHelper.IsSha256Hex(manifest.UninstallerHash);
        }

        private static bool IsTempCleanupCopyPath(string path, string tempDir)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(tempDir))
                {
                    return false;
                }
                string fullPath = Path.GetFullPath(path);
                string fullTemp = Path.GetFullPath(tempDir);
                string pathDir = Path.GetDirectoryName(fullPath);
                if (string.IsNullOrEmpty(pathDir))
                {
                    return false;
                }
                string normalizedDir = pathDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string normalizedTemp = fullTemp.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!string.Equals(normalizedDir, normalizedTemp, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                return IsOwnTempCopyName(Path.GetFileName(fullPath));
            }
            catch
            {
                return false;
            }
        }

        private static bool CleanupShortcut(
            string path,
            string expectedArgs,
            SetupManifest manifest,
            bool manifestOwnedFlag,
            List<string> errors)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }
                if (!ShortcutHelper.IsOurs(path, expectedArgs))
                {
                    return false;
                }
                if (manifest.Exists && !manifestOwnedFlag)
                {
                    return false;
                }
                File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                errors.Add("无法移除快捷方式「" + Path.GetFileName(path) + "」：" + ex.Message);
                return false;
            }
        }

        private static bool IsOwnTempCopyName(string name)
        {
            const string prefix = "GuiweiSetup_";
            const string suffix = ".exe";
            if (name == null || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (name.Length != prefix.Length + 32 + suffix.Length)
            {
                return false;
            }
            for (int i = prefix.Length; i < prefix.Length + 32; i++)
            {
                char c = name[i];
                bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!isHex)
                {
                    return false;
                }
            }
            return true;
        }

        private static void CleanupOldTempCopies(string expectedHash)
        {
            if (!VerifyHelper.IsSha256Hex(expectedHash))
            {
                return;
            }
            try
            {
                string tempDir = Path.GetTempPath();
                if (string.IsNullOrEmpty(tempDir) || !Directory.Exists(tempDir))
                {
                    return;
                }
                string normalizedTemp = Path.GetFullPath(tempDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string current;
                try
                {
                    current = Path.GetFullPath(ProcessHelper.GetSelfExePath());
                }
                catch
                {
                    current = "";
                }
                string[] candidates = Directory.GetFiles(tempDir, "GuiweiSetup_*.exe");
                for (int i = 0; i < candidates.Length; i++)
                {
                    try
                    {
                        if (!IsOwnTempCopyName(Path.GetFileName(candidates[i])))
                        {
                            continue;
                        }
                        string candidatePath = Path.GetFullPath(candidates[i]);
                        string candidateDir = Path.GetDirectoryName(candidatePath);
                        if (string.IsNullOrEmpty(candidateDir) ||
                            !string.Equals(
                                candidateDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                                normalizedTemp,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (!string.IsNullOrEmpty(current) &&
                            string.Equals(candidatePath, current, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        if (!VerifyHelper.FileMatchesHex(candidatePath, expectedHash))
                        {
                            continue;
                        }
                        File.Delete(candidates[i]);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public static int Cleanup(int waitPid)
        {
            SetupManifest manifest = RegistryUtil.ReadManifest();
            if (!IsValidManifest(manifest))
            {
                return 1;
            }

            string selfPath;
            try
            {
                selfPath = ProcessHelper.GetSelfExePath();
            }
            catch
            {
                return 1;
            }

            string tempDir = Path.GetTempPath();
            if (string.IsNullOrEmpty(tempDir) || !Directory.Exists(tempDir))
            {
                return 1;
            }
            if (!IsTempCleanupCopyPath(selfPath, tempDir))
            {
                return 1;
            }

            string selfHash;
            try
            {
                selfHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(selfPath));
            }
            catch
            {
                return 1;
            }
            if (!VerifyHelper.HexEquals(selfHash, manifest.UninstallerHash))
            {
                return 1;
            }

            WaitForProcessExit(waitPid);

            manifest = RegistryUtil.ReadManifest();
            if (!IsValidManifest(manifest) || !VerifyHelper.HexEquals(selfHash, manifest.UninstallerHash))
            {
                return 1;
            }
            List<string> errors = new List<string>();

            try
            {
                if (File.Exists(Product.ExePath))
                {
                    ProcessHelper.EnsureNotRunning(Product.ExePath, null);
                }
            }
            catch
            {
                return 1;
            }

            try { new Guiwei.CommandAlias(Product.ExePath).Uninstall(); }
            catch (Exception ex) { errors.Add("清理命令行入口失败：" + ex.Message); }

            if (CleanupShortcut(Product.DesktopShortcutPath, "", manifest, manifest.DesktopShortcut, errors))
            {
                ShortcutHelper.NotifyDesktopLink(false);
            }
            bool removedStartMenu = CleanupShortcut(
                Product.StartMenuShortcutPath, "", manifest, manifest.StartMenuShortcut, errors);
            bool removedSettings = CleanupShortcut(
                Product.SettingsShortcutPath, "--settings", manifest, manifest.SettingsShortcut, errors);

            bool startMenuFolderOwned = manifest.Exists ? manifest.StartMenuFolderCreated : (removedStartMenu || removedSettings);
            if (startMenuFolderOwned && Directory.Exists(Product.StartMenuDir))
            {
                try
                {
                    if (Directory.GetFileSystemEntries(Product.StartMenuDir).Length == 0)
                    {
                        Directory.Delete(Product.StartMenuDir, false);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add("无法移除开始菜单文件夹：" + ex.Message);
                }
            }

            try
            {
                string runValue;
                if (RegistryUtil.TryGetRunValue(out runValue) && Product.IsOwnedRunCommand(runValue))
                {
                    RegistryUtil.DeleteRunValueRaw();
                }
            }
            catch (Exception ex)
            {
                errors.Add("无法移除开机自启项：" + ex.Message);
            }

            bool exeRemovalOk = true;
            try
            {
                if (File.Exists(Product.ExePath))
                {
                    string fileHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(Product.ExePath));
                    if (!VerifyHelper.HexEquals(fileHash, manifest.GuiweiExeHash))
                    {
                        exeRemovalOk = false;
                        errors.Add("安装目录中的 Guiwei.exe 与安装清单记录的哈希不一致，已保留该文件。");
                    }
                    else
                    {
                        if (!DeleteFileWithRetry(Product.ExePath, 40))
                        {
                            exeRemovalOk = false;
                            errors.Add("无法移除安装文件 Guiwei.exe。");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                exeRemovalOk = false;
                errors.Add("无法移除安装文件 Guiwei.exe：" + ex.Message);
            }

            bool uninstallerRemovalOk = true;
            try
            {
                if (File.Exists(Product.UninstallerPath))
                {
                    string fileHash = VerifyHelper.ToHex(VerifyHelper.Sha256File(Product.UninstallerPath));
                    if (!VerifyHelper.HexEquals(fileHash, manifest.UninstallerHash))
                    {
                        uninstallerRemovalOk = false;
                        errors.Add("安装目录中的 Uninstall.exe 与安装清单记录的哈希不一致，已保留该文件。");
                    }
                    else
                    {
                        if (!DeleteFileWithRetry(Product.UninstallerPath, 40))
                        {
                            uninstallerRemovalOk = false;
                            errors.Add("无法移除安装文件 Uninstall.exe。");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                uninstallerRemovalOk = false;
                errors.Add("无法移除安装文件 Uninstall.exe：" + ex.Message);
            }

            bool filesRemoved = exeRemovalOk && uninstallerRemovalOk;
            bool allowDeleteInstallDir = manifest.InstallDirCreatedByUs && InstallEngine.IsDefaultInstallDir();
            if (filesRemoved && allowDeleteInstallDir && Directory.Exists(Product.InstallDir))
            {
                try
                {
                    if (Directory.GetFileSystemEntries(Product.InstallDir).Length == 0)
                    {
                        Directory.Delete(Product.InstallDir, false);
                    }
                }
                catch (Exception ex)
                {
                    errors.Add("无法移除安装目录：" + ex.Message);
                }
            }

            if (filesRemoved)
            {
                try
                {
                    if (!RegistryUtil.CleanupUninstallEntry())
                    {
                        errors.Add("部分卸载注册表项未能移除。");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add("无法移除卸载注册表项：" + ex.Message);
                }
                try
                {
                    if (!RegistryUtil.CleanupManifestKey())
                    {
                        errors.Add("部分安装清单项未能移除。");
                    }
                }
                catch (Exception ex)
                {
                    errors.Add("无法移除安装清单：" + ex.Message);
                }
            }
            else
            {
                errors.Add("安装文件未能全部移除，已保留卸载入口，请关闭占用后重试。");
            }

            CleanupOldTempCopies(selfHash);
            return errors.Count == 0 ? 0 : 1;
        }
    }

    internal static class Theme
    {
        public static readonly FontFamily Font = new FontFamily("Microsoft YaHei");
        public static readonly Color AccentColor = Color.FromRgb(0x57, 0x48, 0xCF);
        public static readonly Color MistColor = Color.FromRgb(0xF4, 0xF6, 0xF9);
        public static readonly Color InkColor = Color.FromRgb(0x18, 0x2C, 0x42);
        public static readonly Color MutedColor = Color.FromRgb(0x5E, 0x6E, 0x7E);
        public static readonly Color LineColor = Color.FromRgb(0xDE, 0xE6, 0xED);
        public static readonly Color TrackColor = Color.FromRgb(0xE6, 0xEE, 0xF1);
        public static readonly Color AccentHoverColor = Color.FromRgb(0x66, 0x55, 0xDE);
        public static readonly Color AccentPressedColor = Color.FromRgb(0x42, 0x33, 0xB5);
        public static readonly Color SecondaryHoverColor = Color.FromRgb(0xEF, 0xF5, 0xF4);
        public static readonly Color SecondaryPressedColor = Color.FromRgb(0xE2, 0xEE, 0xEB);
        public static readonly Color InkHoverColor = Color.FromRgb(0x24, 0x40, 0x5A);
        public static readonly Color InkPressedColor = Color.FromRgb(0x0E, 0x20, 0x33);

        public static readonly SolidColorBrush AccentBrush = MakeBrush(AccentColor);
        public static readonly SolidColorBrush MistBrush = MakeBrush(MistColor);
        public static readonly SolidColorBrush InkBrush = MakeBrush(InkColor);
        public static readonly SolidColorBrush MutedBrush = MakeBrush(MutedColor);
        public static readonly SolidColorBrush LineBrush = MakeBrush(LineColor);
        public static readonly SolidColorBrush TrackBrush = MakeBrush(TrackColor);
        public static readonly SolidColorBrush AccentHoverBrush = MakeBrush(AccentHoverColor);
        public static readonly SolidColorBrush AccentPressedBrush = MakeBrush(AccentPressedColor);
        public static readonly SolidColorBrush SecondaryHoverBrush = MakeBrush(SecondaryHoverColor);
        public static readonly SolidColorBrush SecondaryPressedBrush = MakeBrush(SecondaryPressedColor);
        public static readonly SolidColorBrush InkHoverBrush = MakeBrush(InkHoverColor);
        public static readonly SolidColorBrush InkPressedBrush = MakeBrush(InkPressedColor);

        private static SolidColorBrush MakeBrush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public static ControlTemplate MakeButtonTemplate(Brush hoverBrush, Brush pressedBrush)
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));

            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            presenter.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
            border.AppendChild(presenter);

            template.VisualTree = border;

            Trigger hover = new Trigger();
            hover.Property = UIElement.IsMouseOverProperty;
            hover.Value = true;
            hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBrush, "bd"));
            template.Triggers.Add(hover);

            Trigger pressed = new Trigger();
            pressed.Property = ButtonBase.IsPressedProperty;
            pressed.Value = true;
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, pressedBrush, "bd"));
            template.Triggers.Add(pressed);

            Trigger disabled = new Trigger();
            disabled.Property = UIElement.IsEnabledProperty;
            disabled.Value = false;
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.55, "bd"));
            template.Triggers.Add(disabled);

            return template;
        }

    }

    internal sealed class SetupWindow : Window
    {
        private enum ButtonKind
        {
            Secondary,
            Primary,
            Ink
        }

        private readonly bool uninstallMode;
        private bool blockClose;
        private int exitCode;
        private Grid contentHost;
        private TextBlock progressStatus;
        private TextBox installDirBox;

        public int ExitCodeValue
        {
            get { return exitCode; }
        }

        public SetupWindow(bool uninstallMode)
        {
            this.uninstallMode = uninstallMode;
            Title = uninstallMode ? "卸载归位" : "安装归位";
            Rect workArea = SystemParameters.WorkArea;
            double maxWidth = workArea.Width > 0 ? workArea.Width : 800;
            double maxHeight = workArea.Height > 0 ? workArea.Height : 560;
            MaxWidth = maxWidth;
            MaxHeight = maxHeight;
            Width = Math.Min(800, maxWidth);
            Height = Math.Min(560, maxHeight);
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.MistBrush;
            FontFamily = Theme.Font;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;

            BuildLayout();

            if (uninstallMode)
            {
                ShowUninstallPage();
            }
            else
            {
                ShowInstallPage();
            }
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (blockClose)
            {
                e.Cancel = true;
            }
            base.OnClosing(e);
        }

        private void BuildLayout()
        {
            Grid root = new Grid();
            root.Background = Theme.MistBrush;

            RowDefinition topRow = new RowDefinition();
            topRow.Height = new GridLength(62);
            root.RowDefinitions.Add(topRow);
            RowDefinition bodyRow = new RowDefinition();
            bodyRow.Height = new GridLength(1, GridUnitType.Star);
            root.RowDefinitions.Add(bodyRow);

            Grid top = new Grid();
            top.Margin = new Thickness(36, 16, 36, 0);
            top.VerticalAlignment = VerticalAlignment.Center;
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;
            Guiwei.Emblem mark = new Guiwei.Emblem(30);
            mark.Margin = new Thickness(0, 0, 10, 0);
            mark.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(mark);
            TextBlock brandName = MakeText("归位", 20, Theme.InkBrush, FontWeights.Bold);
            brandName.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(brandName);
            TextBlock wizard = MakeText("  ·  " + (uninstallMode ? "卸载向导" : "安装向导"), 13, Theme.MutedBrush, FontWeights.Normal);
            wizard.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(wizard);
            top.Children.Add(brand);

            TextBlock meta = MakeText("v" + Product.Version + "  ·  当前用户安装", 11.5, Theme.MutedBrush, FontWeights.Normal);
            meta.VerticalAlignment = VerticalAlignment.Center;
            meta.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(meta, 1);
            top.Children.Add(meta);
            root.Children.Add(top);

            contentHost = new Grid();
            contentHost.Margin = new Thickness(36, 4, 36, 28);
            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            ScrollViewer scroller = new ScrollViewer();
            scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroller.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            scroller.VerticalContentAlignment = VerticalAlignment.Stretch;
            scroller.Focusable = false;
            scroller.Content = root;
            scroller.SizeChanged += delegate
            {
                double viewportHeight = scroller.ViewportHeight > 0 ? scroller.ViewportHeight : scroller.ActualHeight;
                if (viewportHeight > 0)
                {
                    root.MinHeight = viewportHeight;
                }
            };
            Content = Guiwei.Caption.Frame(this, scroller, Theme.MistBrush, Theme.InkBrush, false);
        }

        private void SetPage(UIElement page)
        {
            contentHost.Children.Clear();
            contentHost.Children.Add(page);
        }

        private static TextBlock MakeText(string text, double fontSize, Brush brush, FontWeight weight)
        {
            TextBlock block = new TextBlock();
            block.Text = text == null ? "" : text;
            block.FontFamily = Theme.Font;
            block.FontSize = fontSize;
            block.Foreground = brush;
            block.FontWeight = weight;
            return block;
        }

        private static Grid CreateCard(out Border card)
        {
            Grid host = new Grid();
            host.VerticalAlignment = VerticalAlignment.Center;

            Border shadow = new Border();
            shadow.Background = Brushes.White;
            shadow.CornerRadius = new CornerRadius(18);
            shadow.Margin = new Thickness(2, 3, 2, 0);
            DropShadowEffect effect = new DropShadowEffect();
            effect.Color = Color.FromRgb(0x18, 0x2C, 0x42);
            effect.BlurRadius = 28;
            effect.ShadowDepth = 8;
            effect.Direction = 270;
            effect.Opacity = 0.12;
            shadow.Effect = effect;
            host.Children.Add(shadow);

            card = new Border();
            card.Background = Brushes.White;
            card.CornerRadius = new CornerRadius(18);
            card.BorderBrush = Theme.LineBrush;
            card.BorderThickness = new Thickness(1);
            card.Padding = new Thickness(32, 26, 32, 26);
            host.Children.Add(card);
            return host;
        }

        private static StackPanel MakeSectionLabel(string text)
        {
            StackPanel panel = new StackPanel();
            panel.Orientation = Orientation.Horizontal;
            panel.Margin = new Thickness(0, 16, 0, 6);

            Border bar = new Border();
            bar.Width = 3;
            bar.Height = 13;
            bar.CornerRadius = new CornerRadius(1.5);
            bar.Background = Theme.AccentBrush;
            bar.Margin = new Thickness(0, 2, 7, 0);
            bar.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(bar);

            TextBlock label = MakeText(text, 12, Theme.AccentBrush, FontWeights.Bold);
            label.VerticalAlignment = VerticalAlignment.Center;
            panel.Children.Add(label);
            return panel;
        }

        private static Grid MakeBulletRow(string text)
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 2, 0, 2);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border dot = new Border();
            dot.Width = 5;
            dot.Height = 5;
            dot.CornerRadius = new CornerRadius(1.5);
            dot.Background = Theme.AccentBrush;
            dot.HorizontalAlignment = HorizontalAlignment.Left;
            dot.VerticalAlignment = VerticalAlignment.Top;
            dot.Margin = new Thickness(2, 7, 0, 0);
            row.Children.Add(dot);

            TextBlock textBlock = MakeText(text, 12.5, Theme.InkBrush, FontWeights.Normal);
            textBlock.TextWrapping = TextWrapping.Wrap;
            textBlock.LineHeight = 20;
            Grid.SetColumn(textBlock, 1);
            row.Children.Add(textBlock);
            return row;
        }

        private static Grid MakeFooter(StackPanel buttons, string noteText)
        {
            Grid footer = new Grid();
            footer.Margin = new Thickness(0, 18, 0, 0);
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (!string.IsNullOrEmpty(noteText))
            {
                TextBlock note = MakeText(noteText, 11.5, Theme.MutedBrush, FontWeights.Normal);
                note.VerticalAlignment = VerticalAlignment.Center;
                note.TextWrapping = TextWrapping.Wrap;
                note.Margin = new Thickness(0, 0, 14, 0);
                footer.Children.Add(note);
            }

            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(buttons, 1);
            footer.Children.Add(buttons);
            return footer;
        }

        private static Button MakeButton(string text, ButtonKind kind)
        {
            Button button = new Button();
            button.Content = text;
            button.FontFamily = Theme.Font;
            button.FontSize = 13.5;
            button.FontWeight = FontWeights.SemiBold;
            button.Padding = new Thickness(22, 9, 22, 10);
            button.MinWidth = 96;
            button.Cursor = Cursors.Hand;
            button.FocusVisualStyle = null;

            if (kind == ButtonKind.Primary)
            {
                button.Background = Theme.AccentBrush;
                button.Foreground = Brushes.White;
                button.BorderThickness = new Thickness(0);
                button.Template = Theme.MakeButtonTemplate(Theme.AccentHoverBrush, Theme.AccentPressedBrush);
            }
            else if (kind == ButtonKind.Ink)
            {
                button.Background = Theme.InkBrush;
                button.Foreground = Brushes.White;
                button.BorderThickness = new Thickness(0);
                button.Template = Theme.MakeButtonTemplate(Theme.InkHoverBrush, Theme.InkPressedBrush);
            }
            else
            {
                button.Background = Brushes.White;
                button.Foreground = Theme.InkBrush;
                button.BorderBrush = Theme.LineBrush;
                button.BorderThickness = new Thickness(1);
                button.Template = Theme.MakeButtonTemplate(Theme.SecondaryHoverBrush, Theme.SecondaryPressedBrush);
            }
            return button;
        }

        private void Pump()
        {
            try
            {
                DispatcherFrame frame = new DispatcherFrame();
                Dispatcher.BeginInvoke(
                    DispatcherPriority.Background,
                    new DispatcherOperationCallback(delegate(object state)
                    {
                        ((DispatcherFrame)state).Continue = false;
                        return null;
                    }),
                    frame);
                Dispatcher.PushFrame(frame);
            }
            catch
            {
            }
        }

        private void ShowInstallPage()
        {
            Border card;
            Grid host = CreateCard(out card);
            StackPanel root = new StackPanel();
            card.Child = root;

            Grid hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Guiwei.Emblem mark = new Guiwei.Emblem(64);
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.Margin = new Thickness(0, 0, 18, 0);
            hero.Children.Add(mark);

            StackPanel heroText = new StackPanel();
            heroText.VerticalAlignment = VerticalAlignment.Center;
            TextBlock title = MakeText("安装归位", 24, Theme.InkBrush, FontWeights.Bold);
            heroText.Children.Add(title);
            TextBlock subtitle = MakeText("双击恢复桌面图标，保留你习惯的排列。", 13, Theme.MutedBrush, FontWeights.Normal);
            subtitle.Margin = new Thickness(0, 6, 0, 0);
            subtitle.TextWrapping = TextWrapping.Wrap;
            heroText.Children.Add(subtitle);
            Grid.SetColumn(heroText, 1);
            hero.Children.Add(heroText);
            root.Children.Add(hero);

            root.Children.Add(MakeSectionLabel("安装说明"));
            root.Children.Add(MakeBulletRow("仅安装给当前用户，无需管理员权限。"));
            root.Children.Add(MakeBulletRow("自动创建桌面与开始菜单快捷方式，并开启开机自启（可在设置中关闭）。"));
            root.Children.Add(MakeBulletRow("卸载时只移除程序与安装器创建的入口，桌面布局数据会保留。"));

            root.Children.Add(MakeSectionLabel("安装位置"));
            Border locationBox = new Border();
            locationBox.Background = Theme.MistBrush;
            locationBox.CornerRadius = new CornerRadius(10);
            locationBox.Padding = new Thickness(14, 10, 14, 11);
            StackPanel locationStack = new StackPanel();

            Grid dirRow = new Grid();
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox dirBox = new TextBox();
            dirBox.FontFamily = Theme.Font;
            dirBox.FontSize = 12.5;
            dirBox.Foreground = Theme.InkBrush;
            dirBox.Background = Brushes.White;
            dirBox.BorderBrush = Theme.LineBrush;
            dirBox.BorderThickness = new Thickness(1);
            dirBox.Padding = new Thickness(9, 6, 9, 7);
            dirBox.VerticalContentAlignment = VerticalAlignment.Center;
            dirBox.Text = InstallPath.Current;
            installDirBox = dirBox;
            dirRow.Children.Add(dirBox);

            Button browse = MakeButton("浏览…", ButtonKind.Secondary);
            browse.Margin = new Thickness(8, 0, 0, 0);
            browse.Padding = new Thickness(16, 6, 16, 7);
            browse.MinWidth = 82;
            browse.FontSize = 12.5;
            browse.VerticalAlignment = VerticalAlignment.Center;
            browse.Click += delegate
            {
                string initialDir = dirBox.Text == null ? "" : dirBox.Text.Trim();
                if (initialDir.Length == 0 || !Directory.Exists(initialDir))
                {
                    string current = InstallPath.Current;
                    if (!string.IsNullOrEmpty(current) && Directory.Exists(current))
                    {
                        initialDir = current;
                    }
                    else
                    {
                        string fallback = InstallPath.Default;
                        initialDir = (!string.IsNullOrEmpty(fallback) && Directory.Exists(fallback)) ? fallback : "";
                    }
                }
                using (System.Windows.Forms.FolderBrowserDialog dialog = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dialog.Description = "选择归位的安装文件夹";
                    dialog.ShowNewFolderButton = true;
                    if (initialDir.Length > 0)
                    {
                        dialog.SelectedPath = initialDir;
                    }
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        dirBox.Text = dialog.SelectedPath;
                    }
                }
            };
            Grid.SetColumn(browse, 1);
            dirRow.Children.Add(browse);
            locationStack.Children.Add(dirRow);

            Button restoreDefault = MakeButton("恢复默认", ButtonKind.Secondary);
            restoreDefault.HorizontalAlignment = HorizontalAlignment.Right;
            restoreDefault.Margin = new Thickness(0, 8, 0, 0);
            restoreDefault.Padding = new Thickness(14, 5, 14, 6);
            restoreDefault.MinWidth = 0;
            restoreDefault.FontSize = 11.5;
            restoreDefault.Click += delegate { dirBox.Text = InstallPath.Default; };
            locationStack.Children.Add(restoreDefault);

            TextBlock dataNote = MakeText(
                "布局数据保存在 " + Product.DataDir + "，卸载时保留。",
                11.5,
                Theme.MutedBrush,
                FontWeights.Normal);
            dataNote.TextWrapping = TextWrapping.Wrap;
            dataNote.Margin = new Thickness(0, 4, 0, 0);
            locationStack.Children.Add(dataNote);
            locationBox.Child = locationStack;
            root.Children.Add(locationBox);

            Button cancel = MakeButton("取消", ButtonKind.Secondary);
            cancel.Click += delegate { Close(); };
            Button install = MakeButton("安装", ButtonKind.Primary);
            install.Margin = new Thickness(10, 0, 0, 0);
            install.Click += delegate { StartInstall(); };
            StackPanel buttons = new StackPanel();
            buttons.Children.Add(cancel);
            buttons.Children.Add(install);
            root.Children.Add(MakeFooter(buttons, "仅供当前用户安装 · 不联网"));

            SetPage(host);
        }

        private TextBlock ShowProgressPage(string title, string initialStatus)
        {
            Border card;
            Grid host = CreateCard(out card);
            StackPanel root = new StackPanel();
            root.HorizontalAlignment = HorizontalAlignment.Center;
            root.Margin = new Thickness(0, 22, 0, 22);
            card.Child = root;

            Guiwei.Emblem mark = new Guiwei.Emblem(54);
            mark.HorizontalAlignment = HorizontalAlignment.Center;
            mark.Margin = new Thickness(0, 0, 0, 18);
            root.Children.Add(mark);

            TextBlock titleBlock = MakeText(title, 22, Theme.InkBrush, FontWeights.Bold);
            titleBlock.HorizontalAlignment = HorizontalAlignment.Center;
            root.Children.Add(titleBlock);

            progressStatus = MakeText(initialStatus, 13, Theme.MutedBrush, FontWeights.Normal);
            progressStatus.HorizontalAlignment = HorizontalAlignment.Center;
            progressStatus.Margin = new Thickness(0, 9, 0, 0);
            root.Children.Add(progressStatus);

            ProgressBar bar = new ProgressBar();
            bar.Width = 360;
            bar.Height = 6;
            bar.IsIndeterminate = true;
            bar.Foreground = Theme.AccentBrush;
            bar.Background = Theme.TrackBrush;
            bar.BorderThickness = new Thickness(0);
            bar.Margin = new Thickness(0, 26, 0, 0);
            bar.HorizontalAlignment = HorizontalAlignment.Center;
            root.Children.Add(bar);

            SetPage(host);
            return progressStatus;
        }

        private void ShowFinishPage(InstallResult result)
        {
            Border card;
            Grid host = CreateCard(out card);
            StackPanel root = new StackPanel();
            card.Child = root;

            Grid hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Guiwei.Emblem mark = new Guiwei.Emblem(58);
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.Margin = new Thickness(0, 0, 18, 0);
            hero.Children.Add(mark);
            StackPanel heroText = new StackPanel();
            heroText.VerticalAlignment = VerticalAlignment.Center;
            TextBlock title = MakeText("安装完成", 24, Theme.InkBrush, FontWeights.Bold);
            heroText.Children.Add(title);
            TextBlock subtitle = MakeText("归位 v" + Product.Version + " 已安装，随时可以开始整理桌面。", 13, Theme.MutedBrush, FontWeights.Normal);
            subtitle.Margin = new Thickness(0, 6, 0, 0);
            subtitle.TextWrapping = TextWrapping.Wrap;
            heroText.Children.Add(subtitle);
            Grid.SetColumn(heroText, 1);
            hero.Children.Add(heroText);
            root.Children.Add(hero);

            root.Children.Add(MakeSectionLabel("安装摘要"));
            Border summaryBox = new Border();
            summaryBox.Background = Theme.MistBrush;
            summaryBox.CornerRadius = new CornerRadius(10);
            summaryBox.Padding = new Thickness(14, 10, 14, 10);
            StackPanel summary = new StackPanel();

            summary.Children.Add(MakeBulletRow("程序位置：" + Product.ExePath));

            string desktopLine;
            if (result.DesktopShortcutCreated)
            {
                desktopLine = "桌面快捷方式：已创建";
            }
            else if (result.DesktopConflict)
            {
                desktopLine = "桌面快捷方式：已有同名文件，已保留原文件，未覆盖";
            }
            else
            {
                desktopLine = "桌面快捷方式：未创建";
            }
            summary.Children.Add(MakeBulletRow(desktopLine));

            string startMenuLine;
            if (result.StartMenuConflict)
            {
                startMenuLine = "开始菜单：部分同名快捷方式已保留，未覆盖";
            }
            else if (result.StartMenuShortcutCreated && result.SettingsShortcutCreated)
            {
                startMenuLine = "开始菜单：已创建「归位」与「归位设置」";
            }
            else
            {
                startMenuLine = "开始菜单：快捷方式未创建";
            }
            summary.Children.Add(MakeBulletRow(startMenuLine));

            string startupLine = result.StartupEnabled
                ? "开机自启：已开启（登录后在后台运行，可在设置中关闭）"
                : "开机自启：未开启（可在设置中开启）";
            summary.Children.Add(MakeBulletRow(startupLine));
            summaryBox.Child = summary;
            root.Children.Add(summaryBox);

            if (result.Warnings != null && result.Warnings.Count > 0)
            {
                StackPanel warningPanel = new StackPanel();
                warningPanel.Margin = new Thickness(0, 10, 0, 0);
                for (int i = 0; i < result.Warnings.Count; i++)
                {
                    TextBlock warning = MakeText("提示：" + result.Warnings[i], 11.5, Theme.MutedBrush, FontWeights.Normal);
                    warning.TextWrapping = TextWrapping.Wrap;
                    warning.LineHeight = 19;
                    warning.Margin = new Thickness(0, 2, 0, 0);
                    warningPanel.Children.Add(warning);
                }
                root.Children.Add(warningPanel);
            }

            Button done = MakeButton("完成", ButtonKind.Secondary);
            done.Click += delegate { Close(); };
            Button openSettings = MakeButton("打开设置", ButtonKind.Primary);
            openSettings.Margin = new Thickness(10, 0, 0, 0);
            openSettings.Click += delegate { OpenSettings(); };
            StackPanel buttons = new StackPanel();
            buttons.Children.Add(done);
            buttons.Children.Add(openSettings);
            root.Children.Add(MakeFooter(buttons, "布局数据保存在 " + Product.DataDir));

            SetPage(host);
        }

        private void ShowMessagePage(
            string title,
            string subtitle,
            string detail,
            string primaryText,
            Action primaryAction,
            string secondaryText,
            Action secondaryAction)
        {
            Border card;
            Grid host = CreateCard(out card);
            StackPanel root = new StackPanel();
            card.Child = root;

            Grid hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Guiwei.Emblem mark = new Guiwei.Emblem(48);
            mark.VerticalAlignment = VerticalAlignment.Top;
            mark.Margin = new Thickness(0, 2, 16, 0);
            hero.Children.Add(mark);

            StackPanel texts = new StackPanel();
            texts.VerticalAlignment = VerticalAlignment.Center;
            TextBlock titleBlock = MakeText(title, 22, Theme.InkBrush, FontWeights.Bold);
            texts.Children.Add(titleBlock);
            TextBlock subtitleBlock = MakeText(subtitle, 12.5, Theme.MutedBrush, FontWeights.Normal);
            subtitleBlock.TextWrapping = TextWrapping.Wrap;
            subtitleBlock.Margin = new Thickness(0, 6, 0, 0);
            texts.Children.Add(subtitleBlock);
            Grid.SetColumn(texts, 1);
            hero.Children.Add(texts);
            root.Children.Add(hero);

            Border detailBox = new Border();
            detailBox.Background = Theme.MistBrush;
            detailBox.CornerRadius = new CornerRadius(10);
            detailBox.Padding = new Thickness(14, 11, 14, 11);
            detailBox.Margin = new Thickness(0, 18, 0, 0);
            ScrollViewer scroll = new ScrollViewer();
            scroll.MaxHeight = 150;
            scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            TextBlock detailText = MakeText(detail, 12.5, Theme.InkBrush, FontWeights.Normal);
            detailText.TextWrapping = TextWrapping.Wrap;
            detailText.LineHeight = 21;
            scroll.Content = detailText;
            detailBox.Child = scroll;
            root.Children.Add(detailBox);

            StackPanel buttons = new StackPanel();
            Button secondary = MakeButton(secondaryText, ButtonKind.Secondary);
            secondary.Click += delegate
            {
                if (secondaryAction != null)
                {
                    secondaryAction();
                }
            };
            buttons.Children.Add(secondary);
            Button primary = MakeButton(primaryText, ButtonKind.Primary);
            primary.Margin = new Thickness(10, 0, 0, 0);
            primary.Click += delegate
            {
                if (primaryAction != null)
                {
                    primaryAction();
                }
            };
            buttons.Children.Add(primary);
            root.Children.Add(MakeFooter(buttons, ""));

            SetPage(host);
        }

        private void ShowInstallErrorPage(string message, bool rollbackClean)
        {
            string subtitle = rollbackClean
                ? "本次安装没有完成，已撤销全部改动，没有留下半成品文件。"
                : "本次安装没有完成，部分改动可能未能自动还原。";
            ShowMessagePage(
                "安装没有完成",
                subtitle,
                message,
                "重试",
                delegate { ShowInstallPage(); },
                "关闭",
                delegate { Close(); });
        }

        private void ShowUninstallPage()
        {
            Border card;
            Grid host = CreateCard(out card);
            StackPanel root = new StackPanel();
            card.Child = root;

            Grid hero = new Grid();
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Guiwei.Emblem mark = new Guiwei.Emblem(58);
            mark.VerticalAlignment = VerticalAlignment.Center;
            mark.Margin = new Thickness(0, 0, 18, 0);
            hero.Children.Add(mark);
            StackPanel heroText = new StackPanel();
            heroText.VerticalAlignment = VerticalAlignment.Center;
            TextBlock title = MakeText("卸载归位", 24, Theme.InkBrush, FontWeights.Bold);
            heroText.Children.Add(title);
            TextBlock subtitle = MakeText("移除仅为你当前用户安装的归位 v" + Product.Version, 13, Theme.MutedBrush, FontWeights.Normal);
            subtitle.Margin = new Thickness(0, 6, 0, 0);
            heroText.Children.Add(subtitle);
            Grid.SetColumn(heroText, 1);
            hero.Children.Add(heroText);
            root.Children.Add(hero);

            root.Children.Add(MakeSectionLabel("将会移除"));
            root.Children.Add(MakeBulletRow("安装的归位程序与卸载程序。"));
            root.Children.Add(MakeBulletRow("安装器创建的开始菜单快捷方式与桌面快捷方式。"));
            root.Children.Add(MakeBulletRow("开机自启项，以及应用列表中的卸载入口。"));

            root.Children.Add(MakeSectionLabel("将会保留"));
            Border keepBox = new Border();
            keepBox.Background = Theme.MistBrush;
            keepBox.CornerRadius = new CornerRadius(10);
            keepBox.Padding = new Thickness(14, 10, 14, 11);
            StackPanel keepStack = new StackPanel();
            TextBlock keepLabel = MakeText("你的桌面布局与数据会保留在：", 12, Theme.InkBrush, FontWeights.SemiBold);
            keepStack.Children.Add(keepLabel);
            TextBlock keepPath = MakeText(Product.DataDir, 12.5, Theme.AccentBrush, FontWeights.SemiBold);
            keepPath.TextWrapping = TextWrapping.Wrap;
            keepPath.Margin = new Thickness(0, 4, 0, 0);
            keepStack.Children.Add(keepPath);
            TextBlock keepNote = MakeText("卸载不会删除这个目录，也不会清理安装目录中的其他文件。", 11.5, Theme.MutedBrush, FontWeights.Normal);
            keepNote.TextWrapping = TextWrapping.Wrap;
            keepNote.Margin = new Thickness(0, 4, 0, 0);
            keepStack.Children.Add(keepNote);
            keepBox.Child = keepStack;
            root.Children.Add(keepBox);

            Button cancel = MakeButton("取消", ButtonKind.Secondary);
            cancel.Click += delegate { Close(); };
            Button uninstall = MakeButton("卸载", ButtonKind.Ink);
            uninstall.Margin = new Thickness(10, 0, 0, 0);
            uninstall.Click += delegate { StartUninstall(); };
            StackPanel buttons = new StackPanel();
            buttons.Children.Add(cancel);
            buttons.Children.Add(uninstall);
            root.Children.Add(MakeFooter(buttons, "卸载前会先请求运行中的归位正常退出"));

            SetPage(host);
        }

        private void ShowUninstallErrorPage(string message)
        {
            ShowMessagePage(
                "暂时无法卸载",
                "卸载尚未开始清理任何文件与设置。",
                message,
                "返回",
                delegate { ShowUninstallPage(); },
                "关闭",
                delegate { Close(); });
        }

        private void StartInstall()
        {
            string selectedDir = installDirBox != null ? installDirBox.Text : InstallPath.Current;
            try
            {
                InstallPath.Select(selectedDir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    ex.Message,
                    "归位",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            blockClose = true;
            ShowProgressPage("正在安装归位", "正在检查安装环境…");
            Pump();

            InstallResult result = null;
            string error = null;
            bool rollbackClean = true;
            try
            {
                var options = InstallEngine.GetInitialState();
                result = InstallEngine.Install(true, options.ExistingInstall ? options.StartupOurs : true, delegate(string message)
                {
                    if (progressStatus != null)
                    {
                        progressStatus.Text = message;
                    }
                    Pump();
                });
            }
            catch (SetupException ex)
            {
                error = ex.Message;
                rollbackClean = ex.RollbackClean;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                rollbackClean = false;
            }
            finally
            {
                blockClose = false;
            }

            if (result != null)
            {
                ShowFinishPage(result);
            }
            else
            {
                ShowInstallErrorPage(error == null ? "未知错误" : error, rollbackClean);
            }
        }

        private void StartUninstall()
        {
            blockClose = true;
            ShowProgressPage("正在卸载归位", "正在检查正在运行的程序…");
            Pump();

            string error = null;
            try
            {
                UninstallEngine.PrepareAndLaunchCleanup(delegate(string message)
                {
                    if (progressStatus != null)
                    {
                        progressStatus.Text = message;
                    }
                    Pump();
                });
            }
            catch (SetupException ex)
            {
                error = ex.Message;
            }
            catch (Exception ex)
            {
                error = "无法开始卸载：" + ex.Message;
            }
            finally
            {
                blockClose = false;
            }

            if (error != null)
            {
                ShowUninstallErrorPage(error);
                return;
            }

            exitCode = 0;
            Close();
        }

        private void OpenSettings()
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo(Product.ExePath, "--settings");
                info.UseShellExecute = false;
                info.WorkingDirectory = Product.InstallDir;
                Process started = Process.Start(info);
                if (started == null)
                {
                    throw new InvalidOperationException("未能启动归位设置。");
                }
                started.Dispose();
                exitCode = 0;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    this,
                    "无法打开归位设置：" + ex.Message + "\n\n你仍可以从开始菜单打开「归位设置」。",
                    "归位",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}
