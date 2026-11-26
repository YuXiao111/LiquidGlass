using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃进度条。轨道采用三层玻璃管线，上方光带持续循环滚动，
    /// 呈现一直加载的效果（IsIndeterminate 语义）。
    /// </summary>
    public class LiquidGlassProgressBar : ProgressBar
    {
        private const double IndicatorWidth = 80;
        private const double DefaultTrackWidth = 240;

        static LiquidGlassProgressBar()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassProgressBar),
                new FrameworkPropertyMetadata(typeof(LiquidGlassProgressBar)));
        }

        public LiquidGlassProgressBar()
        {
            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(UpdateGlass), DispatcherPriority.Background);

            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is bool visible && visible)
                    Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            };
            GlassUpdateHelper.HookAutoUpdate(this, UpdateGlass);
        }

        #region BackdropVisual 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(
                nameof(BackdropVisual),
                typeof(Visual),
                typeof(LiquidGlassProgressBar),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>
        /// 玻璃要采样/折射的背景 Visual，例如 MainWindow 中承载点阵内容的 Grid。
        /// </summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var bar = (LiquidGlassProgressBar)d;
            bar.ApplyBackdrop();
            bar.UpdateGlass();
        }

        #endregion

        private Border? _frostLayer;
        private Border? _glassCard;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private TranslateTransform? _indicatorTransform;
        private Border? _indicatorClipBorder;
        private RectangleGeometry? _indicatorClipGeometry;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _indicatorTransform = GetTemplateChild("IndicatorTransform") as TranslateTransform;
            _indicatorClipBorder = GetTemplateChild("IndicatorClip") as Border;

            // ControlTemplate 中的 RectangleGeometry 会被冻结为只读，
            // 在代码中替换为未冻结实例，才能随尺寸动态更新圆角裁剪区域。
            if (_indicatorClipBorder != null)
            {
                _indicatorClipGeometry = new RectangleGeometry();
                _indicatorClipBorder.Clip = _indicatorClipGeometry;
            }

            // ControlTemplate 中的 VisualBrush 是 Freezable，模板应用后会被冻结为只读。
            // 必须在代码中 new 出新的未冻结实例替换 Background。
            if (_frostLayer != null)
            {
                _frostBackdrop = CreateBackdropBrush();
                _frostLayer.Background = _frostBackdrop;
            }

            if (_glassCard != null)
            {
                _glassBackdrop = CreateBackdropBrush();
                _glassCard.Background = _glassBackdrop;
            }

            ApplyBackdrop();
            UpdateGlass();
            UpdateIndicatorClip();
            StartIndeterminateAnimation();
        }

        /// <summary>
        /// 按实际尺寸更新光带容器的圆角裁剪区域，使光带滚动到两端时仍保持轨道圆角。
        /// </summary>
        private void UpdateIndicatorClip()
        {
            if (_indicatorClipGeometry == null || _indicatorClipBorder == null)
            {
                return;
            }

            var w = _indicatorClipBorder.ActualWidth;
            var h = _indicatorClipBorder.ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            var radius = Math.Min(9.0, Math.Min(w, h) / 2);
            _indicatorClipGeometry.Rect = new Rect(0, 0, w, h);
            _indicatorClipGeometry.RadiusX = radius;
            _indicatorClipGeometry.RadiusY = radius;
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

        /// <summary>
        /// 启动光带的无限循环平移动画，实现持续加载效果。
        /// </summary>
        private void StartIndeterminateAnimation()
        {
            if (_indicatorTransform == null)
            {
                return;
            }

            var trackWidth = ActualWidth > 0 ? ActualWidth : DefaultTrackWidth;
            var animation = new DoubleAnimation
            {
                From = -IndicatorWidth,
                To = trackWidth,
                Duration = TimeSpan.FromSeconds(1.8),
                RepeatBehavior = RepeatBehavior.Forever
            };
            _indicatorTransform.BeginAnimation(TranslateTransform.XProperty, animation);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateGlass();
            UpdateIndicatorClip();
            StartIndeterminateAnimation();
        }

        private void UpdateGlass()
        {
            if (_frostLayer == null || _glassCard == null ||
                _frostBackdrop == null || _glassBackdrop == null ||
                BackdropVisual == null)
            {
                return;
            }

            var w = _glassCard.ActualWidth;
            var h = _glassCard.ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            var frostW = _frostLayer.ActualWidth;
            var frostH = _frostLayer.ActualHeight;

            Point origin;
            try
            {
                origin = _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassProgressBar] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);
        }
    }
}
