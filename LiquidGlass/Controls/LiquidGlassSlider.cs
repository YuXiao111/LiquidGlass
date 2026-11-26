using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃 Slider。轨道与滑块均带玻璃质感，滑块为圆形。
    /// 通过 BackdropVisual 指定要采样/折射的背景 Visual。
    /// </summary>
    public class LiquidGlassSlider : Slider
    {
        static LiquidGlassSlider()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassSlider),
                new FrameworkPropertyMetadata(typeof(LiquidGlassSlider)));
        }

        public LiquidGlassSlider()
        {
            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(UpdateGlass), DispatcherPriority.Background);

            // 控件从不可见变为可见时重新采样玻璃（如切换 Tab、Collapsed 恢复）
            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is bool visible && visible)
                    Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            };
            GlassUpdateHelper.HookAutoUpdate(this, UpdateGlass);
        }

        #region BackdropVisual 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassSlider),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var slider = (LiquidGlassSlider)d;
            slider.ApplyBackdrop();
            slider.UpdateGlass();
        }

        #endregion

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(double),
                typeof(LiquidGlassSlider),
                new FrameworkPropertyMetadata(6.0));

        public double CornerRadius
        {
            get => (double)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        #region 拖动状态与值气泡定位

        /// <summary>滑块是否正在被拖动（用于显示当前值气泡）</summary>
        public static readonly DependencyProperty IsThumbDraggingProperty =
            DependencyProperty.Register(nameof(IsThumbDragging), typeof(bool),
                typeof(LiquidGlassSlider),
                new FrameworkPropertyMetadata(false));

        public bool IsThumbDragging
        {
            get => (bool)GetValue(IsThumbDraggingProperty);
            set => SetValue(IsThumbDraggingProperty, value);
        }

        #endregion

        private Border? _glassTrack;
        private VisualBrush? _trackBackdrop;
        private Thumb? _thumb;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _glassTrack = GetTemplateChild("GlassTrack") as Border;

            // 模板中的 VisualBrush 是 Freezable，会被冻结为只读，用代码实例替换
            if (_glassTrack != null)
            {
                _trackBackdrop = CreateBackdropBrush();
                _glassTrack.Background = _trackBackdrop;
            }

            // 查找 Thumb 并订阅拖动事件，用于显示当前值气泡
            _thumb = GetTemplateChild("PART_Thumb") as Thumb;
            if (_thumb != null)
            {
                _thumb.DragStarted += (_, _) => IsThumbDragging = true;
                _thumb.DragCompleted += (_, _) => IsThumbDragging = false;
            }

            ApplyBackdrop();
            UpdateGlass();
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
            if (_trackBackdrop != null && BackdropVisual != null)
            {
                _trackBackdrop.Visual = BackdropVisual;
            }
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateGlass();
        }

        private void UpdateGlass()
        {
            if (_glassTrack == null || _trackBackdrop == null || BackdropVisual == null)
            {
                return;
            }

            var w = _glassTrack.ActualWidth;
            var h = _glassTrack.ActualHeight;
            if (w <= 0 || h <= 0)
            {
                return;
            }

            Point origin;
            try
            {
                origin = _glassTrack.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassSlider] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _trackBackdrop.Viewbox = new Rect(origin.X, origin.Y, w, h);
            _trackBackdrop.Viewport = new Rect(0, 0, w, h);
        }
    }
}
