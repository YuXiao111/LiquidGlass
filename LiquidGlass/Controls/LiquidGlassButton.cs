using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃按钮。通过 BackdropVisual 指定要采样/折射的背景 Visual（通常是承载内容的 Grid），
    /// 控件自动完成磨砂模糊、折射着色与点击交互，无需任何外部代码后台。
    /// </summary>
    public class LiquidGlassButton : Button
    {
        static LiquidGlassButton()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassButton),
                new FrameworkPropertyMetadata(typeof(LiquidGlassButton)));
        }

        public LiquidGlassButton()
        {
            // 布局完成后再算一次，确保 TranslatePoint 与 ActualWidth 有效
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
            DependencyProperty.Register(
                nameof(BackdropVisual),
                typeof(Visual),
                typeof(LiquidGlassButton),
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
            var button = (LiquidGlassButton)d;
            button.ApplyBackdrop();
            button.UpdateGlass();
        }

        #endregion

        private Border? _frostLayer;
        private Border? _glassCard;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;

            // 关键：ControlTemplate 中的 VisualBrush 是 Freezable，模板应用后会被冻结为只读。
            // 必须在代码中 new 出新的未冻结实例替换 Background，才能设置 Visual/Viewbox/Viewport。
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

        /// <summary>
        /// 给两个代码创建的 VisualBrush 设置采样源（未冻结，可安全修改）。
        /// </summary>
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

        protected override void OnClick()
        {
            base.OnClick();
            UpdateGlass();
        }

        /// <summary>
        /// 按按钮在背景中的实际位置设置采样区域（Viewbox/Viewport）。
        /// shader 的 TextureSize/GlassCenter/GlassSize 已在模板中按固定尺寸 240x72 写死。
        /// </summary>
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
                Debug.WriteLine($"[LiquidGlassButton] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);
        }
    }
}
