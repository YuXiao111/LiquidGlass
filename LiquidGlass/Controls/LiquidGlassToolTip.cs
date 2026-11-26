using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃工具提示。尺寸自适应，三层玻璃管线与其余控件一致。
    /// 未显式设置 BackdropVisual 时，自动从 PlacementTarget 沿可视/逻辑树向上继承。
    /// </summary>
    public class LiquidGlassToolTip : ToolTip
    {
        private const double FrostMargin = 10;
        private const double CornerRadiusValue = 8;
        private const double BezelWidthValue = 12;

        static LiquidGlassToolTip()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassToolTip),
                new FrameworkPropertyMetadata(typeof(LiquidGlassToolTip)));
        }

        public LiquidGlassToolTip()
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
                typeof(LiquidGlassToolTip),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>
        /// 玻璃要采样/折射的背景 Visual。未设置时自动从 PlacementTarget 继承。
        /// </summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var tip = (LiquidGlassToolTip)d;
            tip.ApplyBackdrop();
            tip.UpdateGlass();
        }

        #endregion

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

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;

            // 模板中的 Freezable 会被冻结，替换为代码创建的未冻结实例。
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
                _effect = new GlassyEffect
                {
                    RefractiveIndex = 1.5f,
                    CornerRadius = (float)CornerRadiusValue,
                    BezelWidth = (float)BezelWidthValue
                };
                _glassCard.Effect = _effect;
            }

            ResolveBackdrop();
            ApplyBackdrop();
            UpdateGlass();
        }

        protected override void OnOpened(RoutedEventArgs e)
        {
            base.OnOpened(e);
            ResolveBackdrop();
            ApplyBackdrop();
            Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
        }

        /// <summary>
        /// 从 PlacementTarget 向上查找公开 BackdropVisual 属性的祖先并继承。
        /// </summary>
        private void ResolveBackdrop()
        {
            if (BackdropVisual != null)
            {
                return;
            }

            DependencyObject? current = PlacementTarget as DependencyObject;
            while (current != null)
            {
                var prop = current.GetType().GetProperty(nameof(BackdropVisual),
                    BindingFlags.Public | BindingFlags.Instance);
                if (prop != null && prop.GetValue(current) is Visual visual)
                {
                    BackdropVisual = visual;
                    return;
                }

                current = VisualTreeHelper.GetParent(current)
                          ?? LogicalTreeHelper.GetParent(current);
            }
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

        private void UpdateGlass()
        {
            if (_frostLayer == null || _glassCard == null || _tintLayer == null ||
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

            var radius = (float)CornerRadiusValue;

            if (_frostClip != null)
            {
                _frostClip.Rect = new Rect(FrostMargin, FrostMargin, w, h);
                _frostClip.RadiusX = radius;
                _frostClip.RadiusY = radius;
            }

            _glassCard.CornerRadius = new CornerRadius(radius);
            _tintLayer.CornerRadius = new CornerRadius(radius);

            var frostW = w + FrostMargin * 2;
            var frostH = h + FrostMargin * 2;

            Point origin;
            try
            {
                origin = _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassToolTip] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);

            _effect.CornerRadius = radius;
            _effect.BezelWidth = (float)BezelWidthValue;
            _effect.TextureSize = new Point(w, h);
            _effect.GlassCenter = new Point(w * 0.5, h * 0.5);
            _effect.GlassSize = new Point(w, h);
        }
    }
}
