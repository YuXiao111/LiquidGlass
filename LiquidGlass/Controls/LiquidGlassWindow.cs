using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 圆角窗体（无液态玻璃效果）。带自定义标题栏（可拖动、双击最大化、
    /// 最小化/最大化/关闭按钮）、圆角、可拖拽边缘缩放与可配置边框/标题栏颜色。
    /// </summary>
    public class LiquidGlassWindow : Window
    {
        private const int WM_SETCURSOR = 0x0020;
        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDOWN = 0x00A1;
        private const int WM_SYSCOMMAND = 0x0112;

        private const int HTCLIENT = 1;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        // SC_SIZE + WMSZ_* 进入系统标准的缩放消息循环
        private const int SC_SIZE = 0xF000;
        private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public WIN32POINT ptReserved;
            public WIN32POINT ptMaxSize;
            public WIN32POINT ptMaxPosition;
            public WIN32POINT ptMinTrackSize;
            public WIN32POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public WIN32RECT rcMonitor;
            public WIN32RECT rcWork;
            public uint dwFlags;
        }

        private HwndSource? _hwndSource;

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

        /// <summary>四边/四角的拖拽缩放热区宽度（DIP）。设为 0 可关闭缩放。</summary>
        public static readonly DependencyProperty ResizeBorderThicknessProperty =
            DependencyProperty.Register(nameof(ResizeBorderThickness), typeof(Thickness),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(new Thickness(6)));

        public Thickness ResizeBorderThickness
        {
            get => (Thickness)GetValue(ResizeBorderThicknessProperty);
            set => SetValue(ResizeBorderThicknessProperty, value);
        }

        /// <summary>最大化时是否限制到显示器工作区（不遮挡任务栏）。</summary>
        public static readonly DependencyProperty MaximizeToWorkAreaProperty =
            DependencyProperty.Register(nameof(MaximizeToWorkArea), typeof(bool),
                typeof(LiquidGlassWindow),
                new FrameworkPropertyMetadata(true));

        public bool MaximizeToWorkArea
        {
            get => (bool)GetValue(MaximizeToWorkAreaProperty);
            set => SetValue(MaximizeToWorkAreaProperty, value);
        }

        #endregion

        private Grid? _root;
        private RectangleGeometry? _rootClip;
        private Border? _titleBar;
        private Border? _windowBorder;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwndSource = PresentationSource.FromVisual(this) as HwndSource;
            _hwndSource?.AddHook(WndProcHook);

            // XAML 里直接写 WindowState="Maximized" 时，最大化可能发生在挂钩子之前，
            // 重新触发一次，让系统按工作区重新计算最大化尺寸
            if (WindowState == WindowState.Maximized && MaximizeToWorkArea)
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (WindowState == WindowState.Maximized)
                    {
                        WindowState = WindowState.Normal;
                        WindowState = WindowState.Maximized;
                    }
                }), System.Windows.Threading.DispatcherPriority.Loaded);
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _hwndSource?.RemoveHook(WndProcHook);
            _hwndSource = null;
            base.OnClosed(e);
        }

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

        #region 边缘拖拽缩放

        /// <summary>最大化、最小化或 NoResize / CanMinimize 时不允许缩放。</summary>
        private bool CanResize =>
            WindowState == WindowState.Normal &&
            ResizeMode is System.Windows.ResizeMode.CanResize or System.Windows.ResizeMode.CanResizeWithGrip;

        private IntPtr WndProcHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_GETMINMAXINFO:
                    if (MaximizeToWorkArea)
                    {
                        ApplyWorkAreaToMaximize(hwnd, lParam);
                    }
                    // 不拦截消息：WPF 仍需写入 MinWidth/MaxWidth 对应的 track size
                    break;

                case WM_NCHITTEST:
                    // 把边缘/四角报告成系统非客户区，系统据此给出缩放光标和拖动行为
                    int hit = HitTestResizeBorder(lParam);
                    if (hit != HTCLIENT)
                    {
                        handled = true;
                        return new IntPtr(hit);
                    }
                    break;

                case WM_NCLBUTTONDOWN:
                    int ncHit = unchecked((int)wParam.ToInt64()) & 0xFFFF;
                    if (ncHit >= HTLEFT && ncHit <= HTBOTTOMRIGHT && CanResize)
                    {
                        // 命中码 10~17 恰好对应 WMSZ_LEFT~WMSZ_BOTTOMRIGHT(1~8)
                        SendMessage(hwnd, WM_SYSCOMMAND, new IntPtr(SC_SIZE + ncHit - 9), IntPtr.Zero);
                        handled = true;
                    }
                    break;

                case WM_SETCURSOR:
                    if (wParam == hwnd)
                    {
                        int cursorHit = unchecked((int)lParam.ToInt64()) & 0xFFFF;
                        Cursor? cursor = GetResizeCursor(cursorHit);
                        if (cursor != null)
                        {
                            Mouse.SetCursor(cursor);
                            handled = true;
                            return new IntPtr(1);
                        }
                    }
                    break;
            }

            return IntPtr.Zero;
        }

        private int HitTestResizeBorder(IntPtr lParam)
        {
            var border = ResizeBorderThickness;
            if (!CanResize ||
                (border.Left <= 0 && border.Top <= 0 && border.Right <= 0 && border.Bottom <= 0))
            {
                return HTCLIENT;
            }

            // WM_NCHITTEST 的 lParam 是屏幕坐标（低字 X、高字 Y，可能为负）
            long packed = lParam.ToInt64();
            int screenX = unchecked((short)(packed & 0xFFFF));
            int screenY = unchecked((short)((packed >> 16) & 0xFFFF));

            Point point;
            try
            {
                point = PointFromScreen(new Point(screenX, screenY));
            }
            catch (InvalidOperationException)
            {
                return HTCLIENT;
            }

            double width = ActualWidth;
            double height = ActualHeight;
            if (width <= 0 || height <= 0)
            {
                return HTCLIENT;
            }

            // 标题栏右上角是窗口按钮，避免缩放热区吞掉按钮点击
            double captionHeight = _titleBar?.ActualHeight ?? 42;
            if (point.Y < captionHeight && point.X > width - 110)
            {
                return HTCLIENT;
            }

            bool left = point.X >= 0 && point.X <= border.Left;
            bool right = point.X <= width && point.X >= width - border.Right;
            bool top = point.Y >= 0 && point.Y <= border.Top;
            bool bottom = point.Y <= height && point.Y >= height - border.Bottom;

            if (top && left) return HTTOPLEFT;
            if (top && right) return HTTOPRIGHT;
            if (bottom && left) return HTBOTTOMLEFT;
            if (bottom && right) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            if (bottom) return HTBOTTOM;
            return HTCLIENT;
        }

        private static Cursor? GetResizeCursor(int hit) => hit switch
        {
            HTLEFT or HTRIGHT => Cursors.SizeWE,
            HTTOP or HTBOTTOM => Cursors.SizeNS,
            HTTOPLEFT or HTBOTTOMRIGHT => Cursors.SizeNWSE,
            HTTOPRIGHT or HTBOTTOMLEFT => Cursors.SizeNESW,
            _ => null
        };

        #endregion

        #region 最大化不遮挡任务栏

        /// <summary>
        /// WindowStyle=None 时系统默认按整块显示器（rcMonitor）最大化，会盖住任务栏。
        /// 把 MINMAXINFO 的 ptMaxSize / ptMaxPosition 改成窗口所在显示器的工作区（rcWork），
        /// 系统即按工作区最大化。这里全是物理像素，天然适配 DPI 缩放与多显示器。
        /// </summary>
        private static void ApplyWorkAreaToMaximize(IntPtr hwnd, IntPtr lParam)
        {
            if (lParam == IntPtr.Zero)
            {
                return;
            }

            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (monitor == IntPtr.Zero)
            {
                return;
            }

            var monitorInfo = new MONITORINFO
            {
                cbSize = Marshal.SizeOf<MONITORINFO>()
            };
            if (!GetMonitorInfo(monitor, ref monitorInfo))
            {
                return;
            }

            var info = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            info.ptMaxSize.X = monitorInfo.rcWork.Right - monitorInfo.rcWork.Left;
            info.ptMaxSize.Y = monitorInfo.rcWork.Bottom - monitorInfo.rcWork.Top;
            info.ptMaxPosition.X = Math.Abs(monitorInfo.rcWork.Left - monitorInfo.rcMonitor.Left);
            info.ptMaxPosition.Y = Math.Abs(monitorInfo.rcWork.Top - monitorInfo.rcMonitor.Top);
            Marshal.StructureToPtr(info, lParam, false);
        }

        #endregion
    }
}
