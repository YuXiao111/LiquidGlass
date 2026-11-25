using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃窗体。带自定义标题栏（可拖动、最小化/最大化/关闭）与玻璃背景。
    /// 通过 BackdropVisual 指定要采样/折射的背景 Visual；
    /// 未指定时采样模板内的默认背景层。
    /// 所有模板中的 Freezable 在 OnApplyTemplate 中用代码实例替换，避免只读异常。
    /// </summary>
    public class LiquidGlassWindow : Window
    {
        private const double FrostMargin = 24;

        static LiquidGlassWindow()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(typeof(LiquidGlassWindow)));
        }

        public LiquidGlassWindow()
        {
            // 这些属性必须在构造阶段确定，放在样式 Setter 中可能不生效
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;

            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(UpdateGlass), DispatcherPriority.Background);
        }

        #region 依赖属性

        /// <summary>玻璃要采样/折射的背景 Visual（可选，未设置时采样默认背景层）。</summary>
        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var win = (LiquidGlassWindow)d;
            win.ApplyBackdrop();
            win.UpdateGlass();
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new CornerRadius(18)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(2.0, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var win = (LiquidGlassWindow)d;
            if (win._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(30.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        /// <summary>窗体边框画刷（可开放设置颜色）。</summary>
        public static readonly DependencyProperty WindowBorderBrushProperty =
            DependencyProperty.Register(nameof(WindowBorderBrush), typeof(Brush),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x60, 0xB0, 0xA8, 0xF5))));

        public Brush WindowBorderBrush
        {
            get => (Brush)GetValue(WindowBorderBrushProperty);
            set => SetValue(WindowBorderBrushProperty, value);
        }

        public static readonly DependencyProperty WindowBorderThicknessProperty =
            DependencyProperty.Register(nameof(WindowBorderThickness), typeof(Thickness),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new Thickness(1)));

        public Thickness WindowBorderThickness
        {
            get => (Thickness)GetValue(WindowBorderThicknessProperty);
            set => SetValue(WindowBorderThicknessProperty, value);
        }

        /// <summary>标题栏背景画刷（可开放设置颜色）。</summary>
        public static readonly DependencyProperty TitleBarBackgroundProperty =
            DependencyProperty.Register(nameof(TitleBarBackground), typeof(Brush),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new SolidColorBrush(System.Windows.Media.Color.FromArgb(0x20, 0x5A, 0x6A, 0x9A))));

        public Brush TitleBarBackground
        {
            get => (Brush)GetValue(TitleBarBackgroundProperty);
            set => SetValue(TitleBarBackgroundProperty, value);
        }

        #endregion

        private Grid? _root;
        private RectangleGeometry? _rootClip;
        private Border? _backdropLayer;
        private Grid? _glassLayer;
        private RectangleGeometry? _glassLayerClip;
        private Border? _titleBar;
        private Border? _windowBorder;
        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _root = GetTemplateChild("RootGrid") as Grid;
            // 给最外层容器加圆角 Clip，一次性裁掉所有层超出圆角的黑色像素
            if (_root != null)
            {
                _rootClip = new RectangleGeometry();
                _root.Clip = _rootClip;
            }

            _backdropLayer = GetTemplateChild("BackdropLayer") as Border;
            _glassLayer = GetTemplateChild("GlassLayer") as Grid;
            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;
            _titleBar = GetTemplateChild("PART_TitleBar") as Border;
            _windowBorder = GetTemplateChild("WindowBorder") as Border;

            // 给整个玻璃层加圆角 Clip，裁掉 shader 在圆角外渗透的黑色像素（黑边）
            if (_glassLayer != null)
            {
                _glassLayerClip = new RectangleGeometry();
                _glassLayer.Clip = _glassLayerClip;
            }

            // 模板中的 Freezable 用代码 new 的未冻结实例替换
            if (_frostLayer != null)
            {
                _frostBackdrop = CreateBackdropBrush();
                _frostLayer.Background = _frostBackdrop;
                _frostClip = new RectangleGeometry();
                _frostLayer.Clip = _frostClip;
            }

            if (_glassCard != null)
            {
                _glassBackdrop = CreateBackdropBrush();
                _glassCard.Background = _glassBackdrop;
                _effect = new GlassyEffect { RefractiveIndex = 1.5f };
                _glassCard.Effect = _effect;
            }

            // 标题栏按钮
            HookWindowButton("PART_MinButton", () => WindowState = WindowState.Minimized);
            HookWindowButton("PART_MaxButton", ToggleMaximize);
            HookWindowButton("PART_CloseButton", Close);

            // 标题栏拖动
            if (GetTemplateChild("PART_TitleBar") is Border titleBar)
            {
                titleBar.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                    {
                        // 双击切换最大化，单击拖动
                        if (e.ClickCount == 2)
                        {
                            ToggleMaximize();
                        }
                        else
                        {
                            DragMove();
                        }
                    }
                };
            }

            ApplyBackdrop();
            UpdateGlass();
        }

        private void HookWindowButton(string name, Action action)
        {
            if (GetTemplateChild(name) is Button button)
            {
                button.Click += (_, _) => action();
            }
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        private static VisualBrush CreateBackdropBrush()
        {
            return new VisualBrush
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                ViewportUnits = BrushMappingMode.Absolute
            };
        }

        private void ApplyBackdrop()
        {
            // 优先使用用户指定的背景；否则用模板内的默认背景层
            Visual? source = BackdropVisual ?? _backdropLayer;

            if (_frostBackdrop != null && source != null)
            {
                _frostBackdrop.Visual = source;
            }

            if (_glassBackdrop != null && _frostLayer != null)
            {
                _glassBackdrop.Visual = _frostLayer;
            }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateGlass();
        }

        private void UpdateGlass()
        {
            if (_frostLayer == null || _glassCard == null || _tintLayer == null ||
                _frostBackdrop == null || _glassBackdrop == null || _effect == null)
            {
                return;
            }

            var w = ActualWidth;
            var h = ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            var radius = CornerRadius.TopLeft;
            var rootW = _root?.ActualWidth ?? 0;
            var rootH = _root?.ActualHeight ?? 0;

            // 最外层 RootGrid 圆角裁剪：裁掉所有层（含模糊羽化黑边）超出圆角的像素，
            // 让窗体四角完全透明，只显示圆角部分。
            if (_rootClip != null)
            {
                _rootClip.Rect = new Rect(0, 0, rootW, rootH);
                _rootClip.RadiusX = radius;
                _rootClip.RadiusY = radius;
            }

            // 玻璃层裁剪：按 RootGrid 尺寸裁成圆角
            if (_glassLayerClip != null)
            {
                _glassLayerClip.Rect = new Rect(0, 0, rootW, rootH);
                _glassLayerClip.RadiusX = radius;
                _glassLayerClip.RadiusY = radius;
            }

            // FrostLayer 裁剪：FrostLayer = RootGrid + 四周 FrostMargin 扩边，
            // 裁剪区域从 (FrostMargin, FrostMargin) 开始，尺寸为 RootGrid 尺寸（不是 Window 尺寸！）
            if (_frostClip != null)
            {
                _frostClip.Rect = new Rect(FrostMargin, FrostMargin, rootW, rootH);
                _frostClip.RadiusX = radius;
                _frostClip.RadiusY = radius;
            }

            _glassCard.CornerRadius = this.CornerRadius;
            _tintLayer.CornerRadius = this.CornerRadius;

            // 同步标题栏（上圆角）与边框圆角，使自定义 CornerRadius 全局一致
            if (_titleBar != null)
            {
                _titleBar.CornerRadius = new CornerRadius(radius, radius, 0, 0);
            }
            if (_windowBorder != null)
            {
                _windowBorder.CornerRadius = this.CornerRadius;
            }

            var frostW = rootW + FrostMargin * 2;
            var frostH = rootH + FrostMargin * 2;

            // 采样背景：若使用外部 Visual 需换算坐标；默认背景层则从 (0,0) 采样
            Point origin;
            try
            {
                origin = BackdropVisual != null
                    ? _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual)
                    : new Point(0, 0);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassWindow] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);

            _effect.CornerRadius = (float)radius;
            _effect.BezelWidth = BezelWidth;
            _effect.TextureSize = new Point(w, h);
            _effect.GlassCenter = new Point(w * 0.5, h * 0.5);
            _effect.GlassSize = new Point(w, h);
        }
    }
}
