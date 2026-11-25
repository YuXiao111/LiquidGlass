using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiquidGlass.Demo
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private Border? _btnFrostLayer;
        private Border? _btnGlassCard;
        private VisualBrush? _btnFrostBackdrop;
        private VisualBrush? _btnGlassBackdrop;

        public MainWindow()
        {
            InitializeComponent();
            Tag = ContentRoot;
        }

        /// <summary>
        /// 按钮 Loaded：延迟到布局完成后初始化玻璃参数
        /// </summary>
        private void GlassButton_Loaded(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try
                {
                    if (sender is Button button)
                    {
                        EnsureButtonGlassElements(button);
                        UpdateButtonGlass();
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[LiquidGlass] Loaded 初始化失败: {ex.Message}");
                }
            }), DispatcherPriority.Background);
        }

        /// <summary>
        /// 按钮 Click：重新解析模板元素并更新玻璃参数
        /// </summary>
        private void GlassButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button button)
                {
                    EnsureButtonGlassElements(button);
                    UpdateButtonGlass();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[LiquidGlass] Click 更新失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 从 Button 的 ControlTemplate 中解析玻璃元素。
        /// 每次都重新查找，避免 IsPressed 触发器替换 Effect 后引用失效。
        /// </summary>
        private void EnsureButtonGlassElements(Button button)
        {
            // 关键修复：Template 可能为 null（模板尚未应用），必须判空
            var template = button.Template;
            if (template == null)
            {
                Debug.WriteLine("[LiquidGlass] Button.Template 尚未应用，跳过");
                return;
            }

            _btnFrostLayer = template.FindName("FrostLayer", button) as Border;
            _btnGlassCard = template.FindName("GlassCard", button) as Border;

            _btnFrostBackdrop = _btnFrostLayer?.Background as VisualBrush;

            // 直接为两个 VisualBrush 设置采样源，彻底绕开 Freezable 上的绑定查找
            if (_btnFrostBackdrop != null)
            {
                _btnFrostBackdrop.Visual = ContentRoot;
            }

            _btnGlassBackdrop = _btnGlassCard?.Background as VisualBrush;
            if (_btnGlassBackdrop != null && _btnFrostLayer != null)
            {
                _btnGlassBackdrop.Visual = _btnFrostLayer;
            }
        }

        /// <summary>
        /// 与主界面 UpdateGlass 相同的计算，作用于按钮模板内的玻璃元素
        /// </summary>
        private void UpdateButtonGlass()
        {
            if (_btnGlassCard == null || _btnFrostLayer == null ||
                _btnFrostBackdrop == null || _btnGlassBackdrop == null)
            {
                Debug.WriteLine("[LiquidGlass] 玻璃元素未就绪:");
                Debug.WriteLine($"  FrostLayer={_btnFrostLayer != null}, GlassCard={_btnGlassCard != null}, " +
                                $"FrostBackdrop={_btnFrostBackdrop != null}, GlassBackdrop={_btnGlassBackdrop != null}");
                return;
            }

            if (_btnGlassCard.ActualWidth <= 0 || _btnGlassCard.ActualHeight <= 0 ||
                ContentRoot.ActualWidth <= 0 || ContentRoot.ActualHeight <= 0)
            {
                return;
            }

            var w = _btnGlassCard.ActualWidth;
            var h = _btnGlassCard.ActualHeight;
            var frostW = _btnFrostLayer.ActualWidth;
            var frostH = _btnFrostLayer.ActualHeight;

            // 关键修复：TranslatePoint 在可视化树未连通时会抛 InvalidOperationException，用 try-catch 保护
            Point frostOrigin;
            try
            {
                frostOrigin = _btnFrostLayer.TranslatePoint(new Point(0, 0), ContentRoot);
            }
            catch (InvalidOperationException ex)
            {
                Debug.WriteLine($"[LiquidGlass] TranslatePoint 失败，使用回退坐标: {ex.Message}");
                frostOrigin = new Point(0, 0);
            }

            _btnFrostBackdrop.Viewbox = new Rect(frostOrigin.X, frostOrigin.Y, frostW, frostH);
            _btnFrostBackdrop.Viewport = new Rect(0, 0, frostW, frostH);

            _btnGlassBackdrop.Viewbox = new Rect(0, 0, w, h);
            _btnGlassBackdrop.Viewport = new Rect(0, 0, w, h);

            // TextureSize / GlassCenter / GlassSize 已在 ButtonStyle.xaml 中按固定尺寸 240x72 写死，
            // 无需在此动态设置，避免 ShaderEffect 依赖属性在特定时机不可写导致的异常。
        }
    }
}
