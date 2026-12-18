using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GuiweiSetup
{
    /// <summary>
    /// 安装路径独立验证入口。全部规则通过纯函数与模拟文件系统/注册表值验证，
    /// 不读写真实注册表，不创建或清理任何真实安装目录，不运行安装器或主程序。
    /// </summary>
    public static class PathTests
    {
        private static int assertions = 0;

        public static int Main(string[] args)
        {
            try
            {
                RunCase("默认安装目录", TestDefault);
                RunCase("路径规范化：中文、空格、末尾反斜杠与拒绝项", TestNormalize);
                RunCase("文件系统与已安装状态校验", TestValidateWithFakeFileSystem);
                RunCase("Current 优先级与旧版清单兼容", TestCurrentResolution);
                RunCase("Select 进程内选择、失败不改状态与恢复默认", TestSelectState);
                RunCase("命令行 Run 与卸载带引号", TestCommandQuoting);
                RunCase("卸载不依赖自身 exe 路径（临时副本使用已安装目录）", TestUninstallDirectory);
                RunCase("旧版升级与先卸载再改目录", TestLegacyUpgrade);

                Console.WriteLine("PATH TESTS PASSED: assertions=" + assertions.ToString(CultureInfo.InvariantCulture));
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("TEST FAILURE: " + ex.ToString());
                return 1;
            }
        }

        private static void RunCase(string name, Action test)
        {
            int before = assertions;
            test();
            Console.WriteLine("[PASS] " + name + " (+" + (assertions - before).ToString(CultureInfo.InvariantCulture) + ")");
        }

        private static void Check(bool condition, string message)
        {
            assertions++;
            if (!condition)
            {
                throw new Exception("断言失败: " + (message == null ? "" : message));
            }
        }

        private static void CheckEqual(string expected, string actual, string label)
        {
            Check(string.Equals(expected, actual, StringComparison.Ordinal),
                label + " 期望=" + (expected ?? "<null>") + " 实际=" + (actual ?? "<null>"));
        }

        private static void CheckContains(string text, string part, string label)
        {
            string value = text == null ? "" : text;
            Check(value.IndexOf(part, StringComparison.Ordinal) >= 0,
                label + " 应包含「" + part + "」，实际=" + value);
        }

        private static void CheckNotContains(string text, string part, string label)
        {
            string value = text == null ? "" : text;
            Check(value.IndexOf(part, StringComparison.Ordinal) < 0,
                label + " 不应包含「" + part + "」，实际=" + value);
        }

        private static SetupException ExpectSetupException(Action action, string label)
        {
            Check(action != null, label + " 的待测操作不能为空");
            try
            {
                action();
            }
            catch (SetupException ex)
            {
                assertions++;
                return ex;
            }
            catch (Exception ex)
            {
                throw new Exception("断言失败: " + label + " 期望抛出 SetupException，实际抛出 " +
                    ex.GetType().FullName + ": " + ex.Message, ex);
            }
            throw new Exception("断言失败: " + label + " 期望抛出 SetupException，但未抛出异常");
        }

        private static void TestDefault()
        {
            string expected = Path.Combine(Product.LocalAppData, "Programs", "GuiweiDesktop");
            CheckEqual(expected, InstallPath.Default, "Default 应使用 Product.LocalAppData 且不追加子目录");
            Check(!InstallPath.Default.EndsWith("\\", StringComparison.Ordinal), "Default 不应带末尾反斜杠");
            CheckEqual(expected, Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "GuiweiDesktop"), "Default 应与 LOCALAPPDATA 一致");
            CheckEqual("Guiwei.exe", Product.GuiweiFileName, "主程序文件名");
            CheckEqual("Uninstall.exe", Product.UninstallerFileName, "卸载程序文件名");
        }

        private static void TestNormalize()
        {
            string normalized;
            string error;

            Check(InstallPath.TryNormalize("D:\\工具 软件\\归位 桌面\\", out normalized, out error),
                "应接受中文带空格与末尾反斜杠: " + error);
            CheckEqual("D:\\工具 软件\\归位 桌面", normalized, "中文空格路径不应追加内容");

            Check(InstallPath.TryNormalize("d:/工具 软件/归位 桌面///", out normalized, out error),
                "应接受正斜杠与小写盘符: " + error);
            CheckEqual("D:\\工具 软件\\归位 桌面", normalized, "规范化盘符与分隔符");

            Check(InstallPath.TryNormalize("  C:\\Users\\测试 用户\\AppData\\Local\\归位 应用\\  ", out normalized, out error),
                "应接受首尾空白的绝对路径: " + error);
            CheckEqual("C:\\Users\\测试 用户\\AppData\\Local\\归位 应用", normalized, "去除首尾空白与末尾分隔符");

            Check(InstallPath.TryNormalize("D:\\工具\\foo.exe\\子目录", out normalized, out error),
                "仅最终文件夹名以 .exe 结尾才拒绝: " + error);
            CheckEqual("D:\\工具\\foo.exe\\子目录", normalized, "中间片段 .exe 可保留");

            string[] invalidPaths = new string[]
            {
                null,
                "",
                "   ",
                "归位",
                ".\\归位",
                "..\\归位",
                "C:归位",
                "\\归位",
                "/归位",
                "C:",
                "\\\\服务器\\共享\\归位",
                "//服务器/共享/归位",
                "\\\\?\\D:\\归位",
                "\\\\.\\D:\\归位",
                "C:\\",
                "D:\\",
                "C:/",
                "D:\\工具\\..",
                "D:\\工具<",
                "D:\\工具>",
                "D:\\工具\"",
                "D:\\工具|",
                "D:\\工具?",
                "D:\\工具*",
                "D:\\工:具",
                "D:\\工具\u0001",
                "D:\\工具 \\归位",
                "D:\\工具.\\归位",
                "D:\\工具\\点结尾.",
                "D:\\工具\\CON",
                "D:\\工具\\con.txt",
                "D:\\工具\\NUL\\应用",
                "D:\\工具\\PRN",
                "D:\\工具\\AUX",
                "D:\\工具\\COM1",
                "D:\\工具\\LPT9.log",
                "D:\\工具\\Guiwei.exe",
                "D:\\工具\\Guiwei.EXE\\"
            };
            for (int i = 0; i < invalidPaths.Length; i++)
            {
                string bad = invalidPaths[i];
                bool ok = InstallPath.TryNormalize(bad, out normalized, out error);
                Check(!ok, "应拒绝路径: " + (bad ?? "<null>"));
                Check(normalized == null, "拒绝时 normalized 应为 null: " + (bad ?? "<null>"));
                Check(!string.IsNullOrEmpty(error), "拒绝时应给出中文原因: " + (bad ?? "<null>"));
            }

            Check(InstallPath.TryNormalize("D:\\工具\\CONSOLE\\COM10\\归位", out normalized, out error),
                "包含保留名前缀的合法名称不应被误拒绝: " + error);
            CheckEqual("D:\\工具\\CONSOLE\\COM10\\归位", normalized, "合法保留名前缀路径");

            try
            {
                InstallPath.Normalize("相对路径");
                Check(false, "Normalize 遇到无效路径应抛出 SetupException");
            }
            catch (SetupException ex)
            {
                CheckContains(ex.Message, "绝对路径", "Normalize 异常提示");
            }
        }

        private sealed class FakeProbe
        {
            private readonly HashSet<string> directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> inaccessible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> nonEmpty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> unwritable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<string> readyDrives = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public int PathKindCalls = 0;
            public int WriteCalls = 0;

            public FakeProbe()
            {
                readyDrives.Add("C:\\");
                readyDrives.Add("D:\\");
                directories.Add("C:\\");
                directories.Add("D:\\");
            }

            public FakeProbe AddDir(string path)
            {
                directories.Add(path);
                return this;
            }

            public FakeProbe AddFile(string path)
            {
                files.Add(path);
                return this;
            }

            public FakeProbe AddInaccessible(string path)
            {
                inaccessible.Add(path);
                return this;
            }

            public FakeProbe AddNonEmpty(string path)
            {
                directories.Add(path);
                nonEmpty.Add(path);
                return this;
            }

            public FakeProbe AddUnwritable(string path)
            {
                directories.Add(path);
                unwritable.Add(path);
                return this;
            }

            public FakeProbe SetDriveReady(string root, bool ready)
            {
                if (ready)
                {
                    readyDrives.Add(root);
                }
                else
                {
                    readyDrives.Remove(root);
                }
                return this;
            }

            public InstallPathProbe Build()
            {
                InstallPathProbe probe = new InstallPathProbe();
                probe.DriveReady = delegate(string root) { return readyDrives.Contains(root); };
                probe.GetPathKind = delegate(string path)
                {
                    PathKindCalls++;
                    if (directories.Contains(path))
                    {
                        return InstallPath.PathDirectory;
                    }
                    if (files.Contains(path))
                    {
                        return InstallPath.PathFile;
                    }
                    if (inaccessible.Contains(path))
                    {
                        return InstallPath.PathInaccessible;
                    }
                    return InstallPath.PathMissing;
                };
                probe.GetDirectoryEntryState = delegate(string path)
                {
                    if (!directories.Contains(path))
                    {
                        return InstallPath.EntriesError;
                    }
                    return nonEmpty.Contains(path) ? InstallPath.EntriesNonEmpty : InstallPath.EntriesEmpty;
                };
                probe.CanWriteDirectory = delegate(string path)
                {
                    WriteCalls++;
                    return directories.Contains(path) && !unwritable.Contains(path);
                };
                probe.CanCreateSubdirectory = delegate(string path)
                {
                    WriteCalls++;
                    return directories.Contains(path) && !unwritable.Contains(path);
                };
                return probe;
            }
        }

        private static void ExpectValidate(
            string path,
            FakeProbe fake,
            string installedLocation,
            bool manifestExists,
            bool expectedOk,
            string expectedNormalized,
            string expectedErrorPart,
            string label)
        {
            string normalized;
            string error;
            bool ok = InstallPath.TryValidate(path, fake.Build(), installedLocation, manifestExists, out normalized, out error);
            Check(ok == expectedOk, label + " 期望=" + expectedOk.ToString() + " 实际=" + ok.ToString() +
                " 错误=" + (error ?? "<null>"));
            if (expectedOk)
            {
                CheckEqual(expectedNormalized, normalized, label + " 规范化结果");
                Check(error == null, label + " 成功时 error 应为 null");
            }
            else
            {
                Check(normalized == null, label + " 失败时 normalized 应为 null");
                CheckContains(error, expectedErrorPart, label + " 失败原因");
            }
        }

        private static void TestValidateWithFakeFileSystem()
        {
            FakeProbe fake = new FakeProbe();
            fake.AddDir("D:\\工具 软件")
                .AddDir("D:\\工具 软件\\空 目录")
                .AddFile("D:\\工具 软件\\已有文件")
                .AddDir("D:\\工具 软件\\已有资料")
                .AddNonEmpty("D:\\工具 软件\\已有资料")
                .AddDir("D:\\受保护\\归位")
                .AddUnwritable("D:\\受保护")
                .AddUnwritable("D:\\受保护\\归位")
                .AddInaccessible("D:\\工具 软件\\不可访问")
                .AddDir("D:\\工具 软件\\非空新目录")
                .AddNonEmpty("D:\\工具 软件\\非空新目录");

            ExpectValidate("D:\\工具 软件\\归位 应用\\目标目录\\", fake, null, false, true,
                "D:\\工具 软件\\归位 应用\\目标目录", null, "不存在的子目录（上级可写）允许且不自行创建");
            bool stillMissing = fake.Build().GetPathKind("D:\\工具 软件\\归位 应用\\目标目录") == InstallPath.PathMissing;
            Check(stillMissing, "Select/校验不得自行创建安装目录");

            ExpectValidate("D:\\工具 软件\\空 目录", fake, null, false, true,
                "D:\\工具 软件\\空 目录", null, "存在的空目录允许");
            ExpectValidate("D:\\工具 软件\\已有文件", fake, null, false, false,
                null, "文件", "目标是文件而非目录应拒绝");
            ExpectValidate("D:\\工具 软件\\已有文件\\子目录", fake, null, false, false,
                null, "不是文件夹", "上级是文件应拒绝");
            ExpectValidate("D:\\工具 软件\\非空新目录", fake, null, false, false,
                null, "非空", "非空且非已安装目录应拒绝，避免覆盖原有文件");
            ExpectValidate("D:\\工具 软件\\不可访问", fake, null, false, false,
                null, "无法访问", "不可访问目录应拒绝");
            ExpectValidate("D:\\受保护\\归位", fake, null, false, false,
                null, "不可写", "不可写目录应拒绝");
            ExpectValidate("D:\\受保护\\新建\\归位", fake, null, false, false,
                null, "不可写", "上级目录不可写应拒绝");
            ExpectValidate("C:\\", fake, null, false, false,
                null, "根目录", "磁盘根目录应拒绝");
            ExpectValidate("相对\\归位", fake, null, false, false,
                null, "绝对路径", "相对路径应拒绝");
            ExpectValidate("D:\\工具\\归位.exe", fake, null, false, false,
                null, ".exe", ".exe 后缀应拒绝");
            ExpectValidate("E:\\工具\\归位", fake, null, false, false,
                null, "磁盘", "不存在或未就绪的磁盘应拒绝");

            FakeProbe noDrive = new FakeProbe();
            noDrive.SetDriveReady("D:\\", false);
            ExpectValidate("D:\\工具\\归位", noDrive, null, false, false,
                null, "磁盘", "磁盘未就绪应拒绝");

            FakeProbe existing = new FakeProbe();
            existing.AddDir("D:\\工具 软件\\已安装 归位")
                .AddNonEmpty("D:\\工具 软件\\已安装 归位")
                .AddFile("D:\\工具 软件\\已安装 归位\\Guiwei.exe")
                .AddFile("D:\\工具 软件\\已安装 归位\\Uninstall.exe");
            ExpectValidate("D:\\工具 软件\\已安装 归位", existing, "D:\\工具 软件\\已安装 归位", false, true,
                "D:\\工具 软件\\已安装 归位", null, "同一已安装目录的非空文件夹允许覆盖安装");

            FakeProbe manifestExists = new FakeProbe();
            manifestExists.AddDir("D:\\工具 软件\\已安装 归位")
                .AddNonEmpty("D:\\工具 软件\\已安装 归位")
                .AddDir("D:\\工具 软件\\空 新目录");
            ExpectValidate("D:\\工具 软件\\已安装 归位", manifestExists,
                "D:\\工具 软件\\已安装 归位", true, true,
                "D:\\工具 软件\\已安装 归位", null, "有安装清单且目录相同允许升级");
            ExpectValidate("D:\\工具 软件\\空 新目录", manifestExists,
                "D:\\工具 软件\\已安装 归位", true, false,
                null, "先卸载", "有安装清单且选择不同目录必须提示先卸载旧版");
        }

        private static void TestCurrentResolution()
        {
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, null, false),
                "无选择无安装记录时回落默认");
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, null, true),
                "旧版安装清单存在且无 InstallLocation 时兼容默认");
            CheckEqual(InstallPath.Default, InstallPath.ResolveInstalledDirectory(null, true),
                "旧版安装清单兼容默认");
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, "", true),
                "空 InstallLocation 兼容默认");

            CheckEqual("D:\\工具 软件\\归位 桌面",
                InstallPath.ResolveCurrent(null, "D:\\工具 软件\\归位 桌面\\", false),
                "已安装 InstallLocation 只读优先于默认并规范化");
            CheckEqual("C:\\中文 路径\\归位 应用",
                InstallPath.ResolveCurrent(null, "c:/中文 路径/归位 应用/", true),
                "旧版清单与新式 InstallLocation 共存时使用已安装目录");

            CheckEqual("D:\\本次 选择\\归位",
                InstallPath.ResolveCurrent("D:\\本次 选择\\归位\\", "C:\\已安装\\归位", true),
                "本次选择优先于已安装目录");

            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, "C:\\", false),
                "无效磁盘根 InstallLocation 回落默认");
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, "相对\\目录", true),
                "相对 InstallLocation 回落默认");
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, "D:\\工具\\Guiwei.exe", false),
                "带 .exe 后缀的 InstallLocation 回落默认");
            CheckEqual("D:\\已安装 归位",
                InstallPath.ResolveCurrent("相对选择", "D:\\已安装 归位", false),
                "无效本次选择时回落到已安装目录");
            CheckEqual("D:\\已安装 归位",
                InstallPath.ResolveCurrent("D:\\选择\\Guiwei.exe", "D:\\已安装 归位", false),
                "带 .exe 的选择回落到已安装目录");
        }

        private static void TestSelectState()
        {
            string custom = "D:\\工具 软件\\归位 桌面";
            FakeProbe fake = new FakeProbe();
            fake.AddDir("D:\\工具 软件");

            InstallPath.ResetSelection();
            InstallPath.SelectCore(custom + "\\", fake.Build(), null, false);
            CheckEqual(custom, InstallPath.Current, "Select 成功后 Current 为本次选择");
            CheckEqual(custom + "\\Guiwei.exe", InstallPath.ExePath, "ExePath 使用本次选择且不追加目录名");
            CheckEqual(custom + "\\Uninstall.exe", InstallPath.UninstallerPath, "UninstallerPath 使用本次选择");
            CheckEqual("\"" + custom + "\\Guiwei.exe\" --background", InstallPath.BuildRunCommand(),
                "无参 BuildRunCommand 使用 Current");

            SetupException same = ExpectSetupException(delegate
            {
                InstallPath.SelectCore("相对路径", fake.Build(), null, false);
            }, "Select 失败应抛出 SetupException");
            CheckContains(same.Message, "绝对路径", "Select 失败提示");
            CheckEqual(custom, InstallPath.Current, "Select 失败不得改变本进程 Current");

            InstallPath.SelectCore(InstallPath.Default, fake.Build(), null, false);
            CheckEqual(RuntimeNormalize(InstallPath.Default), InstallPath.Current, "恢复默认后 Current 为 Default");

            SetupException legacy = ExpectSetupException(delegate
            {
                InstallPath.SelectCore("D:\\工具 软件\\另一 目录", fake.Build(),
                    "D:\\工具 软件\\归位 桌面", true);
            }, "已安装清单存在且选择不同目录应失败");
            CheckContains(legacy.Message, "先卸载", "换目录提示先卸载");
            CheckContains(legacy.Message, "布局数据", "换目录提示布局数据保留");
            CheckEqual(RuntimeNormalize(InstallPath.Default), InstallPath.Current, "失败后 Current 保持原值");

            InstallPath.ResetSelection();
        }

        private static void TestCommandQuoting()
        {
            string dir = "D:\\Program Files\\归位 应用";
            string run = InstallPath.BuildRunCommand(dir);
            string uninstall = InstallPath.BuildUninstallCommand(dir);
            string runWithSlash = InstallPath.BuildRunCommand(dir + "\\");

            CheckEqual("\"D:\\Program Files\\归位 应用\\Guiwei.exe\" --background", run,
                "Run 命令带引号且保留中文空格");
            CheckEqual(run, runWithSlash, "末尾反斜杠不应产生双反斜杠或额外目录");
            CheckEqual("\"D:\\Program Files\\归位 应用\\Uninstall.exe\" --uninstall", uninstall,
                "卸载命令带引号且保留中文空格");
            CheckEqual("D:\\Program Files\\归位 应用\\Guiwei.exe", InstallPath.ExePathIn(dir),
                "ExePathIn 直接位于所选目录");
            CheckEqual("D:\\Program Files\\归位 应用\\Uninstall.exe", InstallPath.UninstallerPathIn(dir),
                "UninstallerPathIn 直接位于所选目录");

            string exePath;
            string arguments;
            Check(InstallPath.TryParseCommandLine(run, out exePath, out arguments), "应能解析 Run 命令");
            CheckEqual("D:\\Program Files\\归位 应用\\Guiwei.exe", exePath, "解析 Run 可执行路径");
            CheckEqual("--background", arguments, "解析 Run 参数");
            Check(InstallPath.TryParseCommandLine(uninstall, out exePath, out arguments), "应能解析卸载命令");
            CheckEqual("D:\\Program Files\\归位 应用\\Uninstall.exe", exePath, "解析卸载可执行路径");
            CheckEqual("--uninstall", arguments, "解析卸载参数");

            Check(InstallPath.IsOwnedRunCommand(run, dir), "应识别本程序 Run 命令");
            Check(InstallPath.IsOwnedRunCommand("  " + run + "  ", dir), "识别带首尾空白的 Run 命令");
            Check(InstallPath.IsOwnedRunCommand(run.Replace("D:", "d:"), dir), "Run 命令比较不区分大小写");
            Check(!InstallPath.IsOwnedRunCommand(uninstall, dir), "卸载命令不是 Run 命令");
            Check(!InstallPath.IsOwnedRunCommand(InstallPath.BuildRunCommand("E:\\其他 目录"), dir),
                "其他安装目录的 Run 命令不属于当前目录");
            Check(!InstallPath.IsOwnedRunCommand(null, dir), "null 不是 Run 命令");
            Check(InstallPath.IsOwnedUninstallCommand(uninstall, dir), "应识别本程序卸载命令");
            Check(!InstallPath.IsOwnedUninstallCommand(run, dir), "Run 命令不是卸载命令");
            Check(!InstallPath.IsOwnedUninstallCommand(null, dir), "null 不是卸载命令");

            Check(!InstallPath.TryParseCommandLine("", out exePath, out arguments), "空命令行解析失败");
            Check(!InstallPath.TryParseCommandLine("\"\" --exit", out exePath, out arguments), "空引号路径解析失败");
        }

        private static void TestUninstallDirectory()
        {
            string installed = "D:\\工具 软件\\已安装 归位";
            string tempSelf = "C:\\Users\\测试用户\\AppData\\Local\\Temp\\GuiweiSetup_0123456789abcdef0123456789abcdef.exe";
            string resolved = InstallPath.ResolveUninstallDirectory(installed + "\\", false, tempSelf);
            CheckEqual(installed, resolved, "临时副本卸载时应使用注册表记录的已安装目录");
            Check(!string.Equals(resolved, InstallPath.Default, StringComparison.OrdinalIgnoreCase),
                "自定义已安装目录不应回落默认目录");
            Check(!string.Equals(Path.GetDirectoryName(resolved), Path.GetDirectoryName(tempSelf), StringComparison.OrdinalIgnoreCase),
                "卸载目录不得取临时副本自身所在目录");
            CheckEqual(installed, InstallPath.ResolveUninstallDirectory(installed + "\\", true),
                "无自身路径参数时同样使用已安装目录");
            CheckEqual("\"" + installed + "\\Uninstall.exe\" --uninstall",
                InstallPath.BuildUninstallCommand(RuntimeNormalize(installed)),
                "卸载命令指向已安装目录");

            CheckEqual(InstallPath.Default, InstallPath.ResolveUninstallDirectory(null, true, tempSelf),
                "旧版无 InstallLocation 时卸载兼容默认目录而不是临时副本目录");
            CheckEqual(InstallPath.Default, InstallPath.ResolveUninstallDirectory(null, false, tempSelf),
                "无安装记录时卸载回落默认目录而不是临时副本目录");
            CheckEqual(InstallPath.Default, InstallPath.ResolveUninstallDirectory("相对\\目录", true, tempSelf),
                "无效 InstallLocation 时卸载回落默认目录");
        }

        private static string RuntimeNormalize(string path)
        {
            string normalized;
            string error;
            if (!InstallPath.TryNormalize(path, out normalized, out error))
            {
                throw new Exception("测试路径无效: " + path + " " + error);
            }
            return normalized;
        }

        private static void TestLegacyUpgrade()
        {
            string defaultNormalized = RuntimeNormalize(InstallPath.Default);
            FakeProbe legacy = new FakeProbe();
            legacy.AddDir(defaultNormalized)
                .AddNonEmpty(defaultNormalized)
                .AddFile(defaultNormalized + "\\Guiwei.exe")
                .AddFile(defaultNormalized + "\\Uninstall.exe");

            string normalized;
            string error;
            bool ok = InstallPath.TryValidate(InstallPath.Default, legacy.Build(), null, true, out normalized, out error);
            Check(ok, "旧版安装清单存在且选择默认目录应允许升级: " + (error ?? ""));
            CheckEqual(defaultNormalized, normalized, "旧版升级路径保持默认目录");
            CheckEqual(InstallPath.Default, InstallPath.ResolveCurrent(null, null, true),
                "旧版 Setup 清单存在时 Current 兼容默认目录");

            ok = InstallPath.TryValidate(InstallPath.Default, legacy.Build(), defaultNormalized + "\\", true,
                out normalized, out error);
            Check(ok, "旧版安装清单与默认 InstallLocation 同时存在应允许原位升级: " + (error ?? ""));

            FakeProbe attemptingMove = new FakeProbe();
            attemptingMove.AddDir("D:\\工具 软件");
            ok = InstallPath.TryValidate("D:\\工具 软件\\新 目录", attemptingMove.Build(), null, true,
                out normalized, out error);
            Check(!ok, "旧版已安装时不得直接选择新目录升级");
            CheckContains(error, "先卸载", "旧版换目录提示先卸载");
            CheckContains(error, "布局数据", "旧版换目录提示布局数据保留");

            ok = InstallPath.TryValidate("D:\\工具 软件\\新 目录", attemptingMove.Build(), null, false,
                out normalized, out error);
            Check(ok, "卸载后（无安装清单）应允许选择新目录: " + (error ?? ""));
            CheckEqual("D:\\工具 软件\\新 目录", normalized, "卸载后新目录规范化");

            FakeProbe customUpgrade = new FakeProbe();
            customUpgrade.AddDir("D:\\工具 软件\\自定 目录")
                .AddNonEmpty("D:\\工具 软件\\自定 目录")
                .AddFile("D:\\工具 软件\\自定 目录\\Guiwei.exe");
            ok = InstallPath.TryValidate("D:\\工具 软件\\自定 目录", customUpgrade.Build(),
                "D:\\工具 软件\\自定 目录", true, out normalized, out error);
            Check(ok, "新版自定义目录原位升级应允许: " + (error ?? ""));
            CheckEqual("D:\\工具 软件\\自定 目录", normalized, "自定义目录原位升级路径");
        }
    }
}
