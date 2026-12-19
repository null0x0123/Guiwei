using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using RectI=System.Drawing.Rectangle;
using PointI=System.Drawing.Point;
using SizeI=System.Drawing.Size;

namespace Guiwei
{
    // All positions in this file are physical pixels, including negative virtual-desktop origins.
    // One capture of Explorer's transparent list supplies icon, thumbnail, text, shadows and badges.
    internal sealed class Surface : IDisposable
    {
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr h);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, int[] info,uint mode,out IntPtr pixels,IntPtr file,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr h);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int u,int v,uint mode);
        [DllImport("msimg32.dll")] static extern bool AlphaBlend(IntPtr dst,int x,int y,int w,int h,IntPtr src,int u,int v,int sw,int sh,uint blend);
        [DllImport("kernel32.dll",EntryPoint="RtlZeroMemory")] static extern void Zero(IntPtr ptr,UIntPtr len);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RectI r);
        [DllImport("user32.dll")] internal static extern bool RedrawWindow(IntPtr window, IntPtr dirty, IntPtr region, uint flags);
        internal const uint Over=0x01FF0000; // AC_SRC_OVER, full opacity, AC_SRC_ALPHA
        internal readonly RectI Area;
        internal readonly IntPtr DC, Bits;
        readonly IntPtr bitmap,previous;
        bool disposed;
        internal static RectI Bounds(IntPtr list){
            RectI r;
            if(!GetWindowRect(list,out r))throw new InvalidOperationException("无法读取图标窗口边界。");
            return RectI.FromLTRB(r.X,r.Y,r.Width,r.Height);
        }
        internal Surface(RectI area)
        {
            if(area.Width<1 || area.Height<1 || (long)area.Width*area.Height>32000000)
                throw new InvalidOperationException("图标层像素超出预算。");
            Area=area;
            DC=CreateCompatibleDC(IntPtr.Zero);
            bitmap=CreateDIBSection(DC,new int[]{40,area.Width,-area.Height,0x200001,0,0,0,0,0,0,0},0,out Bits,IntPtr.Zero,0);
            if(DC!=IntPtr.Zero && bitmap!=IntPtr.Zero)previous=SelectObject(DC,bitmap);
            if(previous==IntPtr.Zero || Bits==IntPtr.Zero){Dispose();throw new InvalidOperationException("无法分配图标图层。");}
        }
        internal void Clear(){
            GdiFlush();Zero(Bits,(UIntPtr)(uint)(Area.Width*Area.Height*4));
        }
        internal bool ReadList(IntPtr list)
        {
            if(list==IntPtr.Zero || Bounds(list)!=Area)return false;
            var src=GetDC(list);
            if(src==IntPtr.Zero)return false;
            try{return BitBlt(DC,0,0,Area.Width,Area.Height,src,0,0,0x00CC0020) && GdiFlush();}
            finally{ReleaseDC(list,src);}
        }
        internal int[] Pixels(){
            GdiFlush();
            var pixels=new int[Area.Width*Area.Height];
            Marshal.Copy(Bits,pixels,0,pixels.Length);
            return pixels;
        }
        internal void Paint(Surface source,RectI crop,RectI place)
        {
            if(!Area.IntersectsWith(place))return;
            if(!AlphaBlend(DC,place.X-Area.X,place.Y-Area.Y,place.Width,place.Height,source.DC,
                crop.X-source.Area.X,crop.Y-source.Area.Y,crop.Width,crop.Height,Over))
                throw new InvalidOperationException("图标图层绘制失败。");
        }
        public void Dispose(){
            if(disposed)return;disposed=true;
            if(previous!=IntPtr.Zero)SelectObject(DC,previous);
            if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
            if(DC!=IntPtr.Zero)DeleteDC(DC);
        }
    }

    // A non-activating, click-through window just above the desktop, below open applications.
    internal sealed class FlightWindow : IDisposable
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(uint ex,string cls,string name,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
        [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,uint cmd);
        [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr h,int n);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref PointI at,ref SizeI size,IntPtr src,ref PointI origin,uint key,ref uint blend,uint flags);
        [DllImport("dwmapi.dll")]static extern int DwmFlush();
        internal static void Sync(){if(DwmFlush()!=0)Thread.Sleep(16);}
        internal readonly Surface Frame;
        readonly IntPtr handle;
        internal FlightWindow(RectI area)
        {
            Frame=new Surface(area);
            handle=CreateWindowEx(0x080800A0,"STATIC","Guiwei.Motion",0x80000000,area.X,area.Y,area.Width,area.Height,
                IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if(handle==IntPtr.Zero){Frame.Dispose();throw new InvalidOperationException("无法创建动画窗口。");}
        }
        internal void Present(){
            var dest=Frame.Area.Location;var origin=PointI.Empty;var size=Frame.Area.Size;uint blend=Surface.Over;
            if(!UpdateLayeredWindow(handle,IntPtr.Zero,ref dest,ref size,Frame.DC,ref origin,0,ref blend,2))
                throw new InvalidOperationException("无法提交图标画面。");
        }
        internal void ShowAbove(IntPtr root){
            var after=GetWindow(root,3); // GW_HWNDPREV
            if(after==handle || (after!=IntPtr.Zero && (GetWindowLong(after,-20)&8)!=0))after=IntPtr.Zero;
            if(root==IntPtr.Zero || !SetWindowPos(handle,after,0,0,0,0,0x0053) || !DesktopPlane.IsWindowVisible(handle))
                throw new InvalidOperationException("无法定位动画窗口。");
        }
        public void Dispose(){DestroyWindow(handle);Frame.Dispose();}
    }

    internal sealed class Sprite
    {
        public Point From,To;
        public double Size,EndSize;
        public Display Start,End;
        public IconItem Item;
        public RectI Crop;
        public int Index;
        public double TravelFraction=1;
        public bool Moving {get{return From!=To;}}
        internal RectI Cell()
        {
            int width=Math.Max((int)Size,Start.StepX);
            int height=Math.Max((int)Size,Start.StepY);
            int left=(int)From.X-(width-(int)Size)/2;
            return RectI.Intersect(new RectI(left,(int)From.Y-2,width,height),Flight.Area(Start));
        }
        internal RectI Place(int mode,double time)
        {
            if(!Moving || time<=0)return Crop;
            double p=Math.Min(1,MotionCurve.Phase(Index,time)/TravelFraction);
            var a=MotionCurve.At(mode,Index,p,From,To);
            // Translate the whole captured cell on one display. It is already in pixels.
            double scale=Start==End ? 1.0 : 1+(EndSize/Size-1)*p;
            int w=Math.Max(1,(int)Math.Round(Crop.Width*scale)),h=Math.Max(1,(int)Math.Round(Crop.Height*scale));
            int x=(int)Math.Round(a.X+(Crop.X-From.X)*scale),y=(int)Math.Round(a.Y+(Crop.Y-From.Y)*scale);
            if(Start==End){
                x=Math.Max(Start.X,Math.Min(Start.X+Start.W-w,x));
                y=Math.Max(Start.Y,Math.Min(Start.Y+Start.H-h,y));
            }
            return new RectI(x,y,w,h);
        }
    }

    internal sealed class Flight : IFlight
    {
        readonly List<Sprite> sprites;
        readonly List<FlightWindow> windows=new List<FlightWindow>();
        readonly List<Display> screens;
        readonly IntPtr view,list,layer,root;
        readonly int style;
        MotionGuard guard;
        Surface atlas;
        bool native;
        internal static RectI Area(Display d){return new RectI(d.X,d.Y,d.W,d.H);}
        static int AtDpi(int size,int dpi,int unitDpi){
            return Math.Max(1,(int)Math.Round(size*(double)(dpi>0?dpi:96)/unitDpi,MidpointRounding.AwayFromZero));
        }
        static int MeasuredWidth(Layout layout,Display d){
            // Use only a grid with a real aligned anchor. An empty screen's origin
            // may have been extrapolated from a monitor with a different DPI.
            if(!layout.Snap || d.StepX<=0 || d.OriginX<0 || d.OriginX>=d.StepX/2 ||
                !layout.Icons.Exists(i=>i.Screen==d.Id && (i.X-d.OriginX)%d.StepX==0))return 0;
            return d.StepX-2*d.OriginX;
        }
        static int UnitDpi(Layout layout,Display primary){
            // Some sources (including the fallback for unknown Shell icon sizes)
            // already supply physical pixels. Do not scale these values twice.
            int measured=MeasuredWidth(layout,primary);
            if(primary.Dpi>0 && measured>0 && Math.Abs(measured-layout.Size)<=1 &&
                Math.Abs(measured-AtDpi(layout.Size,primary.Dpi,96))>1)return primary.Dpi;
            return 96;
        }
        static int PixelSize(Layout layout,Display d,Display primary,int unitDpi){
            // The icon size reported by the Shell can stay in logical units when the
            // primary monitor changes. Spacing and anchor coordinates are physical.
            // In a shared grid an empty display follows the primary display's scale.
            int raw=layout.Size;
            bool shared=d.StepX>0 && d.StepY>0 && d.StepX==primary.StepX && d.StepY==primary.StepY;
            int local=AtDpi(raw,d.Dpi,unitDpi);
            int expected=shared ? AtDpi(raw,primary.Dpi,unitDpi) : local;
            int measured=MeasuredWidth(layout,d);
            if(measured>0){
                // A centred icon leaves two side margins. Use this as corroboration
                // only: odd margins round by a pixel, and an inferred origin can be wrong.
                if(Math.Abs(measured-expected)<=1)return expected;
                if(Math.Abs(measured-local)<=1)return local;
                if(Math.Abs(measured-raw)<=1)return raw;
            }
            return expected;
        }
        internal static List<Sprite> Build(Layout before,Layout target,bool includeStationary=false)
        {
            var displays=new Dictionary<string,Display>();
            var primary=before.Screens[0];
            foreach(var d in before.Screens){displays[d.Id]=d;if(d.Primary)primary=d;}
            var sizes=new Dictionary<string,int>();
            int unitDpi=UnitDpi(before,primary);
            foreach(var d in before.Screens)sizes.Add(d.Id,PixelSize(before,d,primary,unitDpi));
            var byId=new Dictionary<string,IconItem>();
            foreach(var item in before.Icons)byId.Add(item.Id,item);
            if(before.Icons.Count!=target.Icons.Count)throw new InvalidOperationException("图标集合发生了变化。");
            var result=new List<Sprite>();int index=0;
            foreach(var t in target.Icons){
                var b=byId[t.Id];byId.Remove(t.Id);
                var start=displays[b.Screen];var end=displays[t.Screen];
                var item=new Sprite{
                    Item=b,Start=start,End=end,Index=index,
                    From=new Point(start.X+b.X,start.Y+b.Y),To=new Point(end.X+t.X,end.Y+t.Y),
                    Size=sizes[start.Id],EndSize=sizes[end.Id]
                };
                if(item.Moving)index++;
                if(item.Moving || includeStationary)result.Add(item);
            }
            double longest=1;
            foreach(var item in result)longest=Math.Max(longest,(item.To-item.From).Length);
            foreach(var item in result)if(item.Moving)
                item.TravelFraction=.68+.32*Math.Sqrt((item.To-item.From).Length/longest);
            return result;
        }
        internal static IFlight Create(Layout before,Layout target,int mode){
            var sprites=Build(before,target,true);
            int count=sprites.FindAll(s=>s.Moving).Count;
            if(count==0 || count>240)return null;
            var view=DesktopPlane.View();
            var layer=DesktopPlane.SelectLayer(view);
            if(layer==IntPtr.Zero)return null;
            return new Flight(sprites,before.Screens,mode,view,layer);
        }
        Flight(List<Sprite> items,List<Display> displays,int mode,IntPtr desktop,IntPtr control){
            sprites=items;screens=displays;style=mode;view=desktop;layer=control;
            list=DesktopPlane.List(view);root=DesktopPlane.GetAncestor(view,2);
        }

        // Do not animate a black/opaque capture, text fragments, or a partly loaded icon plane.
        // Validation happens before any real desktop visibility changes.
        internal static bool Cut(List<Sprite> items,RectI area,int[] pixels){
            if(pixels==null || pixels.Length!=area.Width*area.Height)return false;
            int total=0,used=0;
            for(int i=0;i<pixels.Length;i++){
                int c=pixels[i];
                if(c==0)continue;
                uint a=(uint)c>>24;
                if((c&255)>a || ((c>>8)&255)>a || ((c>>16)&255)>a)return false;
                total++;
            }
            if(total==0 || total>pixels.Length*.88)return false;
            foreach(var s in items){
                var cell=RectI.Intersect(s.Cell(),area);
                int left=cell.Right,right=cell.Left,top=cell.Bottom,bottom=cell.Top;
                int body=0,ink=0;
                for(int y=cell.Top;y<cell.Bottom;y++){
                    int pos=(y-area.Y)*area.Width+cell.Left-area.X;
                    for(int x=cell.Left;x<cell.Right;x++,pos++){
                        int c=pixels[pos];
                        if(c==0)continue;
                        used++;ink++;
                        if(y<s.From.Y+s.Size+4 && ((uint)c>>24)>48)body++;
                        left=Math.Min(left,x);right=Math.Max(right,x);
                        top=Math.Min(top,y);bottom=Math.Max(bottom,y);
                    }
                }
                if(body<8 || ink<16 || ink>=cell.Width*cell.Height*.995)return false;
                s.Crop=RectI.FromLTRB(left,top,right+1,bottom+1);
            }
            // Every real pixel must travel exactly once, including stationary icons.
            return used==total;
        }
        internal static bool Capture(Surface source,IntPtr list,List<Sprite> items){
            return source.ReadList(list) && Cut(items,source.Area,source.Pixels());
        }
        internal static double Duration(List<Sprite> items){
            int moving=0;double longest=0;
            foreach(var item in items)if(item.Moving){
                moving++;
                longest=Math.Max(longest,(item.From-item.To).Length/Math.Max(1,item.Size));
            }
            return Math.Min(1450,680+Math.Min(550,longest*15)+Math.Min(220,moving*3));
        }
        internal static void Compose(Surface output,Surface atlas,List<Sprite> items,int mode,double time){
            output.Clear();
            foreach(var item in items)if(!item.Moving)output.Paint(atlas,item.Crop,item.Crop);
            foreach(var item in items)if(item.Moving)output.Paint(atlas,item.Crop,item.Place(mode,time));
        }
        void Draw(double t){
            foreach(var w in windows){Compose(w.Frame,atlas,sprites,style,t);w.Present();}
        }
        public void Play(Action beginWrite)
        {
            atlas=new Surface(Surface.Bounds(list));
            native=Capture(atlas,list,sprites);
            if(!native && !ShellArtwork.Make(atlas,sprites))
                throw new InvalidOperationException("无法取得完整桌面图像。");
            // Prepare all windows, including stationary icons on other monitors, before taking over.
            bool crosses=sprites.Exists(s=>s.Start!=s.End);
            foreach(var screen in screens){
                if(!crosses && !sprites.Exists(s=>s.Start==screen))continue;
                windows.Add(new FlightWindow(Area(screen)));
            }
            if(windows.Count==0)throw new InvalidOperationException("无可用动画屏幕。");
            Draw(0);
            guard=new MotionGuard(layer);
            guard.Arm();
            if(view!=DesktopPlane.View() || list!=DesktopPlane.List(view) || Surface.Bounds(list)!=atlas.Area)
                throw new InvalidOperationException("桌面视图已变化。");
            // Align the opacity swap to one compositor interval to avoid double-painted edges.
            FlightWindow.Sync();
            foreach(var w in windows)w.ShowAbove(root);
            if(layer==list)FlightWindow.Sync();
            guard.Begin();
            FlightWindow.Sync();
            var clock=Stopwatch.StartNew();
            double duration=Duration(sprites);
            while(guard.Active){
                double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/duration);
                if(t>=.20 && beginWrite!=null){
                    beginWrite();
                    beginWrite=null;
                }
                Draw(t);FlightWindow.Sync();
                if(t>=1)return;
            }
            throw new InvalidOperationException("动画超过安全时限。");
        }
        // Compare a sample of the actual newly painted pixels with the final overlay.
        // Reading the view's own DC avoids capturing wallpaper or foreground windows.
        internal static bool HasArrived(Surface actual,List<FlightWindow> windows,List<Sprite> items,int mode){
            foreach(var item in items){
                if(!item.Moving)continue;
                var w=windows.Find(window=>window.Frame.Area==Area(item.End));
                if(w==null)return false;
                var expected=w.Frame;
                var region=RectI.Intersect(RectI.Intersect(item.Place(mode,1),actual.Area),expected.Area);
                int considered=0,match=0;
                for(int y=region.Top;y<region.Bottom;y+=3){
                    int e=(y-expected.Area.Y)*expected.Area.Width+region.Left-expected.Area.X;
                    int a=(y-actual.Area.Y)*actual.Area.Width+region.Left-actual.Area.X;
                    for(int x=region.Left;x<region.Right;x+=3,e+=3,a+=3){
                        int want=Marshal.ReadInt32(expected.Bits,4*e);
                        if(((uint)want>>24)<80)continue;
                        int seen=Marshal.ReadInt32(actual.Bits,4*a);
                        considered++;
                        if(want==seen || (((uint)seen>>24)>80 && Math.Abs((want&255)-(seen&255))<32
                            && Math.Abs(((want>>8)&255)-((seen>>8)&255))<32
                            && Math.Abs(((want>>16)&255)-((seen>>16)&255))<32))match++;
                    }
                }
                if(considered==0 || match<considered*.60)return false;
            }
            // Check departure cells as well, even when the destination contains an
            // identical icon. Only inspect blank pixels expected in the final frame.
            foreach(var item in items){
                if(!item.Moving)continue;
                var w=windows.Find(window=>window.Frame.Area==Area(item.Start));
                if(w==null)return false;
                var frame=w.Frame;
                var cell=RectI.Intersect(item.Crop,RectI.Intersect(frame.Area,actual.Area));
                int stale=0;
                for(int y=cell.Top;y<cell.Bottom;y+=4)
                for(int x=cell.Left;x<cell.Right;x+=4){
                    int e=(y-frame.Area.Top)*frame.Area.Width+x-frame.Area.Left;
                    int a=(y-actual.Area.Top)*actual.Area.Width+x-actual.Area.Left;
                    if(Marshal.ReadInt32(frame.Bits,4*e)==0 && ((uint)Marshal.ReadInt32(actual.Bits,4*a)>>24)>96 && ++stale>=8)
                        return false;
                }
            }
            return true;
        }
        public void WaitForPaint(){
            if(guard==null || !guard.Active)return;
            FlightWindow.Sync();
            if(native && layer==view){
                var timer=Stopwatch.StartNew();
                // A second paint of an already complete alpha layer can darken its edges.
                bool requested=false;
                int readyFrames=0;
                do{
                    bool ready=atlas.ReadList(list) && HasArrived(atlas,windows,sprites,style);
                    if(!ready && !requested){
                        Surface.RedrawWindow(list,IntPtr.Zero,IntPtr.Zero,0x101);
                        requested=true;
                    }
                    readyFrames=ready?readyFrames+1:0;
                    if(readyFrames>=2)break;
                    FlightWindow.Sync();
                }while(timer.ElapsedMilliseconds<850 && guard.Active);
            }
            FlightWindow.Sync();
        }
        public void Dispose(){
            try{
                if(guard!=null){
                    guard.Dispose();
                    if(layer==list && DesktopPlane.List(DesktopPlane.View())==list){
                        // Legacy list controls resume painting only when shown. Keep the final
                        // frame on screen through the first repaint and compositor pass.
                        Surface.RedrawWindow(list,IntPtr.Zero,IntPtr.Zero,0x101);
                    }
                    if(layer==list)FlightWindow.Sync();
                }
            }
            finally{
                foreach(var w in windows)w.Dispose();
                if(atlas!=null)atlas.Dispose();
            }
        }
    }

    // Conventional desktops may expose an opaque list DC. Rebuild those cells from real
    // Shell images and display names only. A missing image cancels the entire effect.
    internal static class ShellArtwork
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Info{
            public IntPtr Icon;public int Index;public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)]public string Name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=80)]public string Type;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHParseDisplayName(string name,IntPtr context,out IntPtr pidl,uint flags,out uint attributes);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(IntPtr pidl,uint attr,out Info result,uint size,uint flags);
        [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);

        internal static BitmapSource Image(string name){
            if(string.IsNullOrEmpty(name))return null;
            IntPtr pidl;uint flags;
            if(SHParseDisplayName(name,IntPtr.Zero,out pidl,0,out flags)<0 || pidl==IntPtr.Zero)return null;
            try{
                Info icon;
                if(SHGetFileInfo(pidl,0,out icon,(uint)Marshal.SizeOf(typeof(Info)),0x100|0x8|0x20)==IntPtr.Zero || icon.Icon==IntPtr.Zero)return null;
                try{
                    var result=Imaging.CreateBitmapSourceFromHIcon(icon.Icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                    result.Freeze();return result;
                }finally{DestroyIcon(icon.Icon);}
            }finally{Marshal.FreeCoTaskMem(pidl);}
        }
        internal static bool Make(Surface atlas,List<Sprite> items){
            var timer=Stopwatch.StartNew();
            atlas.Clear();
            var cells=new List<RectI>();
            foreach(var item in items){
                var cell=RectI.Intersect(item.Cell(),atlas.Area);
                if(cell.Width<10 || cell.Height<10 || cells.Exists(r=>r.IntersectsWith(cell)) ||
                    string.IsNullOrEmpty(item.Item.Label) || timer.ElapsedMilliseconds>2400)return false;
                var image=Image(item.Item.Path);
                if(image==null)return false;
                cells.Add(cell);
                var visual=new DrawingVisual();
                using(var dc=visual.RenderOpen()){
                    double x=item.From.X-cell.X,y=item.From.Y-cell.Y+2;
                    dc.DrawImage(image,new Rect(x,y,item.Size,item.Size));
                    var face=new Typeface(SystemFonts.IconFontFamily,SystemFonts.IconFontStyle,SystemFonts.IconFontWeight,FontStretches.Normal);
                    double fontSize=SystemFonts.IconFontSize*Math.Max(.75,item.Start.Dpi/96.0);
                    double labelY=y+item.Size+2;
                    if(cell.Height-labelY<fontSize)return false;
                    var text=new FormattedText(item.Item.Label,System.Globalization.CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,face,fontSize,Brushes.Black,1.0);
                    text.MaxTextWidth=cell.Width-2;text.MaxTextHeight=cell.Height-labelY;text.MaxLineCount=2;
                    text.TextAlignment=TextAlignment.Center;text.Trimming=TextTrimming.CharacterEllipsis;
                    dc.DrawText(text,new Point(2,labelY+1));
                    text.SetForegroundBrush(Brushes.White);dc.DrawText(text,new Point(1,labelY));
                }
                var bmp=new RenderTargetBitmap(cell.Width,cell.Height,96,96,PixelFormats.Pbgra32);
                bmp.Render(visual);
                var row=new int[cell.Width*cell.Height];
                bmp.CopyPixels(row,cell.Width*4,0);
                for(int y=0;y<cell.Height;y++){
                    int offset=(cell.Y+y-atlas.Area.Y)*atlas.Area.Width+cell.X-atlas.Area.X;
                    Marshal.Copy(row,y*cell.Width,IntPtr.Add(atlas.Bits,offset*4),cell.Width);
                }
                item.Crop=cell;
            }
            return true;
        }
    }
}
