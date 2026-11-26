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
    /// 液体玻璃切换按钮。开启时显示红色玻璃与 "On"，关闭时显示蓝色玻璃与 "Off"。
    /// 通过 BackdropVisual 指定要采样/折射的背景 Visual，控件自动完成磨砂模糊与折射着色。
    /// </summary>
    public class LiquidGlassToggleButton : ToggleButton
    {
        static LiquidGlassToggleButton()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassToggleButton),
                new FrameworkPropertyMetadata(typeof(LiquidGlassToggleButton)));
        }

        public LiquidGlassToggleButton()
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
                typeof(LiquidGlassToggleButton),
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
            var toggleButton = (LiquidGlassToggleButton)d;
            toggleButton.ApplyBackdrop();
            toggleButton.UpdateGlass();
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

        protected override void OnClick()
        {
            base.OnClick();
            UpdateGlass();
        }

        /// <summary>
        /// 按控件在背景中的实际位置设置采样区域（Viewbox/Viewport）。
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
                Debug.WriteLine($"[LiquidGlassToggleButton] TranslatePoint 失败: {ex.Message}");
                origin = new Point(0, 0);
            }

            _frostBackdrop.Viewbox = new Rect(origin.X, origin.Y, frostW, frostH);
            _frostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _glassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _glassBackdrop.Viewport = new Rect(0, 0, w, h);
        }
    }
}
