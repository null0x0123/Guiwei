using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using RectI=System.Drawing.Rectangle;
namespace Guiwei {
 internal static class MotionTests {
    static int checks;
    static void Check(bool value,string label){checks++;if(!value)throw new Exception(label);}
    sealed class Probe:IFlight{
        public string Events="";
        public string Failure="";
        void Mark(string name){ Events+=name;if(name==Failure)throw new InvalidOperationException(name); }
        public void Play(Action beginWrite){
            Mark("play ");
            beginWrite();
            beginWrite(); // Even a repeated start signal may commit only once.
            if(Failure=="midway")throw new InvalidOperationException("renderer interrupted");
        }
        public void WaitForPaint(){Mark("paint ");}
        public void Dispose(){Mark("close ");}
    }
    static void TestHandoff(Layout from,Layout to){
        foreach(string failure in new[]{"","play ","midway","paint ","close ","write "}){
            var probe=new Probe{Failure=failure};
            int writes=0;
            bool failed=false;
            try{
                MotionCurve.Run(from,to,1,true,delegate{return probe;},delegate{
                    writes++;probe.Events+="write ";
                    if(failure=="write ")throw new InvalidOperationException("write");
                });
            }catch(InvalidOperationException ex){failed=ex.Message=="write";}
            Check(writes==1 && failed==(failure=="write "),"errors must not repeat or swallow a write");
            Check(probe.Events==(failure=="play "?"play close write ":failure=="write "?"play write close ":"play write paint close "),"frame lifetime "+failure+probe.Events);
        }
        Check(Flight.Create(from,from,3)==null,"unchanged layout");
    }
    static Layout Scene(int size,int dpi,int sx,int sy,bool single){
        int dx=size+32,dy=size+48;
        // These fixtures express Size in physical pixels, including on high-DPI desktops.
        var layout=new Layout{Size=size,Snap=true};
        layout.Screens.Add(new Display{Id="p",Dpi=dpi,Primary=true,W=dx*6,H=dy*4,StepX=dx,StepY=dy,OriginX=16,OriginY=2});
        if(!single)layout.Screens.Add(new Display{Id="s",Dpi=dpi*3/2,X=sx*dx*9,Y=sy*dy*6,W=dx*9,H=dy*6,StepX=dx*3/2,StepY=dy*3/2});
        for(int i=0;i<3;i++)layout.Icons.Add(new IconItem{Id="icon"+i,Screen="p",X=16+dx*i,Y=2});
        return layout;
    }
    static void TestPixels(int size,int dpi,int sx,int sy){
        bool single=sx==0&&sy==0;
        var from=Scene(size,dpi,sx,sy,single);var to=Codec.Copy<Layout>(from);
        var screen=from.Screens[0];var other=single?screen:from.Screens[1];
        to.Icons[0].X=16+other.StepX*4;to.Icons[0].Y=2+other.StepY*2;to.Icons[0].Screen=other.Id;
        var items=Flight.Build(from,to,true);
        var box=Flight.Area(screen);int [] raw=new int[box.Width*box.Height];
        foreach(var item in items){
            int x=(int)item.From.X;
            for(int j=0;j<8;j++)for(int k=0;k<8;k++){
                raw[(j+6)*box.Width+x+k]=unchecked((int)0xff2266aa);
                raw[(j+size+8)*box.Width+x+k-5]=unchecked((int)0x80402008);
            }
        }
        Check(Flight.Cut(items,box,raw),"complete transparent icon plane");
        Check(items[0].Moving && !items[1].Moving && !items[2].Moving,"stationary");
        var piece=items[0];
        Check(piece.Crop.X==11 && piece.Crop.Bottom==size+16,"text, badges and shadow included");
        Check(piece.EndSize==(single?size:size*1.5),"size scales with grid");
        for(int effect=1;effect<=6;effect++){
            Check(piece.Place(effect,0)==piece.Crop && piece.Place(effect,1).IntersectsWith(Flight.Area(other)),"exact endpoints");
            Check(items[1].Place(effect,.55)==items[1].Crop,"no stationary drift");
        }
        using(var source=new Surface(box))
        using(var frame=new Surface(box)){
            Marshal.Copy(raw,0,source.Bits,raw.Length);
            Flight.Compose(frame,source,items,3,0);
            var start=frame.Pixels();
            Check(raw.SequenceEqual(start),"exact first frame");
            Flight.Compose(frame,source,items,3,.45);
            var mid=frame.Pixels();
            Check(mid[6*box.Width+16]==0 && mid[(size+8)*box.Width+11]==0,"no duplicate icon or label at departure");
            Check(mid[6*box.Width+from.Icons[2].X]==raw[6*box.Width+from.Icons[2].X],"stationary icon exact");
            if(single){
                Flight.Compose(frame,source,items,3,1);
                var end=frame.Pixels();
                int x=to.Icons[0].X,y=to.Icons[0].Y;
                Check(end[(y+4)*box.Width+x]==raw[6*box.Width+16] && end[(y+size+6)*box.Width+x-5]==raw[(size+8)*box.Width+11],"label and icon arrive together");
            }
        }
        raw[0]=unchecked((int)0x01223344);
        Check(!Flight.Cut(items,box,raw),"invalid alpha rejected");
        Check(!Flight.Cut(items,box,new int[raw.Length]),"empty plane rejected");
        Check(Flight.Duration(items)>=680 && Flight.Duration(items)<=1450,"bounded duration");
    }
    static void CheckLogical(int dpi,int reported,int physical,int width,int height,bool snap)
    {
        int dx=physical+Math.Max(24,dpi/3), dy=physical+Math.Max(42,dpi/2);
        int ox=(dx-physical)/2;
        var a=new Layout{Size=reported,Snap=snap};
        var screen=new Display{Id="hi",Primary=true,Dpi=dpi,W=width,H=height,
            StepX=dx,StepY=dy,OriginX=ox,OriginY=2};
        a.Screens.Add(screen);
        a.Icons.Add(new IconItem{Id="file",Screen=screen.Id,X=ox,Y=2});
        a.Icons.Add(new IconItem{Id="fixed",Screen=screen.Id,X=ox+dx,Y=2});
        var b=Codec.Copy<Layout>(a);
        b.Icons[0].X=ox+(width/dx-1)*dx;
        b.Icons[0].Y=2+(height/dy-1)*dy;
        var items=Flight.Build(a,b,true);
        var file=items[0];
        Check(file.Size==physical && file.EndSize==physical,"same-screen physical size at DPI "+dpi);
        Check(file.Cell().Left==0 && file.Cell().Right==dx,"centred cell includes complete label");
        Check(a.Size==reported && b.Size==reported,"saved logical size unaffected");
        file.Crop=new RectI(1,4,dx-2,dy-6);
        for(int style=1;style<=6;style++)for(int frame=0;frame<=120;frame++){
            var rect=file.Place(style,frame/120.0);
            Check(rect.Size==file.Crop.Size,"do not zoom a same-monitor sprite");
            if(frame==120)Check(rect.X==1+b.Icons[0].X-ox && rect.Y==4+b.Icons[0].Y-2,"exact end anchor");
        }
    }
    static void TestDpiSources(){
        // Known unit conversions, independent of production rounding and spacing code.
        foreach(bool snap in new[]{true,false}){
            CheckLogical(96,46,46,1920,1040,snap);
            CheckLogical(120,46,58,1536,824,snap);
            CheckLogical(144,46,69,2560,1368,snap);
            CheckLogical(168,44,77,2240,1340,snap);
            CheckLogical(192,64,128,3840,2080,snap);
            CheckLogical(216,36,81,2880,1720,snap);
            CheckLogical(240,32,80,3200,1840,snap);
            CheckLogical(288,48,144,3840,2050,snap);
        }
        var a=new Layout{Size=46,Snap=true};
        var p=new Display{Id="main",Primary=true,StepX=115,StepY=151,OriginX=23,OriginY=2,Dpi=144,W=2560,H=1368};
        var other=new Display{Id="other",StepX=115,StepY=151,OriginX=23,OriginY=2,Dpi=96,W=1920,H=1020,X=-1920};
        a.Screens.Add(other);a.Screens.Add(p);
        a.Icons.Add(new IconItem{Id="folder",Screen="main",X=23,Y=2});
        var target=Codec.Copy<Layout>(a);
        target.Icons[0].Screen="other";
        var moving=Flight.Build(a,target)[0];
        Check(moving.Size==69 && moving.EndSize==69,"empty display sharing high DPI primary grid");
        other.StepX=75;other.StepY=91;other.OriginX=14;
        moving=Flight.Build(a,target)[0];
        Check(moving.Size==69 && moving.EndSize==46,"different monitor pixel sizes");
        a.Size=69;
        moving=Flight.Build(a,target)[0];
        Check(moving.Size==69 && moving.EndSize==46,"already scaled Shell size");
        a.Size=46;
        a.Screens.Remove(other);
        a.Icons.Add(new IconItem{Id="adjacent",Screen="main",X=138,Y=2});
        target=Codec.Copy<Layout>(a);target.Icons[0].Y+=151;
        var sprites=Flight.Build(a,target,true);
        var box=new RectI(0,0,230,302);
        var pixels=new int[box.Width*box.Height];
        foreach(var s in sprites){
            for(int y=0;y<69;y++)for(int x=0;x<69;x++)
                pixels[(y+6)*box.Width+(int)s.From.X+x]=unchecked((int)0xffdd9922);
            for(int x=-21;x<90;x++)pixels[85*box.Width+(int)s.From.X+x]=unchecked((int)0xffffffff);
        }
        Check(Flight.Cut(sprites,box,pixels),"high DPI neighbouring names stay in separate cells");
        Check(sprites[0].Crop.Left==2 && sprites[0].Crop.Right==113,"wide label intact");
        using(var image=new Surface(box))
        using(var frame=new Surface(box)){
            Marshal.Copy(pixels,0,image.Bits,pixels.Length);
            foreach(int style in new[]{1,2,3,4,5,6}){
                foreach(double t in new[]{0,.15,.48,.67,.92,1}){
                    Flight.Compose(frame,image,sprites,style,t);
                    var raw=frame.Pixels();
                    Check(raw.Count(v=>v==unchecked((int)0xffdd9922))==2*69*69,"no mid-flight bitmap shrink");
                    Check(raw.Count(v=>v==-1)==222,"labels travel at original scale");
                }
            }
        }
    }
    [STAThread]public static int Main()
    {
        Point a=new Point(-1520,131),b=new Point(310,-660);
        for(int k=1;k<=6;k++){
            for(int i=0;i<10;i++){
                Point last=a;
                double peak=0;
                for(int j=0;j<=120;j++){
                    double p=MotionCurve.Phase(i,j/120.0);
                    var here=MotionCurve.At(k,i,p,a,b);
                    Check((here-last).Length < 120,"large frame discontinuity");
                    Check(MotionCurve.At(k,i,p,a,a)==a,"static item");
                    peak=Math.Max(peak,Math.Abs(Vector.CrossProduct(here-a,b-a)));
                    if(j==0)Check(here==a,"first");
                    if(j==120)Check(here==b,"final");
                    last=here;
                }
                Check(peak>10,"curved path");
            }
            var drawing=new DrawingVisual();
            using(var d=drawing.RenderOpen())FlightDemo.Draw(d,650,364,k,.42);
            var bmp=new RenderTargetBitmap(650,364,96,96,PixelFormats.Pbgra32);
            bmp.Render(drawing);
            var pixels=new byte[650*364*4];bmp.CopyPixels(pixels,650*4,0);
            Check(pixels[(650*152+200)*4+3]>0,"animation painted");
        }
        var from=new Layout{Size=40};
        from.Screens.Add(new Display{Id="primary",Dpi=96,Primary=true,W=1920,H=1080});
        from.Screens.Add(new Display{Id="above",Y=-1600,Dpi=144,W=2560,H=1600});
        from.Icons.Add(new IconItem{Id="a",Screen="primary",X=12,Y=34});
        from.Icons.Add(new IconItem{Id="b",Screen="primary",X=145,Y=215});
        var to=Codec.Copy<Layout>(from);
        to.Icons[0].Screen="above";to.Icons[0].Y=105;
        var sprites=Flight.Build(from,to);
        Check(sprites.Count==1 && sprites[0].To.Y==-1495 && sprites[0].EndSize==60,"multi monitor and DPI");
        int plays=0,writes=0;
        Func<Layout,Layout,int,IFlight> draw=delegate{plays++;return new Probe();};
        Action<Layout,Layout> commit=delegate(Layout x,Layout y){writes++;Check(x==from&&y==to,"only final layout can be applied");};
        foreach(int k in new[]{0,-1,7,9})MotionCurve.Run(from,to,k,true,draw,commit);
        MotionCurve.Run(from,to,2,false,draw,commit);
        Check(plays==0&&writes==5,"disabled");
        for(int k=1;k<=6;k++)MotionCurve.Run(from,to,k,true,draw,commit);
        Check(plays==6&&writes==11,"all effects commit once");
        MotionCurve.Run(from,to,2,true,delegate{throw new Exception("render failure");},commit);
        Check(writes==12,"render failure fallback");
        bool failed=false;
        try{MotionCurve.Run(from,to,2,true,draw,delegate{writes++;throw new InvalidOperationException();});}catch(InvalidOperationException){failed=true;}
        Check(failed&&writes==13,"do not retry");
        TestHandoff(from,to);
        TestDpiSources();
        foreach(int size in new[]{16,32,48,64,96,128,256}){
            TestPixels(size,96,0,0);TestPixels(size,120,-1,0);TestPixels(size,144,0,-1);
            TestPixels(size,192,1,0);TestPixels(size,96,0,1);
        }
        Console.WriteLine("MOTION TESTS PASSED: checks="+checks);
        return 0;
    }
 }
}
