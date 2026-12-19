using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

// Console subsystem entry point. Its filename is the user's chosen command.
// Pass only the validated operation and animation preference to Guiwei.exe.
internal static class CommandLauncher
{
    public static int Main(string[] args)
    {
        try
        {
            string exe = Assembly.GetExecutingAssembly().Location;
            string name = Path.GetFileNameWithoutExtension(exe);
            if (args.Length == 1 && (args[0] == "--help" || args[0] == "-h"))
            {
                Console.WriteLine("归位  ·  " + name + "       复原当前屏幕布局");
                Console.WriteLine("        " + name + " -z    撤销最近一次复原");
                Console.WriteLine("        " + name + " -i    立即复原，跳过动画");
                Console.WriteLine("        " + name + " -z -i 立即撤销，跳过动画");
                return 0;
            }
            bool undo = false, instant = false;
            foreach (var arg in args)
            {
                if (!undo && (arg == "-z" || arg == "--undo")) undo = true;
                else if (!instant && (arg == "-i" || arg == "--instant")) instant = true;
                else return Error(2, "用法 " + name + " [-z] [-i]");
            }
            string config = Path.Combine(Path.GetDirectoryName(exe), "..", "command.v1");
            string[] data = File.ReadAllLines(config, Encoding.UTF8);
            if (data.Length != 6 || (data[0] != "Guiwei1" && data[0] != "Guiwei2") ||
                !Array.Exists(data[1].Split(','), alias=>string.Equals(alias,name,StringComparison.OrdinalIgnoreCase)) || data[4].Length != 64 ||
                !Path.IsPathRooted(data[2]) || !string.Equals(Path.GetFileName(data[2]), "Guiwei.exe", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(data[2])) return Error(3, "请在归位设置里重新启用命令。");
            string operation = undo ? "--undo" : "--restore";
            if (instant || data[3] == "1") operation += " --instant";
            var start = new ProcessStartInfo(data[2], operation);
            start.UseShellExecute = false;
            start.WorkingDirectory = Path.GetDirectoryName(data[2]);
            using (var app = Process.Start(start))
            {
                app.WaitForExit();
                int code = app.ExitCode;
                switch (code)
                {
                    case 0: return 0;
                    case 4: return Error(4, "当前屏幕组合没有标准布局，请在归位中先保存一次。");
                    case 5: return Error(5, "归位正在执行桌面操作，请稍后重试。");
                    case 6: return Error(6, "未收到归位的确认，请检查桌面和后台版本。");
                    case 7: return Error(7, "没有可撤销的复原记录。");
                    case 8: return Error(8, "显示器组合与复原时不同，请切回原组合后撤销。");
                    default: return Error(1, (undo ? "撤销" : "复原") + "未完成，请检查桌面自动排列、可用空间或归位中的运行状态。");
                }
            }
        }
        catch (Exception) { return Error(3,"无法启动归位，请在设置里重新启用命令。"); }
    }

    static int Error(int code,string message) { Console.Error.WriteLine(message); return code; }
}
