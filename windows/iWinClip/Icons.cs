using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace IWinClip
{
    /// <summary>Simple line icons on a 24×24 grid (own drawings).</summary>
    static class Icons
    {
        public const string Clipboard = "M9,3.5 h6 a1,1 0 0 1 1,1 v1.5 a1,1 0 0 1 -1,1 h-6 a1,1 0 0 1 -1,-1 v-1.5 a1,1 0 0 1 1,-1 z M8,5 h-1.5 a2,2 0 0 0 -2,2 v12 a2,2 0 0 0 2,2 h11 a2,2 0 0 0 2,-2 v-12 a2,2 0 0 0 -2,-2 h-1.5 M8.5,12 h7 M8.5,16 h5";
        public const string Qr = "M4,4 h6 v6 h-6 z M14,4 h6 v6 h-6 z M4,14 h6 v6 h-6 z M14,14 h2.5 v2.5 h-2.5 z M17.5,17.5 h2.5 v2.5 h-2.5 z M14,20 h1 M20,14 v1";
        public const string Folder = "M3.5,7.5 a2,2 0 0 1 2,-2 h4 l2,2 h7 a2,2 0 0 1 2,2 v8 a2,2 0 0 1 -2,2 h-13 a2,2 0 0 1 -2,-2 z";
        public const string Power = "M12,3.5 v8 M7.2,6.8 a7,7 0 1 0 9.6,0";
        public const string Check = "M5,12.5 l4.5,4.5 l9.5,-10";
        public const string Doc = "M7,3.5 h6.5 l4.5,4.5 v12.5 h-11 z M13.5,3.5 v4.5 h4.5 M9.5,13 h5 M9.5,16.5 h5";
        public const string Quit = "M10,4.5 h-4 a1.5,1.5 0 0 0 -1.5,1.5 v12 a1.5,1.5 0 0 0 1.5,1.5 h4 M14.5,8 l4,4 l-4,4 M18.5,12 h-9";
        public const string Photo = "M4,5.5 h16 a1,1 0 0 1 1,1 v11 a1,1 0 0 1 -1,1 h-16 a1,1 0 0 1 -1,-1 v-11 a1,1 0 0 1 1,-1 z M3.5,16 l5,-5 l4,4 l2.5,-2.5 l5,5 M15.5,8.5 a1.2,1.2 0 1 0 0.01,0";
        public const string Text = "M5.5,5.5 h13 M12,5.5 v13 M9,18.5 h6";
        public const string Copy = "M9,8.5 h9.5 a1,1 0 0 1 1,1 v9.5 a1,1 0 0 1 -1,1 h-9.5 a1,1 0 0 1 -1,-1 v-9.5 a1,1 0 0 1 1,-1 z M5.5,15.5 a1,1 0 0 1 -1,-1 v-9.5 a1,1 0 0 1 1,-1 h9.5 a1,1 0 0 1 1,1";
        public const string Phone = "M8.5,3 h7 a2,2 0 0 1 2,2 v14 a2,2 0 0 1 -2,2 h-7 a2,2 0 0 1 -2,-2 v-14 a2,2 0 0 1 2,-2 z M10.5,18 h3";
        public const string Chevron = "M9.5,6 l6,6 l-6,6";
        public const string Close = "M7,7 l10,10 M17,7 l-10,10";
        public const string Book = "M4,5.5 a1,1 0 0 1 1,-1 h5 a2,2 0 0 1 2,2 v13 a2,2 0 0 0 -2,-2 h-5 a1,1 0 0 1 -1,-1 z M20,5.5 a1,1 0 0 0 -1,-1 h-5 a2,2 0 0 0 -2,2 v13 a2,2 0 0 1 2,-2 h5 a1,1 0 0 0 1,-1 z";
    }

    /// <summary>Draws one of the Icons as a stroke, scaled to Width×Height.</summary>
    sealed class IconView : Viewbox
    {
        public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
            nameof(Data), typeof(string), typeof(IconView), new PropertyMetadata(null, (d, e) => ((IconView)d).Build()));
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
            nameof(Stroke), typeof(Brush), typeof(IconView), new PropertyMetadata(Brushes.Gray, (d, e) => ((IconView)d).Build()));
        public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
            nameof(Thickness), typeof(double), typeof(IconView), new PropertyMetadata(1.7, (d, e) => ((IconView)d).Build()));

        public string Data { get => (string)GetValue(DataProperty); set => SetValue(DataProperty, value); }
        public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public double Thickness { get => (double)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

        public IconView()
        {
            Width = Height = 18;
            Stretch = Stretch.Uniform;
            SnapsToDevicePixels = true;
        }

        void Build()
        {
            if (Data == null) return;
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(new Path
            {
                Data = Geometry.Parse(Data),
                Stroke = Stroke,
                StrokeThickness = Thickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            });
            Child = canvas;
        }
    }
}
