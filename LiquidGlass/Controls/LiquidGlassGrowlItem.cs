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
    /// 液体玻璃 Growl 单条通知。由 LiquidGlassGrowlHost 创建并堆叠在窗体顶部，
    /// Duration 秒后自动请求消失，也可点击关闭按钮消失。
    /// 进出场使用 LayoutTransform 高度缩放，使相邻通知平滑地被挤下/回弹。
    /// </summary>
    public class LiquidGlassGrowlItem : ContentControl
    {
        private const double FrostMargin = 10;
        private static readonly TimeSpan EnterDuration = TimeSpan.FromSeconds(0.28);
        private static readonly TimeSpan ExitDuration = TimeSpan.FromSeconds(0.22);

        static LiquidGlassGrowlItem()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(typeof(LiquidGlassGrowlItem)));
        }

        public LiquidGlassGrowlItem()
        {
            _autoHideTimer = new DispatcherTimer();
            _autoHideTimer.Tick += (_, _) =>
            {
                _autoHideTimer.Stop();
                RequestDismiss();
            };

            Loaded += (_, _) =>
            {
                StartAutoHideTimer();
                Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            };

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
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var item = (LiquidGlassGrowlItem)d;
            item.ApplyBackdrop();
            item.UpdateGlass();
        }

        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string),
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(string.Empty));

        /// <summary>通知文字（未设置 Content 时显示）。</summary>
        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public static readonly DependencyProperty DurationProperty =
            DependencyProperty.Register(nameof(Duration), typeof(double),
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(3.0, OnDurationChanged));

        /// <summary>自动消失时长（秒），设为 0 表示常驻不自动消失。</summary>
        public double Duration
        {
            get => (double)GetValue(DurationProperty);
            set => SetValue(DurationProperty, value);
        }

        private static void OnDurationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((LiquidGlassGrowlItem)d).StartAutoHideTimer();

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(new CornerRadius(12)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(2.0, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var item = (LiquidGlassGrowlItem)d;
            if (item._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassGrowlItem),
                new FrameworkPropertyMetadata(18.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        #endregion

        private FrameworkElement? _root;
        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private Button? _closeButton;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;
        private readonly DispatcherTimer _autoHideTimer;
        private bool _dismissRequested;

        /// <summary>请求从宿主中移除（由 LiquidGlassGrowlHost 处理动画与移除）。</summary>
        public event EventHandler? DismissRequested;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _root = GetTemplateChild("GrowlRoot") as FrameworkElement;
            _frostLayer = GetTemplateChild("FrostLayer") as Border;
            _glassCard = GetTemplateChild("GlassCard") as Border;
            _tintLayer = GetTemplateChild("TintLayer") as Border;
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

            if (_closeButton != null)
            {
                _closeButton.Click += (_, _) => RequestDismiss();
            }

            ApplyBackdrop();
            UpdateGlass();
        }

        #region 显示 / 消失

        /// <summary>请求消失（只触发一次，避免计时器与关闭按钮重复移除）。</summary>
        public void RequestDismiss()
        {
            if (_dismissRequested)
            {
                return;
            }
            _dismissRequested = true;
            _autoHideTimer.Stop();
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }

        private void StartAutoHideTimer()
        {
            _autoHideTimer.Stop();
            if (Duration <= 0 || _dismissRequested || !IsLoaded)
            {
                return;
            }
            _autoHideTimer.Interval = TimeSpan.FromSeconds(Duration);
            _autoHideTimer.Start();
        }

        /// <summary>入场：布局高度 0→自然高度，旧通知被平滑挤下。</summary>
        public void AnimateEnter()
        {
            var scale = LayoutTransform as ScaleTransform ?? new ScaleTransform(1, 1);
            LayoutTransform = scale;

            // 固化当前值，避免连续插入时动画跳变
            var currentScale = scale.ScaleY;
            var currentOpacity = Opacity;
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            BeginAnimation(OpacityProperty, null);
            scale.ScaleY = currentScale;
            Opacity = currentOpacity;

            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(1, EnterDuration) { From = 0, EasingFunction = ease });
            BeginAnimation(OpacityProperty,
                new DoubleAnimation(1, EnterDuration) { From = 0, EasingFunction = ease });

            // Timeline.Completed 在 BeginAnimation 的克隆上不触发，故用定时器在动画结束后重新采样
            var timer = new DispatcherTimer { Interval = EnterDuration };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                UpdateGlass();
            };
            timer.Start();
        }

        /// <summary>出场：高度与透明度收缩为 0，完成后回调由宿主移除。</summary>
        public void AnimateExit(Action completed)
        {
            _autoHideTimer.Stop();

            var scale = LayoutTransform as ScaleTransform ?? new ScaleTransform(1, 1);
            LayoutTransform = scale;

            var currentScale = scale.ScaleY;
            var currentOpacity = Opacity;
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            BeginAnimation(OpacityProperty, null);
            scale.ScaleY = currentScale;
            Opacity = currentOpacity;

            var ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            scale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(0, ExitDuration) { From = currentScale, EasingFunction = ease });
            BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, ExitDuration) { From = currentOpacity, EasingFunction = ease });

            var timer = new DispatcherTimer { Interval = ExitDuration };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                completed();
            };
            timer.Start();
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

            // 用模板根尺寸而非控件尺寸：底部 8px 是通知间距，不属于玻璃卡片，
            // 且 LayoutTransform 缩放动画期间该尺寸保持稳定，shader 参数不会跳变。
            var w = (_root ?? (FrameworkElement)this).ActualWidth;
            var h = (_root ?? (FrameworkElement)this).ActualHeight;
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
                Debug.WriteLine($"[LiquidGlassGrowlItem] TranslatePoint 失败: {ex.Message}");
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
