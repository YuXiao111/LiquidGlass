using LiquidGlass.Extensions;
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃模态对话框。放在窗口最外层 Grid 中，带半透明遮罩与居中玻璃面板，
    /// 支持标题、消息/自定义内容、确定/取消按钮与异步结果等待。
    /// 显示时玻璃采样与 shader 参数按面板实际尺寸自适应。
    /// </summary>
    public class LiquidGlassDialog : ContentControl
    {
        private const double FrostMargin = 24;
        private static readonly TimeSpan EnterDuration = TimeSpan.FromSeconds(0.28);
        private static readonly TimeSpan ExitDuration = TimeSpan.FromSeconds(0.20);

        static LiquidGlassDialog()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(typeof(LiquidGlassDialog)));
        }

        public LiquidGlassDialog()
        {
            Visibility = Visibility.Collapsed;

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
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var dialog = (LiquidGlassDialog)d;
            dialog.ApplyBackdrop();
            dialog.UpdateGlass();
        }

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata("提示"));

        /// <summary>对话框标题。</summary>
        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public static readonly DependencyProperty MessageProperty =
            DependencyProperty.Register(nameof(Message), typeof(string),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(string.Empty));

        /// <summary>消息文字（未设置 Content 时显示）。</summary>
        public string Message
        {
            get => (string)GetValue(MessageProperty);
            set => SetValue(MessageProperty, value);
        }

        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register(nameof(IsOpen), typeof(bool),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(false, OnIsOpenChanged));

        /// <summary>是否显示对话框。</summary>
        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var dialog = (LiquidGlassDialog)d;
            var open = (bool)e.NewValue;
            if (!dialog._templateApplied)
            {
                dialog.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            dialog.ApplyOpenState(open, animate: true);
        }

        public static readonly DependencyProperty DialogResultProperty =
            DependencyProperty.Register(nameof(DialogResult), typeof(bool?),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(null));

        /// <summary>结果：true=确定，false=取消，null=直接关闭。</summary>
        public bool? DialogResult
        {
            get => (bool?)GetValue(DialogResultProperty);
            set => SetValue(DialogResultProperty, value);
        }

        public static readonly DependencyProperty PrimaryButtonTextProperty =
            DependencyProperty.Register(nameof(PrimaryButtonText), typeof(string),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata("确定"));

        public string PrimaryButtonText
        {
            get => (string)GetValue(PrimaryButtonTextProperty);
            set => SetValue(PrimaryButtonTextProperty, value);
        }

        public static readonly DependencyProperty SecondaryButtonTextProperty =
            DependencyProperty.Register(nameof(SecondaryButtonText), typeof(string),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata("取消"));

        public string SecondaryButtonText
        {
            get => (string)GetValue(SecondaryButtonTextProperty);
            set => SetValue(SecondaryButtonTextProperty, value);
        }

        public static readonly DependencyProperty ShowSecondaryButtonProperty =
            DependencyProperty.Register(nameof(ShowSecondaryButton), typeof(bool),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(true));

        /// <summary>是否显示取消按钮。</summary>
        public bool ShowSecondaryButton
        {
            get => (bool)GetValue(ShowSecondaryButtonProperty);
            set => SetValue(ShowSecondaryButtonProperty, value);
        }

        public static readonly DependencyProperty CloseOnMaskClickProperty =
            DependencyProperty.Register(nameof(CloseOnMaskClick), typeof(bool),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(false));

        /// <summary>点击遮罩是否关闭对话框（结果为 null）。</summary>
        public bool CloseOnMaskClick
        {
            get => (bool)GetValue(CloseOnMaskClickProperty);
            set => SetValue(CloseOnMaskClickProperty, value);
        }

        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(new CornerRadius(16)));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        public static readonly DependencyProperty FrostRadiusProperty =
            DependencyProperty.Register(nameof(FrostRadius), typeof(double),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(14.0, OnFrostRadiusChanged));

        public double FrostRadius
        {
            get => (double)GetValue(FrostRadiusProperty);
            set => SetValue(FrostRadiusProperty, value);
        }

        private static void OnFrostRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var dialog = (LiquidGlassDialog)d;
            if (dialog._frostLayer?.Effect is BlurEffect blur)
            {
                blur.Radius = (double)e.NewValue;
            }
        }

        public static readonly DependencyProperty BezelWidthProperty =
            DependencyProperty.Register(nameof(BezelWidth), typeof(float),
                typeof(LiquidGlassDialog),
                new FrameworkPropertyMetadata(24.0f));

        public float BezelWidth
        {
            get => (float)GetValue(BezelWidthProperty);
            set => SetValue(BezelWidthProperty, value);
        }

        #endregion

        private FrameworkElement? _mask;
        private FrameworkElement? _panel;
        private ScaleTransform? _panelScale;
        private Button? _primaryButton;
        private Button? _secondaryButton;
        private Button? _closeButton;
        private Border? _frostLayer;
        private Border? _glassCard;
        private Border? _tintLayer;
        private VisualBrush? _frostBackdrop;
        private VisualBrush? _glassBackdrop;
        private GlassyEffect? _effect;
        private RectangleGeometry? _frostClip;
        private DispatcherTimer? _fadeOutTimer;
        private TaskCompletionSource<bool?>? _resultSource;
        private bool _templateApplied;

        /// <summary>对话框关闭后触发（可通过 DialogResult 读取结果）。</summary>
        public event EventHandler? Closed;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _mask = GetTemplateChild("MaskLayer") as FrameworkElement;
            _panel = GetTemplateChild("DialogPanel") as FrameworkElement;
            _panelScale = GetTemplateChild("PanelScale") as ScaleTransform;
            _primaryButton = GetTemplateChild("PART_PrimaryButton") as Button;
            _secondaryButton = GetTemplateChild("PART_SecondaryButton") as Button;
            _closeButton = GetTemplateChild("PART_CloseButton") as Button;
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
                // 用代码创建未冻结的 BlurEffect 替换模板实例，确保 FrostRadius 生效
                _frostLayer.Effect = new BlurEffect { Radius = FrostRadius };
            }

            if (_glassCard != null)
            {
                _glassBackdrop = CreateBackdropBrush();
                _glassCard.Background = _glassBackdrop;
                _effect = new GlassyEffect { RefractiveIndex = 1.5f };
                _glassCard.Effect = _effect;
            }

            if (_primaryButton != null)
            {
                _primaryButton.Click += (_, _) => Complete(true);
            }
            if (_secondaryButton != null)
            {
                _secondaryButton.Click += (_, _) => Complete(false);
            }
            if (_closeButton != null)
            {
                _closeButton.Click += (_, _) => Complete(null);
            }
            if (_mask != null)
            {
                _mask.MouseLeftButtonDown += (_, _) =>
                {
                    if (CloseOnMaskClick)
                    {
                        Complete(null);
                    }
                };
            }

            _templateApplied = true;
            ApplyInitialState();
            ApplyBackdrop();
            UpdateGlass();
        }

        #region 显示 / 关闭 / 结果

        /// <summary>显示对话框（不改标题与消息）。</summary>
        public void Show() => Show(null, null);

        /// <summary>显示对话框，可同时指定标题与消息。</summary>
        public void Show(string? title, string? message)
        {
            if (!string.IsNullOrEmpty(title))
            {
                Title = title;
            }
            if (!string.IsNullOrEmpty(message))
            {
                Message = message;
            }
            DialogResult = null;
            IsOpen = true;
        }

        /// <summary>关闭对话框（结果为 null）。</summary>
        public void Close() => Complete(null);

        /// <summary>
        /// 显示对话框并异步等待用户操作：true=确定，false=取消，null=直接关闭。
        /// </summary>
        public Task<bool?> ShowAsync() => ShowAsync(null, null);

        /// <summary>显示对话框（可指定标题与消息）并异步等待结果。</summary>
        public Task<bool?> ShowAsync(string? title, string? message)
        {
            // 若上一次等待尚未结束，先了结，避免调用方永久挂起
            _resultSource?.TrySetResult(DialogResult);
            _resultSource = new TaskCompletionSource<bool?>();
            Show(title, message);
            return _resultSource.Task;
        }

        private void Complete(bool? result)
        {
            DialogResult = result;
            IsOpen = false;
        }

        private void OnDialogClosed()
        {
            _resultSource?.TrySetResult(DialogResult);
            _resultSource = null;
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void ApplyInitialState()
        {
            if (IsOpen)
            {
                Visibility = Visibility.Visible;
                if (_mask != null) _mask.Opacity = 1;
                if (_panel != null) _panel.Opacity = 1;
                if (_panelScale != null)
                {
                    _panelScale.ScaleX = 1;
                    _panelScale.ScaleY = 1;
                }
            }
            else
            {
                Visibility = Visibility.Collapsed;
                if (_mask != null) _mask.Opacity = 0;
                if (_panel != null) _panel.Opacity = 0;
                if (_panelScale != null)
                {
                    _panelScale.ScaleX = 0.92;
                    _panelScale.ScaleY = 0.92;
                }
            }
        }

        private void ApplyOpenState(bool open, bool animate)
        {
            _fadeOutTimer?.Stop();

            if (_mask == null || _panel == null || _panelScale == null)
            {
                Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            if (open)
            {
                Visibility = Visibility.Visible;
                _panel.Visibility = Visibility.Visible;

                // 缩放中心设为面板布局中心，实现原地放大
                _panelScale.CenterX = _panel.ActualWidth * 0.5;
                _panelScale.CenterY = _panel.ActualHeight * 0.5;

                if (animate)
                {
                    PlayAnimation(true);
                }
                else
                {
                    _mask.Opacity = 1;
                    _panel.Opacity = 1;
                    _panelScale.ScaleX = 1;
                    _panelScale.ScaleY = 1;
                }

                // 从 Collapsed 变 Visible 后重新采样背景
                Dispatcher.BeginInvoke(new Action(UpdateGlass), DispatcherPriority.Background);
            }
            else
            {
                if (animate && Visibility == Visibility.Visible)
                {
                    PlayAnimation(false);
                    _fadeOutTimer = new DispatcherTimer { Interval = ExitDuration };
                    _fadeOutTimer.Tick += (_, _) =>
                    {
                        _fadeOutTimer?.Stop();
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
                OnDialogClosed();
            }
        }

        /// <summary>
        /// 先把当前动画值固化为基础值再播放，避免连续开合时动画跳变。
        /// </summary>
        private void PlayAnimation(bool show)
        {
            if (_mask == null || _panel == null || _panelScale == null)
            {
                return;
            }

            var maskOpacity = _mask.Opacity;
            var panelOpacity = _panel.Opacity;
            var scale = _panelScale.ScaleX;

            _mask.BeginAnimation(OpacityProperty, null);
            _panel.BeginAnimation(OpacityProperty, null);
            _panelScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            _panelScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _mask.Opacity = maskOpacity;
            _panel.Opacity = panelOpacity;
            _panelScale.ScaleX = scale;
            _panelScale.ScaleY = scale;

            var duration = show ? EnterDuration : ExitDuration;
            var opacityEase = new CubicEase
            {
                EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn
            };
            var scaleEase = new CubicEase
            {
                EasingMode = show ? EasingMode.EaseOut : EasingMode.EaseIn
            };

            _mask.BeginAnimation(OpacityProperty,
                new DoubleAnimation(show ? 1 : 0, duration) { From = maskOpacity, EasingFunction = opacityEase });
            _panel.BeginAnimation(OpacityProperty,
                new DoubleAnimation(show ? 1 : 0, duration) { From = panelOpacity, EasingFunction = opacityEase });
            _panelScale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(show ? 1 : 0.92, duration) { From = scale, EasingFunction = scaleEase });
            _panelScale.BeginAnimation(ScaleTransform.ScaleYProperty,
                new DoubleAnimation(show ? 1 : 0.92, duration) { From = scale, EasingFunction = scaleEase });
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
                BackdropVisual == null || _panel == null)
            {
                return;
            }

            // 用面板的布局尺寸（RenderTransform 缩放不影响 ActualWidth/Height）
            var w = _panel.ActualWidth;
            var h = _panel.ActualHeight;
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
                Debug.WriteLine($"[LiquidGlassDialog] TranslatePoint 失败: {ex.Message}");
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
