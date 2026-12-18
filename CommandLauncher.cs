using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

// Console subsystem entry point. Its filename is the user's chosen command.
// Only the two fixed argument lists below ever reach Guiwei.exe.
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
                Console.WriteLine("归位  ·  " + name + "  复原当前屏幕组合的图标位置");
                Console.WriteLine("        " + name + " --instant  本次跳过动画");
                return 0;
            }
            if (args.Length > 1 || (args.Length == 1 && args[0] != "--instant"))
                return Error(2, "用法 " + name + " [--instant]");
            string config = Path.Combine(Path.GetDirectoryName(exe), "..", "command.v1");
            string[] data = File.ReadAllLines(config, Encoding.UTF8);
            if (data.Length != 6 || data[0] != "Guiwei1" ||
                !string.Equals(data[1], name, StringComparison.OrdinalIgnoreCase) || data[4].Length != 64 ||
                !Path.IsPathRooted(data[2]) || !string.Equals(Path.GetFileName(data[2]), "Guiwei.exe", StringComparison.OrdinalIgnoreCase)
                || !File.Exists(data[2])) return Error(3, "请在归位设置里重新启用命令。");
            var start = new ProcessStartInfo(data[2], args.Length == 1 || data[3] == "1" ? "--restore --instant" : "--restore");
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
                    default: return Error(1, "复原未完成，请检查桌面自动排列、可用空间或归位中的运行状态。");
                }
            }
        }
        catch (Exception) { return Error(3,"无法启动归位，请在设置里重新启用命令。"); }
    }

    static int Error(int code,string message) { Console.Error.WriteLine(message); return code; }
}
