using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Guiwei
{
    // Only the live desktop supplies images. History can reuse the same IDs but
    // must never cause an old file or network path to be opened.
    internal sealed class PreviewIcons
    {
        private readonly Dispatcher ui;
        private Layout requested;
        private bool running;
        internal event Action Changed;
        private Dictionary<string,BitmapSource> images = new Dictionary<string,BitmapSource>();

        internal PreviewIcons(Dispatcher dispatcher) { ui=dispatcher; }

        internal BitmapSource Get(IconItem item)
        {
            BitmapSource image;
            return item!=null && !string.IsNullOrEmpty(item.Id) && images.TryGetValue(item.Id,out image) ? image : null;
        }

        internal void Request(Layout live)
        {
            if (live==null) { requested=null; images.Clear(); return; }
            if (ReferenceEquals(requested,live)) return;
            requested=live;
            if (!running) Start(live);
        }

        private void Start(Layout live)
        {
            // Detached snapshot: no access to WPF controls or mutable controller state on the STA.
            var snapshot=Codec.Copy<Layout>(live);
            var worker=new Thread(new ThreadStart(delegate {
                Dictionary<string,BitmapSource> result=null;
                try { result=Collect(snapshot); }
                catch (Exception ex) { Trace.WriteLine(ex.GetType().Name); }
                try
                {
                    ui.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                        running=false;
                        if (requested==null) return;
                        if (!ReferenceEquals(requested,live)) { Start(requested); return; }
                        if (result==null) return;
                        images=result;
                        var notify=Changed;
                        if (notify!=null) notify();
                    }));
                }
                catch (InvalidOperationException) {}
            }));
            worker.IsBackground=true;
            worker.Name="GuiweiPreview";
            worker.SetApartmentState(ApartmentState.STA);
            running=true;
            try { worker.Start(); } catch { running=false; }
        }

        internal static BitmapSource FromPixels(Surface atlas, Sprite item)
        {
            // The icon rectangle stops above the filename. Copy the small rectangle
            // so that WPF retains no reference to the original desktop surface.
            int side=(int)item.Size;
            int x=(int)item.From.X-atlas.Area.X;
            int y=(int)item.From.Y-atlas.Area.Y+2;
            if (side<4 || side>256 || x<0 || y<0 || x+side>atlas.Area.Width || y+side>atlas.Area.Height) return null;
            var data=new int[side*side];
            for (int row=0; row<side; row++)
                Marshal.Copy(IntPtr.Add(atlas.Bits,4*((y+row)*atlas.Area.Width+x)),data,row*side,side);
            if (!Array.Exists(data,c=>((uint)c>>24)>64)) return null;
            var image=BitmapSource.Create(side,side,96,96,PixelFormats.Pbgra32,null,data,4*side);
            image.Freeze();
            return image;
        }

        internal static Dictionary<string,BitmapSource> Collect(Layout live)
        {
            var result=new Dictionary<string,BitmapSource>();
            if (live==null || live.Icons==null || live.Icons.Count==0) return result;
            try
            {
                var view=DesktopPlane.View();
                var list=DesktopPlane.List(view);
                if (list!=IntPtr.Zero && DesktopPlane.SelectLayer(view)!=IntPtr.Zero)
                {
                    var bounds=Surface.Bounds(list);
                    if ((long)bounds.Width*bounds.Height<=12800000)
                    {
                        var sprites=Flight.Build(live,live,true);
                        using (var atlas=new Surface(bounds))
                        {
                            // Reject opaque or incomplete planes. Never capture a foreground window.
                            if (Flight.Capture(atlas,list,sprites))
                            {
                                foreach (var item in sprites)
                                {
                                    var image=FromPixels(atlas,item);
                                    if (image!=null) result[item.Item.Id]=image;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { Trace.WriteLine(ex.GetType().Name); }
            // Older Explorer versions may not expose the transparent list.
            var timer=Stopwatch.StartNew();
            foreach (var icon in live.Icons)
            {
                if (timer.ElapsedMilliseconds>3000) break;
                if (icon==null || string.IsNullOrEmpty(icon.Id) || result.ContainsKey(icon.Id) ||
                    string.IsNullOrEmpty(icon.Path) || icon.Path.StartsWith(@"\\",StringComparison.Ordinal)) continue;
                try
                {
                    var image=ShellArtwork.Image(icon.Path);
                    if (image!=null) result[icon.Id]=image;
                }
                catch (Exception ex) { Trace.WriteLine(ex.GetType().Name); }
            }
            return result;
        }
    }
}
