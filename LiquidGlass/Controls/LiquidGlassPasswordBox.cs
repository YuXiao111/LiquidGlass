using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃密码框。右侧带小眼睛按钮：点击切换明文/暗文，
    /// 鼠标再次移入眼睛按钮时自动回归暗文（安全保护）。
    /// 通过 BackdropVisual 指定要采样/折射的背景 Visual。
    /// </summary>
    public class LiquidGlassPasswordBox : Control
    {
        private const double FrostMargin = 12;

        static LiquidGlassPasswordBox()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(typeof(LiquidGlassPasswordBox)));
        }

        public LiquidGlassPasswordBox()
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

        #region 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassPasswordBox)d;
            box.ApplyBackdrop();
            box.UpdateGlass();
        }

        /// <summary>密码值（暗文/明文两种输入控件之间自动同步）。</summary>
        public static readonly DependencyProperty PasswordProperty =
            DependencyProperty.Register(nameof(Password), typeof(string),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(string.Empty, OnPasswordChanged));

        public string Password
        {
            get => (string)GetValue(PasswordProperty);
            set => SetValue(PasswordProperty, value);
        }

        private static void OnPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassPasswordBox)d;
            box.SyncPasswordToControls((string)e.NewValue ?? string.Empty);
            box.UpdateWatermark();
        }

        public static readonly DependencyProperty WatermarkProperty =
            DependencyProperty.Register(nameof(Watermark), typeof(string),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(string.Empty));

        public string Watermark
        {
            get => (string)GetValue(WatermarkProperty);
            set => SetValue(WatermarkProperty, value);
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(new CornerRadius(12)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(1.5, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassPasswordBox)d;
            if (box._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(18.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        /// <summary>是否显示明文（由眼睛按钮切换）。</summary>
        public static readonly DependencyProperty IsPasswordVisibleProperty =
            DependencyProperty.Register(nameof(IsPasswordVisible), typeof(bool),
                typeof(LiquidGlassPasswordBox),
                new FrameworkPropertyMetadata(false, OnIsPasswordVisibleChanged));

        public bool IsPasswordVisible
        {
            get => (bool)GetValue(IsPasswordVisibleProperty);
            set => SetValue(IsPasswordVisibleProperty, value);
        }

        private static void OnIsPasswordVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (LiquidGlassPasswordBox)d;
            box.SyncOnVisibilityToggle((bool)e.NewValue);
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
        private PasswordBox? _passwordBox;
        private TextBox? _textBox;
        private Button? _eyeButton;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;
            _watermarkLayer = GetTemplateChild("WatermarkLayer") as Border;
            _passwordBox = GetTemplateChild("PART_PasswordBox") as PasswordBox;
            _textBox = GetTemplateChild("PART_TextBox") as TextBox;
            _eyeButton = GetTemplateChild("PART_EyeButton") as Button;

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

            // 事件订阅：密码同步 + 眼睛交互
            if (_passwordBox != null)
            {
                _passwordBox.PasswordChanged += OnPasswordBoxChanged;
            }

            if (_textBox != null)
            {
                _textBox.TextChanged += OnTextBoxChanged;
            }

            if (_eyeButton != null)
            {
                _eyeButton.Click += OnEyeButtonClick;
                // 鼠标再次移入眼睛按钮时自动回归暗文
                _eyeButton.MouseEnter += OnEyeButtonMouseEnter;
            }

            SyncPasswordToControls(Password);
            UpdateVisibility();
            UpdateWatermark();
            ApplyBackdrop();
            UpdateGlass();
        }

        private void OnPasswordBoxChanged(object? sender, EventArgs e)
        {
            if (_passwordBox != null && Password != _passwordBox.Password)
            {
                SetCurrentValue(PasswordProperty, _passwordBox.Password);
            }
            UpdateWatermark();
        }

        private void OnTextBoxChanged(object sender, TextChangedEventArgs e)
        {
            if (_textBox != null && Password != _textBox.Text)
            {
                SetCurrentValue(PasswordProperty, _textBox.Text);
            }
            UpdateWatermark();
        }

        private void OnEyeButtonClick(object sender, RoutedEventArgs e)
        {
            // 切换明文/暗文（同步在 IsPasswordVisible 变化回调中完成）
            IsPasswordVisible = !IsPasswordVisible;

            if (IsPasswordVisible)
            {
                _textBox?.Focus();
            }
            else
            {
                _passwordBox?.Focus();
            }
        }

        private void OnEyeButtonMouseEnter(object sender, MouseEventArgs e)
        {
            // 点击显示后，鼠标移出再移入眼睛按钮时自动回归暗文
            if (IsPasswordVisible)
            {
                IsPasswordVisible = false;
            }
        }

        /// <summary>在明文/暗文切换时同步两者的文本。</summary>
        private void SyncOnVisibilityToggle(bool showPlain)
        {
            if (showPlain)
            {
                if (_passwordBox != null && _textBox != null)
                {
                    _textBox.Text = _passwordBox.Password;
                }
            }
            else
            {
                if (_passwordBox != null && _textBox != null)
                {
                    _passwordBox.Password = _textBox.Text;
                }
            }

            UpdateVisibility();
            UpdateWatermark();
        }

        private void SyncPasswordToControls(string pwd)
        {
            if (_passwordBox != null && _passwordBox.Password != pwd)
            {
                _passwordBox.Password = pwd;
            }

            if (_textBox != null && _textBox.Text != pwd)
            {
                _textBox.Text = pwd;
            }
        }

        private void UpdateVisibility()
        {
            if (_passwordBox == null || _textBox == null)
            {
                return;
            }

            _passwordBox.Visibility = IsPasswordVisible ? Visibility.Collapsed : Visibility.Visible;
            _textBox.Visibility = IsPasswordVisible ? Visibility.Visible : Visibility.Collapsed;
        }

        private void UpdateWatermark()
        {
            if (_watermarkLayer != null)
            {
                _watermarkLayer.Visibility = string.IsNullOrEmpty(Password)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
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
                Debug.WriteLine($"[LiquidGlassPasswordBox] TranslatePoint 失败: {ex.Message}");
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
