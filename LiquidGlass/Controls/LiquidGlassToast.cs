using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃通知条（Toast）。放在窗口最外层 Grid 中作为浮层使用，
    /// 通过 IsOpen 或 Show()/Hide() 控制显示，Duration 秒后自动隐藏。
    /// 尺寸自适应，玻璃采样与 shader 参数随尺寸实时更新。
    /// </summary>
    public class LiquidGlassToast : ContentControl
    {
        private const double FrostMargin = 10;
        private static readonly TimeSpan FadeInDuration = TimeSpan.FromSeconds(0.28);
        private static readonly TimeSpan FadeOutDuration = TimeSpan.FromSeconds(0.20);

        static LiquidGlassToast()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(typeof(LiquidGlassToast)));
        }

        public LiquidGlassToast()
        {
            // 默认不占位：隐藏时不参与布局
            Visibility = Visibility.Collapsed;

            _autoHideTimer = new DispatcherTimer();
            _autoHideTimer.Tick += (_, _) =>
            {
                _autoHideTimer.Stop();
                IsOpen = false;
            };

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
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var toast = (LiquidGlassToast)d;
            toast.ApplyBackdrop();
            toast.UpdateGlass();
        }

        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(string.Empty));

        /// <summary>通知文字（未设置 Content 时显示）。</summary>
        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register(nameof(IsOpen), typeof(bool),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(false, OnIsOpenChanged));

        /// <summary>是否显示通知。</summary>
        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var toast = (LiquidGlassToast)d;
            var open = (bool)e.NewValue;
            if (!toast._templateApplied)
            {
                toast.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            toast.ApplyOpenState(open, animate: true);
        }

        public static readonly DependencyProperty DurationProperty =
            DependencyProperty.Register(nameof(Duration), typeof(double),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(3.0, OnDurationChanged));

        /// <summary>自动隐藏时长（秒），设为 0 表示常驻不自动隐藏。</summary>
        public double Duration
        {
            get => (double)GetValue(DurationProperty);
            set => SetValue(DurationProperty, value);
        }

        private static void OnDurationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var toast = (LiquidGlassToast)d;
            if (toast.IsOpen)
            {
                toast.RestartAutoHideTimer();
            }
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(new CornerRadius(14)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(2.0, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var toast = (LiquidGlassToast)d;
            if (toast._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassToast),
                new FrameworkPropertyMetadata(20.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        #endregion

        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private FrameworkElement? _root;
        private TranslateTransform? _slideTransform;
        private Button? _closeButton;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;
        private readonly DispatcherTimer _autoHideTimer;
        private DispatcherTimer? _fadeOutTimer;
        private bool _templateApplied;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;
            _root = GetTemplateChild("ToastRoot") as FrameworkElement;
            _closeButton = GetTemplateChild("PART_CloseButton") as Button;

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

            if (_root != null)
            {
                _slideTransform = new TranslateTransform();
                _root.RenderTransform = _slideTransform;
            }

            if (_closeButton != null)
            {
                _closeButton.Click += (_, _) => Hide();
            }

            _templateApplied = true;
            ApplyInitialState();
            ApplyBackdrop();
            UpdateGlass();
        }

        #region 显示 / 隐藏

        /// <summary>显示通知，可同时更新通知文字。</summary>
        public void Show(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                Message = message;
            }
            Show();
        }

        /// <summary>显示通知并重新开始自动隐藏计时。</summary>
        public void Show() => IsOpen = true;

        /// <summary>立即隐藏通知。</summary>
        public void Hide() => IsOpen = false;

        private void ApplyInitialState()
        {
            if (_root == null || _slideTransform == null)
            {
                return;
            }

            if (IsOpen)
            {
                Visibility = Visibility.Visible;
                _root.Opacity = 1;
                _slideTransform.Y = 0;
                RestartAutoHideTimer();
            }
            else
            {
                Visibility = Visibility.Collapsed;
                _root.Opacity = 0;
                _slideTransform.Y = 20;
            }
        }

        private void ApplyOpenState(bool open, bool animate)
        {
            _autoHideTimer.Stop();
            _fadeOutTimer?.Stop();

            if (_root == null || _slideTransform == null)
            {
                Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            if (open)
            {
                Visibility = Visibility.Visible;
                _root.Visibility = Visibility.Visible;

                if (animate)
                {
                    PlayAnimation(true);
                }
                else
                {
                    _root.Opacity = 1;
                    _slideTransform.Y = 0;
                }

                // 从未显示变为可见后需重新采样背景
                Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
                RestartAutoHideTimer();
            }
            else
            {
                if (animate && Visibility == Visibility.Visible)
                {
                    PlayAnimation(false);
                    _fadeOutTimer = new DispatcherTimer { Interval = FadeOutDuration };
                    _fadeOutTimer.Tick += (_, _) =>
                    {
                        _fadeOutTimer?.Stop();
                        // 期间若重新 Show，则不再隐藏
                        if (!IsOpen)
                        {
                            Visibility = Visibility.Collapsed;
                        }
                    };
                    _fadeOutTimer.Start();
                }
                else
                {
                    Visibility = Visibility.Collapsed;
                }
            }
        }

        /// <summary>
        /// 先把当前动画值固化为基础值，再播新的淡入/淡出 + 上滑动画，
        /// 避免连续 Show/Hide 时因 FillBehavior 造成跳变。
        /// </summary>
        private void PlayAnimation(bool show)
        {
            if (_root == null || _slideTransform == null)
            {
                return;
            }

            var currentOpacity = _root.Opacity;
            var currentY = _slideTransform.Y;

            _root.BeginAnimation(UIElement.OpacityProperty, null);
            _slideTransform.BeginAnimation(TranslateTransform.YProperty, null);
            _root.Opacity = currentOpacity;
            _slideTransform.Y = currentY;

            var duration = show ? FadeInDuration : FadeOutDuration;
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            _root.BeginAnimation(UIElement.OpacityProperty,
                new DoubleAnimation(show ? 1 : 0, duration) { EasingFunction = ease });
            _slideTransform.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(show ? 0 : 20, duration) { EasingFunction = ease });
        }

        private void RestartAutoHideTimer()
        {
            _autoHideTimer.Stop();
            if (Duration <= 0)
            {
                return;
            }
            _autoHideTimer.Interval = TimeSpan.FromSeconds(Duration);
            _autoHideTimer.Start();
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
                Debug.WriteLine($"[LiquidGlassToast] TranslatePoint 失败: {ex.Message}");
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
