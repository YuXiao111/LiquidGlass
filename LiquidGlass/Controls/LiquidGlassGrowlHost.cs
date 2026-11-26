using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiquidGlass.Controls
{
    /// <summary>
    /// 液体玻璃 Growl 通知宿主。放在窗口最外层布局的顶部，
    /// 每次 Show 都把新通知插入到索引 0（最上方），已有通知依次被挤下；
    /// 每条通知 3 秒（Duration）后自动淡出移除，下方通知平滑回弹。
    /// </summary>
    public class LiquidGlassGrowlHost : ItemsControl
    {
        static LiquidGlassGrowlHost()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LiquidGlassGrowlHost),
                new FrameworkPropertyMetadata(typeof(LiquidGlassGrowlHost)));
        }

        #region 依赖属性

        public static readonly DependencyProperty BackdropVisualProperty =
            DependencyProperty.Register(nameof(BackdropVisual), typeof(Visual),
                typeof(LiquidGlassGrowlHost),
                new FrameworkPropertyMetadata(null, OnBackdropVisualChanged));

        /// <summary>玻璃要采样/折射的背景 Visual，会传给每条新建的通知。</summary>
        public Visual BackdropVisual
        {
            get => (Visual)GetValue(BackdropVisualProperty);
            set => SetValue(BackdropVisualProperty, value);
        }

        private static void OnBackdropVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var host = (LiquidGlassGrowlHost)d;
            foreach (var item in host.Items.OfType<LiquidGlassGrowlItem>())
            {
                item.BackdropVisual = host.BackdropVisual;
            }
        }

        public static readonly DependencyProperty DurationProperty =
            DependencyProperty.Register(nameof(Duration), typeof(double),
                typeof(LiquidGlassGrowlHost),
                new FrameworkPropertyMetadata(3.0));

        /// <summary>每条通知的自动消失时长（秒），0 表示不自动消失。</summary>
        public double Duration
        {
            get => (double)GetValue(DurationProperty);
            set => SetValue(DurationProperty, value);
        }

        public static readonly DependencyProperty MaxItemsProperty =
            DependencyProperty.Register(nameof(MaxItems), typeof(int),
                typeof(LiquidGlassGrowlHost),
                new FrameworkPropertyMetadata(0));

        /// <summary>同时显示的最大条数，0 表示不限制；超出时移除最下方通知。</summary>
        public int MaxItems
        {
            get => (int)GetValue(MaxItemsProperty);
            set => SetValue(MaxItemsProperty, value);
        }

        #endregion

        /// <summary>在顶部插入一条通知，返回该项以便进一步定制。</summary>
        public LiquidGlassGrowlItem Show(string message) => Show(message, Duration);

        /// <summary>在顶部插入一条通知，并单独指定自动消失时长（秒）。</summary>
        public LiquidGlassGrowlItem Show(string message, double duration)
        {
            var item = new LiquidGlassGrowlItem
            {
                Message = message,
                BackdropVisual = BackdropVisual,
                Duration = duration
            };
            item.DismissRequested += OnItemDismissRequested;

            // 索引 0 即 ItemsPanel（垂直 StackPanel）的最上方，旧通知依次下移
            Items.Insert(0, item);
            EnforceMaxItems();

            // 等布局完成、模板应用后再播放入场动画，高度从 0 展开
            Dispatcher.BeginInvoke(new Action(item.AnimateEnter), DispatcherPriority.Loaded);
            return item;
        }

        /// <summary>移除全部通知。</summary>
        public void Clear()
        {
            foreach (var item in Items.OfType<LiquidGlassGrowlItem>().ToList())
            {
                RemoveItem(item);
            }
        }

        private void OnItemDismissRequested(object? sender, EventArgs e)
        {
            if (sender is not LiquidGlassGrowlItem item)
            {
                return;
            }

            item.AnimateExit(() => RemoveItem(item));
        }

        private void RemoveItem(LiquidGlassGrowlItem item)
        {
            item.DismissRequested -= OnItemDismissRequested;
            if (Items.Contains(item))
            {
                Items.Remove(item);
            }
        }

        private void EnforceMaxItems()
        {
            if (MaxItems <= 0)
            {
                return;
            }

            while (Items.Count > MaxItems)
            {
                if (Items[Items.Count - 1] is not LiquidGlassGrowlItem oldest)
                {
                    break;
                }
                RemoveItem(oldest);
            }
        }
    }
}
