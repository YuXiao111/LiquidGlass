using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 圆角窗体（无液态玻璃效果）。带自定义标题栏（可拖动、双击最大化、
    /// 最小化/最大化/关闭按钮）、圆角与可配置边框/标题栏颜色。
    /// </summary>
    public class LiquidGlassWindow : Window
    {
        static LiquidGlassWindow()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(typeof(LiquidGlassWindow)));
        }

        public LiquidGlassWindow()
        {
            // 这些属性必须在构造阶段确定，放在样式 Setter 中可能不生效
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
        }

        #region 依赖属性

        /// <summary>窗体圆角半径。</summary>
        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new CornerRadius(18), OnCornerRadiusChanged));

        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        private static void OnCornerRadiusChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LiquidGlassWindow)d).UpdateCornerRadius();
        }

        /// <summary>窗体边框画刷。</summary>
        public static readonly DependencyProperty WindowBorderBrushProperty =
            DependencyProperty.Register(nameof(WindowBorderBrush), typeof(Brush),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(0x60, 0x5A, 0x6A, 0x9A))));

        public Brush WindowBorderBrush
        {
            get => (Brush)GetValue(WindowBorderBrushProperty);
            set => SetValue(WindowBorderBrushProperty, value);
        }

        public static readonly DependencyProperty WindowBorderThicknessProperty =
            DependencyProperty.Register(nameof(WindowBorderThickness), typeof(Thickness),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new Thickness(1)));

        public Thickness WindowBorderThickness
        {
            get => (Thickness)GetValue(WindowBorderThicknessProperty);
            set => SetValue(WindowBorderThicknessProperty, value);
        }

        /// <summary>标题栏背景画刷。</summary>
        public static readonly DependencyProperty TitleBarBackgroundProperty =
            DependencyProperty.Register(nameof(TitleBarBackground), typeof(Brush),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(0xFF, 0x30, 0x3A, 0x5E))));

        public Brush TitleBarBackground
        {
            get => (Brush)GetValue(TitleBarBackgroundProperty);
            set => SetValue(TitleBarBackgroundProperty, value);
        }

        #endregion

        private Grid? _root;
        private RectangleGeometry? _rootClip;
        private Border? _titleBar;
        private Border? _windowBorder;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            _root = GetTemplateChild("RootGrid") as Grid;
            _titleBar = GetTemplateChild("PART_TitleBar") as Border;
            _windowBorder = GetTemplateChild("WindowBorder") as Border;

            // 最外层圆角裁剪，保证四角透明、只显示圆角
            if (_root != null)
            {
                _rootClip = new RectangleGeometry();
                _root.Clip = _rootClip;
            }

            // 标题栏按钮
            HookWindowButton("PART_MinButton", () => WindowState = WindowState.Minimized);
            HookWindowButton("PART_MaxButton", ToggleMaximize);
            HookWindowButton("PART_CloseButton", Close);

            // 标题栏拖动 / 双击最大化
            if (_titleBar != null)
            {
                _titleBar.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.ButtonState != System.Windows.Input.MouseButtonState.Pressed)
                    {
                        return;
                    }

                    if (e.ClickCount == 2)
                    {
                        ToggleMaximize();
                    }
                    else
                    {
                        DragMove();
                    }
                };
            }

            UpdateCornerRadius();
        }

        private void HookWindowButton(string name, Action action)
        {
            if (GetTemplateChild(name) is Button button)
            {
                button.Click += (_, _) => action();
            }
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdateCornerRadius();
        }

        /// <summary>更新最外层圆角裁剪与各元素圆角，使其保持一致。</summary>
        private void UpdateCornerRadius()
        {
            var radius = CornerRadius.TopLeft;

            if (_rootClip != null && _root != null)
            {
                _rootClip.Rect = new Rect(0, 0, _root.ActualWidth, _root.ActualHeight);
                _rootClip.RadiusX = radius;
                _rootClip.RadiusY = radius;
            }

            if (_titleBar != null)
            {
                _titleBar.CornerRadius = new CornerRadius(radius, radius, 0, 0);
            }

            if (_windowBorder != null)
            {
                _windowBorder.CornerRadius = CornerRadius;
            }
        }
    }
}
