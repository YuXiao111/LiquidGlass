using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃数字增减控件。与 LiquidGlassTextBox 一致的三层玻璃外观，
    /// 右侧上下 RepeatButton 支持长按连续增减，也可直接输入数字（回车/失焦提交）。
    /// Value 自动钳制在 Minimum/Maximum 之间并按 DecimalPlaces 四舍五入。
    /// </summary>
    public class LiquidGlassNumericUpDown : Control
    {
        private const double FrostMargin = 12;

        static LiquidGlassNumericUpDown()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(typeof(LiquidGlassNumericUpDown)));
        }

        public LiquidGlassNumericUpDown()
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
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var c = (LiquidGlassNumericUpDown)d;
            c.ApplyBackdrop();
            c.UpdateGlass();
        }

        public static readonly DependencyProperty MinimumProperty =
            DependencyProperty.Register(nameof(Minimum), typeof(double),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(0.0, OnRangeChanged));

        public double Minimum
        {
            get => (double)GetValue(MinimumProperty);
            set => SetValue(MinimumProperty, value);
        }

        public static readonly DependencyProperty MaximumProperty =
            DependencyProperty.Register(nameof(Maximum), typeof(double),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(100.0, OnRangeChanged));

        public double Maximum
        {
            get => (double)GetValue(MaximumProperty);
            set => SetValue(MaximumProperty, value);
        }

        public static readonly DependencyProperty IncrementProperty =
            DependencyProperty.Register(nameof(Increment), typeof(double),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(1.0, null, CoerceIncrement));

        /// <summary>每次增减的步长（始终为正，0 会被修正为 1）。</summary>
        public double Increment
        {
            get => (double)GetValue(IncrementProperty);
            set => SetValue(IncrementProperty, value);
        }

        private static object CoerceIncrement(DependencyObject d, object baseValue)
        {
            var v = (double)baseValue;
            if (double.IsNaN(v) || v == 0)
            {
                return 1.0;
            }
            return Math.Abs(v);
        }

        public static readonly DependencyProperty DecimalPlacesProperty =
            DependencyProperty.Register(nameof(DecimalPlaces), typeof(int),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(0, OnRangeChanged, CoerceDecimalPlaces));

        /// <summary>显示与取整的小数位数（0-15）。</summary>
        public int DecimalPlaces
        {
            get => (int)GetValue(DecimalPlacesProperty);
            set => SetValue(DecimalPlacesProperty, value);
        }

        private static object CoerceDecimalPlaces(DependencyObject d, object baseValue)
            => Math.Max(0, Math.Min(15, (int)baseValue));

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register(nameof(Value), typeof(double),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(0.0,
                    FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                    OnValueChanged, CoerceNumericValue));

        /// <summary>当前数值。</summary>
        public double Value
        {
            get => (double)GetValue(ValueProperty);
            set => SetValue(ValueProperty, value);
        }

        private static object CoerceNumericValue(DependencyObject d, object baseValue)
        {
            var c = (LiquidGlassNumericUpDown)d;
            var v = (double)baseValue;
            if (double.IsNaN(v))
            {
                v = 0;
            }

            var min = c.Minimum;
            var max = c.Maximum;
            if (min > max)
            {
                min = max;
            }
            if (v < min) v = min;
            if (v > max) v = max;

            return Math.Round(v, Math.Max(0, Math.Min(15, c.DecimalPlaces)),
                MidpointRounding.AwayFromZero);
        }

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var c = (LiquidGlassNumericUpDown)d;
            c.SyncTextFromValue();
            c.RaiseEvent(new RoutedPropertyChangedEventArgs<double>(
                (double)e.OldValue, (double)e.NewValue, ValueChangedEvent));
        }

        private static void OnRangeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var c = (LiquidGlassNumericUpDown)d;
            c.CoerceValue(ValueProperty);
            c.SyncTextFromValue();
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(new CornerRadius(12)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(1.5, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var c = (LiquidGlassNumericUpDown)d;
            if (c._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassNumericUpDown),
                new FrameworkPropertyMetadata(18.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        #endregion

        #region ValueChanged 路由事件

        public static readonly RoutedEvent ValueChangedEvent =
            EventManager.RegisterRoutedEvent(nameof(ValueChanged), RoutingStrategy.Bubble,
                typeof(RoutedPropertyChangedEventHandler<double>),
                typeof(LiquidGlassNumericUpDown));

        public event RoutedPropertyChangedEventHandler<double> ValueChanged
        {
            add => AddHandler(ValueChangedEvent, value);
            remove => RemoveHandler(ValueChangedEvent, value);
        }

        #endregion

        private TextBox? _textBox;
        private RepeatButton? _upButton;
        private RepeatButton? _downButton;
        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;
        private bool _isSyncing;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _textBox = GetTemplateChild("PART_TextBox") as TextBox;
            _upButton = GetTemplateChild("PART_UpButton") as RepeatButton;
            _downButton = GetTemplateChild("PART_DownButton") as RepeatButton;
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
                _frostLayer.Effect = new BlurEffect { Radius = FrostRadius };
            }

            if (_glassCard != null)
            {
                _glassBackdrop = CreateBackdropBrush();
                _glassCard.Background = _glassBackdrop;
                _effect = new GlassyEffect { RefractiveIndex = 1.5f };
                _glassCard.Effect = _effect;
            }

            if (_upButton != null)
            {
                _upButton.Click += (_, _) => StepUp();
            }
            if (_downButton != null)
            {
                _downButton.Click += (_, _) => StepDown();
            }
            if (_textBox != null)
            {
                _textBox.LostFocus += (_, _) => CommitText();
                _textBox.KeyDown += OnTextBoxKeyDown;
            }

            ApplyBackdrop();
            SyncTextFromValue();
            UpdateGlass();
        }

        #region 数值交互

        /// <summary>增加一个步长。</summary>
        public void StepUp() => SetCurrentValue(ValueProperty, Value + Increment);

        /// <summary>减少一个步长。</summary>
        public void StepDown() => SetCurrentValue(ValueProperty, Value - Increment);

        private void OnTextBoxKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Enter:
                    CommitText();
                    _textBox?.SelectAll();
                    e.Handled = true;
                    break;
                case Key.Escape:
                    SyncTextFromValue();
                    e.Handled = true;
                    break;
                case Key.Up:
                    StepUp();
                    e.Handled = true;
                    break;
                case Key.Down:
                    StepDown();
                    e.Handled = true;
                    break;
                case Key.PageUp:
                    SetCurrentValue(ValueProperty, Value + Increment * 10);
                    e.Handled = true;
                    break;
                case Key.PageDown:
                    SetCurrentValue(ValueProperty, Value - Increment * 10);
                    e.Handled = true;
                    break;
            }
        }

        /// <summary>解析输入框文字并提交；解析失败则回退为当前 Value。</summary>
        private void CommitText()
        {
            if (_textBox == null)
            {
                return;
            }

            if (double.TryParse(_textBox.Text,
                    NumberStyles.Float | NumberStyles.AllowThousands,
                    CultureInfo.CurrentCulture, out var parsed))
            {
                SetCurrentValue(ValueProperty, parsed);
            }
            SyncTextFromValue();
        }

        private void SyncTextFromValue()
        {
            if (_textBox == null || _isSyncing)
            {
                return;
            }

            _isSyncing = true;
            _textBox.Text = Value.ToString("F" + DecimalPlaces, CultureInfo.CurrentCulture);
            _isSyncing = false;
        }

        #endregion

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
                Debug.WriteLine($"[LiquidGlassNumericUpDown] TranslatePoint 失败: {ex.Message}");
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
