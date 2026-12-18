using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace Guiwei
{
    // Accept only a desktop view owned by the interactive shell. Never use the Explorer
    // "Show desktop icons" command or change registry settings, wallpaper or layered styles.
    internal static class DesktopPlane
    {
        [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr window,uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after,int x,int y,int w,int height,uint flags);
        const uint Alpha = 2;
        // At zero alpha the compositor can discard the underlying desktop surface.
        // Keep one alpha step to let Explorer paint while the overlay is in front.
        internal const byte DuringMotion=1;

        internal static IntPtr View()
        {
            var root = GetShellWindow();
            if (root == IntPtr.Zero) return IntPtr.Zero;
            uint shell, owner;
            GetWindowThreadProcessId(root,out shell);
            var host=root;
            var worker=IntPtr.Zero;
            do{
                var view=FindWindowEx(host,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view!=IntPtr.Zero){
                    GetWindowThreadProcessId(view,out owner);
                    if(shell!=0 && shell==owner)return view;
                }
                worker=FindWindowEx(IntPtr.Zero,worker,"WorkerW",null);
                host=worker;
            }while(host!=IntPtr.Zero);
            return IntPtr.Zero;
        }
        internal static IntPtr List(IntPtr view)
        {
            if (view==IntPtr.Zero) return IntPtr.Zero;
            var list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
            uint a,b;
            GetWindowThreadProcessId(view,out a);
            GetWindowThreadProcessId(list,out b);
            return a!=0 && a==b ? list : IntPtr.Zero;
        }
        internal static IntPtr SelectLayer(IntPtr view)
        {
            var list=List(view);
            if(list==IntPtr.Zero || !IsWindowVisible(list))return IntPtr.Zero;
            if(HasOpacity(view,255))return view;
            // Legacy desktop: the icon list is a separate child, with no per-view opacity.
            return (GetWindowLong(view,-20)&0x80000)==0 ? list : IntPtr.Zero;
        }
        static bool SetListVisibility(IntPtr list, bool visible)
        {
            // Only the existing child window, without moving, resizing, activating or reordering it.
            if(!SetWindowPos(list,IntPtr.Zero,0,0,0,0,0x17u|(visible?0x40u:0x80u)))return false;
            return ((GetWindowLong(list,-16)&0x10000000)!=0)==visible;
        }
        internal static bool HasOpacity(IntPtr view,byte expected)
        {
            uint key,flags;byte alpha;
            return view!=IntPtr.Zero && view==View() &&
                GetLayeredWindowAttributes(view,out key,out alpha,out flags) && flags==Alpha && alpha==expected;
        }
        internal static bool Suspend(IntPtr view)
        {
            if(view!=IntPtr.Zero && view==List(View()) && IsWindowVisible(view))return SetListVisibility(view,false);
            return HasOpacity(view,255) && SetLayeredWindowAttributes(view,0,DuringMotion,Alpha) && HasOpacity(view,DuringMotion);
        }
        internal static bool Restore(IntPtr view)
        {
            for(int i=0;i<4;i++){
                var current=View();
                if(view==IntPtr.Zero)return true;
                if(view==List(current)){
                    if((GetWindowLong(view,-16)&0x10000000)!=0 || SetListVisibility(view,true))return true;
                }else{
                    if(view!=current || HasOpacity(view,255)) return true;
                    if(HasOpacity(view,DuringMotion) && SetLayeredWindowAttributes(view,0,255,Alpha) && HasOpacity(view,255)) return true;
                }
                Thread.Sleep(15);
            }
            return false;
        }
    }

    // Handshake before changing opacity. A separate, short-lived copy of this executable
    // can restore only the shell's own desktop view if the caller exits or hangs.
    internal sealed class MotionGuard : IDisposable
    {
        internal const string Switch="--motion-watch";
        const string Prefix=@"Local\Guiwei.Motion.";
        readonly IntPtr view;
        EventWaitHandle ready,done;
        Process helper;
        bool changed;
        readonly Stopwatch timer=new Stopwatch();

        internal MotionGuard(IntPtr view){this.view=view;}
        internal void Arm()
        {
            string token=Guid.NewGuid().ToString("N");
            ready=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+token+".ready");
            done=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+token+".done");
            using(var self=Process.GetCurrentProcess()){
                var psi=new ProcessStartInfo(self.MainModule.FileName,
                    string.Format(CultureInfo.InvariantCulture,"{0} {1} {2} {3}",Switch,self.Id,view.ToInt64(),token));
                psi.UseShellExecute=false;psi.CreateNoWindow=true;psi.WindowStyle=ProcessWindowStyle.Hidden;
                timer.Start();
                helper=Process.Start(psi);
            }
            if(helper==null || !ready.WaitOne(1000) || helper.HasExited)
                throw new InvalidOperationException("桌面显示保护未就绪。");
        }
        internal void Begin()
        {
            if(helper==null || helper.HasExited || timer.ElapsedMilliseconds>1600)
                throw new InvalidOperationException("桌面显示保护超时。");
            changed=true;
            if(!DesktopPlane.Suspend(view)) throw new InvalidOperationException("无法临时切换桌面图标层。");
        }
        internal bool Active {get{return changed && !helper.HasExited && timer.ElapsedMilliseconds<3750;}}
        public void Dispose()
        {
            bool restored=!changed || DesktopPlane.Restore(view);
            changed=false;
            if(done!=null){if(restored)done.Set();done.Dispose();done=null;}
            if(ready!=null){ready.Dispose();ready=null;}
            if(helper!=null){helper.Dispose();helper=null;}
        }

        internal static int Watch(string[] args)
        {
            try{
                int pid;long value;Guid id;
                if(args.Length!=4 || !int.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out pid)
                    || !long.TryParse(args[2],NumberStyles.None,CultureInfo.InvariantCulture,out value)
                    || !Guid.TryParseExact(args[3],"N",out id))return 2;
                var view=new IntPtr(value);
                if(view==IntPtr.Zero || view!=DesktopPlane.SelectLayer(DesktopPlane.View()))return 2;
                using(var parent=Process.GetProcessById(pid))
                using(var self=Process.GetCurrentProcess())
                using(var ready=EventWaitHandle.OpenExisting(Prefix+args[3]+".ready"))
                using(var done=EventWaitHandle.OpenExisting(Prefix+args[3]+".done")){
                    if(parent.SessionId!=self.SessionId || parent.Id==self.Id ||
                        !string.Equals(parent.MainModule.FileName,self.MainModule.FileName,StringComparison.OrdinalIgnoreCase))return 2;
                    var time=Stopwatch.StartNew();
                    ready.Set();
                    try{
                        while(time.ElapsedMilliseconds<4250 && !parent.HasExited){
                            if(done.WaitOne(45))return 0;
                        }
                    }finally{
                        if(!done.WaitOne(0))DesktopPlane.Restore(view);
                    }
                    return 0;
                }
            }catch(Exception){return 2;}
        }
    }
}
