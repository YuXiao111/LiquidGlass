using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃日期选择器。继承原生 DatePicker，SelectedDate / DisplayDate /
    /// SelectedDateFormat 等语义完全保留；主控件为三层玻璃，下拉日历套玻璃面板。
    /// 通过 BackdropVisual 指定要采样/折射的背景 Visual。
    /// </summary>
    public class LiquidGlassDatePicker : DatePicker
    {
        private const double FrostMargin = 12;

        static LiquidGlassDatePicker()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(typeof(LiquidGlassDatePicker)));
        }

        public LiquidGlassDatePicker()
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

        #region 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var picker = (LiquidGlassDatePicker)d;
            picker.ApplyBackdrop();
            picker.UpdateGlass();
        }

        public static readonly DependencyProperty WatermarkProperty =
            DependencyProperty.Register(nameof(Watermark), typeof(string),
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(string.Empty, OnWatermarkChanged));

        /// <summary>未选择日期时的水印文字（留空则使用系统默认提示）。</summary>
        public string Watermark
        {
            get => (string)GetValue(WatermarkProperty);
            set => SetValue(WatermarkProperty, value);
        }

        private static void OnWatermarkChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((LiquidGlassDatePicker)d).ApplyWatermark();

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(new CornerRadius(12)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(1.5, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var picker = (LiquidGlassDatePicker)d;
            if (picker._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassDatePicker),
                new FrameworkPropertyMetadata(18.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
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
            // 必须先让基类挂接 PART_TextBox / PART_Button / PART_Popup，
            // 并把内部 Calendar 放入 Popup.Child，之后再做外观处理。
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;

            // 模板中的 Freezable 会被冻结为只读，用代码 new 的未冻结实例替换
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

            ApplyWatermark();
            WrapPopupCalendar();
            ApplyBackdrop();
            UpdateGlass();
        }

        /// <summary>把自定义水印写到原生 DatePickerTextBox 的 Watermark 属性。</summary>
        private void ApplyWatermark()
        {
            if (string.IsNullOrEmpty(Watermark))
            {
                return;
            }

            var textBox = GetTemplateChild("PART_TextBox");
            var prop = textBox?.GetType().GetProperty(nameof(Watermark),
                BindingFlags.Public | BindingFlags.Instance);
            prop?.SetValue(textBox, Watermark);
        }

        /// <summary>
        /// DatePicker 基类在 OnApplyTemplate 中会把内部 Calendar 直接设为 PART_Popup.Child，
        /// 因此模板里 Popup 保持为空。这里在基类初始化后，用玻璃面板 Border 包裹该 Calendar，
        /// Calendar 实例不变，选中/键盘/BlackoutDates 等原生行为完全保留。
        /// </summary>
        private void WrapPopupCalendar()
        {
            if (GetTemplateChild("PART_Popup") is not Popup popup)
            {
                return;
            }

            if (popup.Child is Border || popup.Child is not UIElement calendar)
            {
                return;
            }

            popup.Child = null;
            popup.Child = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromArgb(0xEE, 0x10, 0x18, 0x28)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xF2, 0xF5, 0xFA)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6),
                Child = calendar
            };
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

            var radius = CornerRadius.TopLeft;

            if (_frostClip != null)
            {
                _frostClip.Rect = new Rect(FrostMargin, FrostMargin, w, h);
                _frostClip.RadiusX = radius;
                _frostClip.RadiusY = radius;
            }

            _glassCard.CornerRadius = this.CornerRadius;
            _tintLayer.CornerRadius = this.CornerRadius;

            var frostW = w + FrostMargin * 2;
            var frostH = h + FrostMargin * 2;

            Point origin;
            try
            {
                origin = _frostLayer.TranslatePoint(new Point(0, 0), (UIElement)BackdropVisual);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlassDatePicker] TranslatePoint 失败: {ex.Message}");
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
