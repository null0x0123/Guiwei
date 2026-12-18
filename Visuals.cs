using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Input;

namespace Guiwei
{
    // Same vector paths at all scales, including the Win32 icon.
    public sealed class Emblem : FrameworkElement
    {
        public Emblem(double size){Width=Height=size;}
        protected override void OnRender(DrawingContext d){Draw(d,ActualWidth);}
        internal static void Draw(DrawingContext d,double size)
        {
            d.PushTransform(new ScaleTransform(size/100,size/100));
            d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(65,109,252),Color.FromRgb(17,58,197), new Point(0,0),new Point(.7,1)),null,new Rect(0,0,100,100),24,24);
            d.DrawGeometry(Brushes.White,null,Geometry.Parse("M18 25Q18 18 25 18H48V47H18ZM18 53H47V82H25Q18 82 18 75ZM53 53H82V75Q82 82 75 82H53Z"));
            d.DrawGeometry(new SolidColorBrush(Color.FromRgb(190,218,255)),null,Geometry.Parse("M18 53H47V82Z"));
            d.PushTransform(new RotateTransform(12,69,29));
            d.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(255,206,70)),null,new Rect(55,15,29,29),6,6);
            d.Pop(); d.Pop();
        }
    }
    internal static class Caption
    {
        const double Radius=16;
        static void ApplyCorners(Window w,Grid frame)
        {
            if(frame==null || frame.ActualWidth<1 || frame.ActualHeight<1)return;
            double r=w.WindowState==WindowState.Maximized?0:Radius;
            var edge=frame.Children[frame.Children.Count-1] as Border;
            if(edge!=null)edge.CornerRadius=new CornerRadius(r);
            frame.Clip=r==0 ? null : new RectangleGeometry(new Rect(0,0,frame.ActualWidth,frame.ActualHeight),r,r);
        }
        static void StateChanged(object sender,EventArgs e)
        {
            Window w=(Window)sender;
            var chrome=WindowChrome.GetWindowChrome(w);
            if(chrome!=null)chrome.CornerRadius=new CornerRadius(w.WindowState==WindowState.Maximized?0:Radius);
            ApplyCorners(w,w.Content as Grid);
        }
        // Keep system drag, double-click, snap and resize handling. Only glyphs hit-test as controls.
        public static Grid Frame(Window w,UIElement body,Brush paper,Brush text,bool rail,Brush outline=null)
        {
            bool resize=w.ResizeMode==ResizeMode.CanResize||w.ResizeMode==ResizeMode.CanResizeWithGrip;
            if(WindowChrome.GetWindowChrome(w)==null) {
                w.StateChanged+=StateChanged;
                WindowChrome.SetWindowChrome(w,new WindowChrome{
                    ResizeBorderThickness=new Thickness(resize?5:0), CaptionHeight=resize?31:36,
                    GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(Radius), UseAeroCaptionButtons=false});
            }
            Grid grid=new Grid{Background=paper};
            if(!rail) {
                FrameworkElement el=(FrameworkElement)body;
                Thickness m=el.Margin; el.Margin=new Thickness(m.Left,m.Top+36,m.Right,m.Bottom);
            }
            grid.Children.Add(body);
            StackPanel bar=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
            grid.Children.Add(bar);
            if(w.ResizeMode!=ResizeMode.NoResize)
                bar.Children.Add(Key("\uE921","最小化",text,delegate{SystemCommands.MinimizeWindow(w);}));
            if(resize){
                Button max=Key("\uE922","最大化或还原",text,delegate{
                    if(w.WindowState==WindowState.Maximized)SystemCommands.RestoreWindow(w);else SystemCommands.MaximizeWindow(w);
                });
                max.SetBinding(Button.ContentProperty,new System.Windows.Data.Binding("WindowState"){Source=w,Converter=new StateSymbol()});
                bar.Children.Add(max);
            }
            bar.Children.Add(Key("\uE8BB","关闭",text,delegate{w.Close();}));
            // The native region clips the actual HWND, while the inner outline follows it on every DPI.
            var rim=new Border {IsHitTestVisible=false,CornerRadius=new CornerRadius(Radius),
                BorderBrush=outline??new SolidColorBrush(Color.FromArgb(130,127,136,180)),
                BorderThickness=new Thickness(outline==null?1:1.6)};
            grid.Children.Add(rim);
            grid.SizeChanged+=delegate{ApplyCorners(w,grid);};
            return grid;
        }
        sealed class StateSymbol:System.Windows.Data.IValueConverter
        {
            public object Convert(object v,Type t,object a,System.Globalization.CultureInfo c){return (WindowState)v==WindowState.Maximized?"\uE923":"\uE922";}
            public object ConvertBack(object v,Type t,object a,System.Globalization.CultureInfo c){return DependencyProperty.UnsetValue;}
        }
        static Button Key(string glyph,string label,Brush fg,RoutedEventHandler click)
        {
            var b=new Button{Content=glyph,Width=46,Height=36,ToolTip=label,
                FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=11,Focusable=false};
            // Local values would outrank the template's hover and pressed triggers.
            var style=new Style(typeof(Button));
            style.Setters.Add(new Setter(Button.ForegroundProperty,fg));
            style.Setters.Add(new Setter(Button.BackgroundProperty,Brushes.Transparent));
            b.Style=style;
            var template=new ControlTemplate(typeof(Button));
            var border=new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
            var cp=new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            border.AppendChild(cp);template.VisualTree=border;
            var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
            bool close=label=="关闭";
            var ink=fg as SolidColorBrush;
            bool dark=ink==null || ink.Color.R+ink.Color.G+ink.Color.B>384;
            var hoverFill=new SolidColorBrush(dark?Color.FromArgb(52,200,208,255):Color.FromArgb(39,39,52,98));
            var downFill=new SolidColorBrush(dark?Color.FromArgb(85,200,208,255):Color.FromArgb(68,39,52,98));
            hover.Setters.Add(new Setter(Button.BackgroundProperty,close?new SolidColorBrush(Color.FromRgb(205,39,57)):hoverFill));
            if(close)hover.Setters.Add(new Setter(Button.ForegroundProperty,Brushes.White));
            template.Triggers.Add(hover);
            var down=new Trigger{Property=Button.IsPressedProperty,Value=true};
            down.Setters.Add(new Setter(Button.BackgroundProperty,close?new SolidColorBrush(Color.FromRgb(157,25,43)):downFill));
            if(close)down.Setters.Add(new Setter(Button.ForegroundProperty,Brushes.White));
            template.Triggers.Add(down);b.Template=template;
            WindowChrome.SetIsHitTestVisibleInChrome(b,true);System.Windows.Automation.AutomationProperties.SetName(b,label);
            b.Click+=click;return b;
        }
    }
}
