using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃富文本框。通过 BackdropVisual 指定要采样/折射的背景 Visual，
    /// 内容使用标准 FlowDocument（Document 属性），支持水印提示文字。
    /// 尺寸自适应，采样区域与 shader 参数随尺寸实时更新。
    /// 所有模板中的 Freezable（Brush/Effect/Clip）在 OnApplyTemplate 中用代码实例替换，避免只读异常。
    /// </summary>
    public class LiquidGlassRichTextBox : RichTextBox
    {
        private const double FrostMargin = 12;

        static LiquidGlassRichTextBox()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassRichTextBox),
                new FrameworkPropertyMetadata(typeof(LiquidGlassRichTextBox)));
        }

        public LiquidGlassRichTextBox()
        {
            Loaded += (_, _) => Dispatcher.BeginInvoke(
                new Action(UpdateGlass), DispatcherPriority.Background);

            IsVisibleChanged += (_, e) =>
            {
                if (e.NewValue is bool visible && visible)
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        UpdateWatermark();
                        UpdateGlass();
                    }), DispatcherPriority.Background);
            };
            GlassUpdateHelper.HookAutoUpdate(this, UpdateGlass);
        }

        #region 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassRichTextBox),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassRichTextBox)d;
            box.ApplyBackdrop();
            box.UpdateGlass();
        }

        public static readonly DependencyProperty WatermarkProperty =
            DependencyProperty.Register(nameof(Watermark), typeof(string),
                typeof(LiquidGlassRichTextBox),
                new FrameworkPropertyMetadata(string.Empty, OnWatermarkChanged));

        /// <summary>水印提示文字（文档内容为空时显示）。</summary>
        public string Watermark
        {
            get => (string)GetValue(WatermarkProperty);
            set => SetValue(WatermarkProperty, value);
        }

        private static void OnWatermarkChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((LiquidGlassRichTextBox)d).UpdateWatermark();

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassRichTextBox),
                new FrameworkPropertyMetadata(new CornerRadius(12)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassRichTextBox),
                new FrameworkPropertyMetadata(1.5, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassRichTextBox)d;
            if (box._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassRichTextBox),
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
        private Border? _watermarkLayer;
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
            _watermarkLayer = GetTemplateChild("WatermarkLayer") as Border;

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

            UpdateWatermark();
            ApplyBackdrop();
            UpdateGlass();
        }

        protected override void OnTextChanged(TextChangedEventArgs e)
        {
            base.OnTextChanged(e);
            UpdateWatermark();
        }

        private void UpdateWatermark()
        {
            if (_watermarkLayer == null)
            {
                return;
            }

            _watermarkLayer.Visibility = IsDocumentEmpty()
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        /// <summary>文档无任何文字内容时视为空（空段落仅含换行符也判为空）。</summary>
        private bool IsDocumentEmpty()
        {
            if (Document == null)
            {
                return true;
            }

            var text = new TextRange(Document.ContentStart, Document.ContentEnd).Text;
            return string.IsNullOrWhiteSpace(text);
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
                Debug.WriteLine($"[LiquidGlassRichTextBox] TranslatePoint 失败: {ex.Message}");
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
