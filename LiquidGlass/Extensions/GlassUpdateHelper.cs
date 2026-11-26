using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiquidGlass.Extensions
{
    /// <summary>
    /// 玻璃控件自动更新辅助类。
    /// ScrollViewer 滚动不会触发 IsVisibleChanged / OnRenderSizeChanged，
    /// 导致初始视口外的控件滚动进入后 VisualBrush 采样仍为空（玻璃效果丢失）。
    /// 本类通过监听父 ScrollViewer 的 ScrollChanged 与 LayoutUpdated，
    /// 在控件进入视口/恢复尺寸后重新触发玻璃采样。
    /// </summary>
    internal static class GlassUpdateHelper
    {
        /// <summary>
        /// 为控件挂接自动更新：滚动或布局恢复时延迟调用 update。
        /// </summary>
        /// <param name="element">玻璃控件</param>
        /// <param name="update">更新玻璃采样的委托</param>
        public static void HookAutoUpdate(FrameworkElement element, Action update)
        {
            // 1) 监听父 ScrollViewer 滚动（覆盖"滚动后才显示"的场景）
            element.Loaded += (_, _) =>
            {
                var scroll = FindParentScrollViewer(element);
                if (scroll == null)
                {
                    return;
                }

                var scrollPending = false;
                scroll.ScrollChanged += (_, _) =>
                {
                    if (scrollPending)
                    {
                        return;
                    }
                    scrollPending = true;
                    element.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        scrollPending = false;
                        update();
                    }), DispatcherPriority.Background);
                };
            };

            // 2) 布局更新兜底：尺寸从 0 变为有效时完成一次采样后自动退订
            var layoutPending = false;
            EventHandler? layoutHandler = null;
            layoutHandler = (_, _) =>
            {
                if (layoutPending || element.ActualWidth <= 0 || element.ActualHeight <= 0)
                {
                    return;
                }
                layoutPending = true;
                element.Dispatcher.BeginInvoke(new Action(() =>
                {
                    layoutPending = false;
                    update();
                    // 已获得有效尺寸并完成采样，退订避免持续开销
                    element.LayoutUpdated -= layoutHandler;
                }), DispatcherPriority.Background);
            };
            element.LayoutUpdated += layoutHandler;
        }

        private static ScrollViewer? FindParentScrollViewer(DependencyObject element)
        {
            DependencyObject? current = element;
            while (current != null)
            {
                if (current is ScrollViewer scroll)
                {
                    return scroll;
                }
                current = VisualTreeHelper.GetParent(current)
                          ?? LogicalTreeHelper.GetParent(current);
            }
            return null;
        }
    }
}
