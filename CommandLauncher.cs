using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;

// The file name selects a registered operation. Never interpret user input as a shell command.
internal static class CommandLauncher
{
    private static bool Matches(string names,string name)
    {
        return Array.Exists(names.Split(','),item=>string.Equals(item,name,StringComparison.OrdinalIgnoreCase));
    }

    private static string Display(string names)
    {
        return names.Length==0 ? "未设置独立命令" : names.Replace(",","、");
    }

    public static int Main(string[] args)
    {
        try
        {
            string exe=Assembly.GetExecutingAssembly().Location;
            string name=Path.GetFileNameWithoutExtension(exe);
            string[] data=File.ReadAllLines(Path.Combine(Path.GetDirectoryName(exe),"..","command.v1"),Encoding.UTF8);
            bool legacy=data.Length==6 && (data[0]=="Guiwei1" || data[0]=="Guiwei2");
            if ((!legacy && (data.Length!=8 || data[0]!="Guiwei3")) || data[4].Length!=64 ||
                !Path.IsPathRooted(data[2]) || !string.Equals(Path.GetFileName(data[2]),"Guiwei.exe",StringComparison.OrdinalIgnoreCase)
                || !File.Exists(data[2])) return Error(3,"请在归位设置里重新启用命令。");

            string restoreNames=data[1], undoNames=legacy?"":data[6], saveNames=legacy?"":data[7];
            bool restore=Matches(restoreNames,name), undo=Matches(undoNames,name), save=Matches(saveNames,name);
            if ((restore?1:0)+(undo?1:0)+(save?1:0)!=1) return Error(3,"命令名称未注册或重复，请检查归位设置。");
            if (args.Length==1 && (args[0]=="--help" || args[0]=="-h"))
            {
                Console.WriteLine("归位  ·  可直接输入以下任一名称");
                Console.WriteLine("复原布局    "+Display(restoreNames));
                Console.WriteLine("撤销复原    "+Display(undoNames));
                Console.WriteLine("保存布局    "+Display(saveNames)+"  （替换当前屏幕组合的标准布局并记录历史）");
                if (restore)
                {
                    Console.WriteLine("        "+name+" -z     撤销最近一次复原");
                    Console.WriteLine("        "+name+" -s     保存当前布局并记入手动历史");
                    Console.WriteLine("        "+name+" -i     立即复原");
                    Console.WriteLine("        "+name+" -z -i  立即撤销");
                }
                else if (undo) Console.WriteLine("可加 -i 跳过动画。");
                return 0;
            }

            bool instant=false;
            foreach (string arg in args)
            {
                if (restore && args.Length==1 && (arg=="-s" || arg=="--save")) save=true;
                else if (restore && !undo && (arg=="-z" || arg=="--undo")) undo=true;
                else if (!save && !instant && (arg=="-i" || arg=="--instant")) instant=true;
                else return Error(2,"用法 "+name+(save?"":restore?" [-z] [-i] 或 "+name+" -s":" [-i]"));
            }
            string operation=save?"--save":undo?"--undo":"--restore";
            if (!save && (instant || data[3]=="1")) operation+=" --instant";
            var start=new ProcessStartInfo(data[2],operation);
            start.UseShellExecute=false;
            start.WorkingDirectory=Path.GetDirectoryName(data[2]);
            using (var app=Process.Start(start))
            {
                app.WaitForExit();
                switch (app.ExitCode)
                {
                    case 0:
                        if (save) Console.WriteLine("已保存当前屏幕组合的标准布局，并记入手动历史。");
                        return 0;
                    case 2: return Error(2,"当前归位版本不支持该操作，请检查安装版本。");
                    case 4: return Error(4,"当前屏幕组合没有标准布局，请先保存一次。");
                    case 5: return Error(5,"归位正在执行桌面操作，请稍后重试。");
                    case 6: return Error(6,"未收到归位的确认，请检查桌面和后台版本。");
                    case 7: return Error(7,"没有可撤销的复原记录。");
                    case 8: return Error(8,"显示器组合与复原时不同，请切回原组合后撤销。");
                    default: return Error(1,(save?"保存":undo?"撤销":"复原")+"未完成，请检查归位中的运行状态。");
                }
            }
        }
        catch (Exception) { return Error(3,"无法启动归位，请在设置里重新启用命令。"); }
    }

    static int Error(int code,string message) { Console.Error.WriteLine(message); return code; }
}
