using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace Guiwei
{
    internal static class MotionCurve
    {
        static readonly string[] Names={"关闭","轻盈滑行","星轨回旋","丝带波浪","磁力回弹","流星弧线","自由漫游"};
        public static string Name(int i){return Names[i>=0 && i<Names.Length?i:0];}
        public static double Phase(int i,double t){
            double lag=((i*37)%23)/140.0;
            return Math.Max(0,Math.Min(1,(t-lag)/.834));
        }
        // Eased parametric curves in a local frame aligned to each icon's displacement.
        public static Point At(int mode,int i,double t,Point start,Point end)
        {
            if(t<=0)return start;
            if(t>=1 || mode<1 || mode>6)return end;
            Vector d=end-start;
            double len=d.Length;
            if(len<0.001)return end;
            double a=t*t*(3-2*t), phase=Math.PI*a, envelope=Math.Sin(phase);
            double side=(i%2==0?1:-1), amount=Math.Min(205,len*.32)*(.77+.23*Math.Cos(i*3.72));
            double bend=0;
            switch(mode)
            {
                case 1: bend=.18*envelope;break;
                case 2: bend=Math.Sin(phase*2)*envelope*1.35; a+=.112*Math.Sin(phase*3)*envelope; break;
                case 3: bend=.73*Math.Sin(phase*3+i*.52)*envelope;break;
                case 4: a=1-Math.Exp(-6*t)*(Math.Cos(9*t)+(2.0/3)*Math.Sin(9*t));a+=t*t*Math.Exp(-6)*(Math.Cos(9)+(2.0/3)*Math.Sin(9));bend=.17*envelope; break;
                case 5: bend=1.36*envelope;side=d.X<0?1:-1;break;
                case 6: bend=(.65*Math.Cos(i*4.4)+Math.Sin(phase*2.1+i*2.2))*envelope;a+=.11*Math.Cos(i*.7+phase*4)*envelope;break;
            }
            return start+d*a+new Vector(-d.Y,d.X)*(side*bend*amount/len);
        }
        // Keep the last frame alive while Explorer validates and applies the layout.
        // A graphics error is optional. A failed desktop write must escape and must never be retried here.
        public static void Run(Layout before,Layout target,int mode,bool enabled,
            Func<Layout,Layout,int,IFlight> create,Action<Layout,Layout> apply)
        {
            IFlight flight=null;
            Thread writer=null;
            ExceptionDispatchInfo failure=null;
            // Start the single validated Shell write behind the moving overlay. Explorer
            // gets most of the animation duration to position and repaint both monitors.
            Action beginWrite=delegate{
                if(writer!=null)return;
                var task=new Thread(new ThreadStart(delegate{
                    try{apply(before,target);}
                    catch(Exception ex){failure=ExceptionDispatchInfo.Capture(ex);}
                }));
                task.SetApartmentState(ApartmentState.STA);
                task.IsBackground=true;
                task.Start();
                writer=task;
            };
            try{
                if(enabled && mode>0 && mode<=6 && before.Icons.Count<=1000){
                    try{
                        flight=create(before,target,mode);
                        if(flight!=null)flight.Play(beginWrite);
                    }catch(Exception ex){
                        Trace.WriteLine(ex.GetType().Name);
                        if(writer==null){Close(flight);flight=null;}
                    }
                }
                if(writer==null)apply(before,target);
                else{
                    writer.Join();
                    if(failure!=null)failure.Throw();
                }
                if(flight!=null){
                    try{flight.WaitForPaint();}catch(Exception ex){Trace.WriteLine(ex.GetType().Name);}
                }
            }finally{Close(flight);}
        }
        static void Close(IFlight flight){
            if(flight==null)return;
            try{flight.Dispose();}catch(Exception ex){Trace.WriteLine(ex.GetType().Name);}
        }
    }

    internal interface IFlight : IDisposable
    {
        void Play(Action beginWrite);
        void WaitForPaint();
    }

    internal static class Sky
    {
        static Brush Ink(string c){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));b.Freeze();return b;}
        static readonly DrawingImage landscape=Make();
        // The sky and ridges are cached vector artwork. Only the icons redraw during playback.
        static DrawingImage Make()
        {
            var g=new DrawingGroup();
            using(var d=g.Open()){
                var sky=new LinearGradientBrush { StartPoint=new Point(.45,0), EndPoint=new Point(.54,1) };
                sky.GradientStops.Add(new GradientStop(Color.FromRgb(70,99,161),0));
                sky.GradientStops.Add(new GradientStop(Color.FromRgb(151,178,215),.25));
                sky.GradientStops.Add(new GradientStop(Color.FromRgb(248,192,165),.49));
                sky.GradientStops.Add(new GradientStop(Color.FromRgb(101,136,178),.72));
                sky.GradientStops.Add(new GradientStop(Color.FromRgb(37,65,121),1));
                d.DrawRectangle(sky,null,new Rect(0,0,800,435));
                var haze=new RadialGradientBrush(Color.FromArgb(202,255,226,177),Color.FromArgb(0,255,200,151));
                d.DrawEllipse(haze,null,new Point(495,197),355,150);
                string[] clouds={
                   "M0 83 Q83 96 193 92 Q238 90 259 96 Q210 96 161 101 Q102 104 0 87Z",
                   "M800 109 Q733 107 683 112 Q635 114 529 125 Q651 119 743 121 L800 115Z",
                   "M274 136 Q342 123 429 133 Q361 131 327 136Z",
                   "M104 145 Q240 142 341 150 Q203 150 104 145Z"};
                foreach(var path in clouds)d.DrawGeometry(Ink("#3EFBE3D4"),null,Geometry.Parse(path));
                string[] ridges={
                    "M0 180 L98 150 156 171 196 164 230 173 260 163 304 181 348 176 409 199 459 191 499 201 553 179 581 181 627 160 672 172 733 144 800 137",
                    "M0 143 L59 167 101 175 163 206 211 193 233 202 271 197 345 212 381 208 441 226 492 223 573 203 638 209 692 183 749 193 800 179",
                    "M0 194 Q66 187 135 228 T273 235 Q325 228 390 255 Q480 267 520 231 Q569 211 627 225 Q707 186 800 191",
                    "M0 211 Q80 218 138 253 Q195 285 266 272 T389 288 Q467 277 496 266 T608 257 Q695 240 734 218 L800 209",
                    "M0 246 Q106 263 170 306 Q243 294 317 315 T483 302 Q558 290 606 279 Q646 271 703 277 Q750 251 800 254",
                    "M0 273 Q80 276 158 331 Q216 320 322 345 Q387 352 451 329 Q563 301 657 308 Q705 311 800 272",
                    "M0 305 Q113 308 197 357 Q335 407 442 361 Q543 334 633 346 Q735 320 800 308",
                    "M0 344 Q74 345 177 389 Q254 390 363 414 Q480 366 541 384 Q684 339 800 351"};
                string[] colors={"#9B8AA9","#807FA5","#656FA0","#505F90","#404F80","#2F426F","#1F345A","#172645"};
                for(int i=0;i<ridges.Length;i++){
                    var brush=new LinearGradientBrush((Color)ColorConverter.ConvertFromString(colors[i]),
                        (Color)ColorConverter.ConvertFromString(i<4?"#E6B5B8":"#506996"),90);
                    d.DrawGeometry(brush,null,Geometry.Parse(ridges[i]+" L800 435 0 435Z"));
                }
                // Sparse foreground fir silhouettes along the two edges.
                var random=new Random(71);
                for(int i=0;i<175;i++){
                    double x=random.NextDouble()*800, edge=Math.Pow(Math.Abs(x-400)/400,3);
                    double h=(9+random.NextDouble()*78)*edge;
                    double y=409-56*edge+random.NextDouble()*15;
                    d.PushTransform(new TranslateTransform(x,y));
                    d.PushTransform(new ScaleTransform(h/44,h/44));
                    d.DrawGeometry(Ink("#142644"),null,Geometry.Parse("M0 -45 -5 -26 -3 -27 -8 -16 -5 -18 -10 -6 -7 -9 -12 0 -1 -2 -1 6 1 6 1 -2 12 0 7 -9 10 -6 5 -18 8 -16 3 -27 5 -26Z"));
                    d.Pop();d.Pop();
                }
                d.DrawGeometry(Ink("#142644"),null,Geometry.Parse("M0 350 Q113 392 201 403 Q425 445 585 398 Q729 392 800 348 L800 435 0 435Z"));
            }
            g.ClipGeometry=new RectangleGeometry(new Rect(0,0,800,435));
            var result=new DrawingImage(g);result.Freeze();return result;
        }
        public static void Paint(DrawingContext d,Rect r){d.DrawImage(landscape,r);}
        static readonly Brush[] colors={Ink("#417DFF"),Ink("#FFBE45"),Ink("#F27562"),Ink("#7965FA"),Ink("#14B39B"),Ink("#459FD8")};
        public static void Icon(DrawingContext d,Rect r,int n)
        {
            n=n&0x7fffffff;
            d.PushTransform(new TranslateTransform(r.X,r.Y));d.PushTransform(new ScaleTransform(r.Width/20,r.Height/20));
            if(n%6==1){
                d.DrawRoundedRectangle(Brushes.Goldenrod,null,new Rect(0,2,9,7),2,2);
                d.DrawRoundedRectangle(Brushes.White,null,new Rect(1,5,18,12),2,2);
                d.DrawRoundedRectangle(Brushes.Gold,null,new Rect(0,7,20,11),2,2);
            }else{
                double rad=n%3==0?10:4;
                d.DrawRoundedRectangle(colors[n%6],new Pen(Brushes.Lavender,.7),new Rect(0,0,20,20),rad,rad);
                if(n%3==0)d.DrawEllipse(null,new Pen(Brushes.White,2),new Point(10,10),4.5,4.5);
                else if(n%3==1)d.DrawGeometry(Brushes.White,null,Geometry.Parse("M7 4L16 10L7 16Z"));
                else for(int j=0;j<3;j++)d.DrawRectangle(Brushes.White,null,new Rect(5,5+4*j,j==2?6:10,2));
            }
            d.Pop();d.Pop();
        }
    }

    // A testable preview of the same curves; no access to Explorer.
    internal sealed class FlightDemo : FrameworkElement
    {
        readonly Stopwatch clock=new Stopwatch();
        int mode;
        public FlightDemo(){Unloaded+=delegate{Stop();};}
        void Stop(){CompositionTarget.Rendering-=Tick;clock.Stop();}
        public void Play(int style){
            Stop();mode=style;clock.Restart();CompositionTarget.Rendering+=Tick;InvalidateVisual();
        }
        void Tick(object sender,EventArgs e){InvalidateVisual();if(clock.ElapsedMilliseconds>=1250)Stop();}
        protected override void OnRender(DrawingContext d){Draw(d,ActualWidth,ActualHeight,mode,clock.IsRunning?clock.Elapsed.TotalMilliseconds/1250:1);}
        internal static void Draw(DrawingContext d,double w,double h,int mode,double t)
        {
            if(w<1||h<1)return;
            Rect area=new Rect(0,0,w,h);
            d.PushClip(new RectangleGeometry(area,14,14));Sky.Paint(d,area);
            for(int i=0;i<30;i++){
                Point from=new Point(w*(.23+((i*13)%31)*.017), h*(.19+((i*17)%31)*.019));
                Point to=new Point(w*(i<15?.035:.81)+i%4*w*.042,h*(i<15?.07:.60)+(i%15/4)*h*.09);
                double p=MotionCurve.Phase(i,t);
                Point current=MotionCurve.At(mode,i,p,from,to);
                double size=Math.Max(11,w*.032);
                Sky.Icon(d,new Rect(current.X,current.Y,size,size),i);
            }
            d.Pop();
        }
    }
}
