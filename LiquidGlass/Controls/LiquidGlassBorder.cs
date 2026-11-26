using LiquidGlass.Extensions;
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
    /// 液体玻璃边框容器。Border 不是 Control、没有 ControlTemplate，
    /// 因此在代码中动态构建磨砂层 + 折射层 + 色调层作为自身 Child，
    /// 用户内容通过 GlassContent（或直接设置的 Child）叠加在玻璃之上。
    /// </summary>
    public class LiquidGlassBorder : Border
    {
        private const double FrostMargin = 20;

        private bool _built;
        private Grid? _root;
        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private ContentPresenter? _contentPresenter;

        public LiquidGlassBorder()
        {
            Loaded += (_, _) =>
            {
                BuildGlass();
                Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            };
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is bool visible && visible)
                    Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            };
            GlassUpdateHelper.HookAutoUpdate(this, UpdateGlass);
        }

        #region 依赖属性

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassBorder),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var border = (LiquidGlassBorder)d;
            border.ApplyBackdrop();
            border.UpdateGlass();
        }

        /// <summary>叠加在玻璃之上的内容。</summary>
        public static readonly DependencyProperty GlassContentProperty =
            DependencyProperty.Register(nameof(GlassContent), typeof(object),
                typeof(LiquidGlassBorder),
                new FrameworkPropertyMetadata(null, OnGlassContentChanged));

        public object GlassContent
        {
            get => GetValue(GlassContentProperty);
            set => SetValue(GlassContentProperty, value);
        }

        private static void OnGlassContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var border = (LiquidGlassBorder)d;
            if (border._contentPresenter != null)
            {
                border._contentPresenter.Content = e.NewValue;
            }
        }

        /// <summary>色调层画刷，默认 #60F2F5FA。</summary>
        public static readonly DependencyProperty TintBrushProperty =
            DependencyProperty.Register(nameof(TintBrush), typeof(Brush),
                typeof(LiquidGlassBorder),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(0x60, 0xF2, 0xF5, 0xFA)),
                    OnTintBrushChanged));

        public Brush TintBrush
        {
            get => (Brush)GetValue(TintBrushProperty);
            set => SetValue(TintBrushProperty, value);
        }

        private static void OnTintBrushChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var border = (LiquidGlassBorder)d;
            if (border._tintLayer != null)
            {
                border._tintLayer.Background = e.NewValue as Brush;
            }
        }

        /// <summary>磨砂模糊半径，默认 2。</summary>
        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassBorder),
                new FrameworkPropertyMetadata(2.0, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var border = (LiquidGlassBorder)d;
            if (border._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        /// <summary>折射边缘区宽度，默认 30。</summary>
        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassBorder),
                new FrameworkPropertyMetadata(30.0f, OnBezelWidthChanged));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        private static void OnBezelWidthChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((LiquidGlassBorder)d).UpdateGlass();

        #endregion

        /// <summary>
        /// 构建玻璃层。Border 无 ControlTemplate，全部在代码中创建（均未冻结，可安全修改）。
        /// </summary>
        private void BuildGlass()
        {
            if (_built)
            {
                return;
            }
            _built = true;

            // 若用户直接设置了 Child，将其作为内容显示
            var userChild = Child;

            _root = new Grid();

            // 磨砂模糊层（四周扩边，Blur 边缘落在可视区外）
            _frostLayer = new Border
            {
                Margin = new Thickness(-FrostMargin),
                IsHitTestVisible = false,
                Effect = new BlurEffect { Radius = FrostRadius }
            };
            _frostBackdrop = CreateBackdropBrush();
            _frostLayer.Background = _frostBackdrop;
            _root.Children.Add(_frostLayer);

            // 玻璃折射着色器层
            _glassCard = new Border
            {
                ClipToBounds = true,
                SnapsToDevicePixels = true
            };
            _glassBackdrop = CreateBackdropBrush();
            _glassCard.Background = _glassBackdrop;
            _effect = new GlassyEffect { RefractiveIndex = 1.5f };
            _glassCard.Effect = _effect;
            _root.Children.Add(_glassCard);

            // 色调叠加层
            _tintLayer = new Border
            {
                IsHitTestVisible = false,
                Background = TintBrush
            };
            _root.Children.Add(_tintLayer);

            // 用户内容层
            _contentPresenter = new ContentPresenter
            {
                Content = GlassContent ?? userChild,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _root.Children.Add(_contentPresenter);

            Child = _root;
            ApplyBackdrop();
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
            if (_frostBackdrop != null && BackdropVisual != null)
            {
                _frostBackdrop.Visual = BackdropVisual;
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

        /// <summary>
        /// 按当前尺寸/位置设置采样区域与 shader 参数（代码创建的对象未冻结，可直接设置）。
        /// </summary>
        private void UpdateGlass()
        {
            if (!_built || _frostLayer == null || _glassCard == null || _tintLayer == null ||
                _frostBackdrop == null || _glassBackdrop == null || _effect == null ||
                BackdropVisual == null)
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
            _frostLayer.Clip = new RectangleGeometry(
                new Rect(FrostMargin, FrostMargin, w, h), radius, radius);
            _glassCard.CornerRadius = CornerRadius;
            _tintLayer.CornerRadius = CornerRadius;

            var frostW = w + FrostMargin * 2;
            var frostH = h + FrostMargin * 2;

            Point origin;
            try
            {
                origin = _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassBorder] TranslatePoint 失败: {ex.Message}");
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
