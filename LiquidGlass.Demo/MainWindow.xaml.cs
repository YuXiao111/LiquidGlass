using System.Collections.ObjectModel;
using LiquidGlass.Controls;

namespace LiquidGlass.Demo
{
    /// <summary>
    /// ListView 示例数据行
    /// </summary>
    public class GlassRow
    {
        public string Col1 { get; set; } = string.Empty;
        public string Col2 { get; set; } = string.Empty;
        public string Col3 { get; set; } = string.Empty;
    }

    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : LiquidGlassWindow
    {
        /// <summary>
        /// ListView 数据源（后端定义，XAML 通过绑定读取）
        /// </summary>
        public ObservableCollection<GlassRow> GlassRows { get; }

        private int _growlIndex;

        public MainWindow()
        {
            InitializeComponent();

            GlassRows = new ObservableCollection<GlassRow>
            {
                new GlassRow { Col1 = "1", Col2 = "Name1", Col3 = "Remark1" },
                new GlassRow { Col1 = "2", Col2 = "Name2", Col3 = "Remark2" },
                new GlassRow { Col1 = "3", Col2 = "Name3", Col3 = "Remark3" },
                new GlassRow { Col1 = "4", Col2 = "Name4", Col3 = "Remark4" },
                new GlassRow { Col1 = "5", Col2 = "Name5", Col3 = "Remark5" },
                new GlassRow { Col1 = "6", Col2 = "Name6", Col3 = "Remark6" },
                new GlassRow { Col1 = "7", Col2 = "Name1", Col3 = "Remark1" },
                new GlassRow { Col1 = "8", Col2 = "Name2", Col3 = "Remark2" },
                new GlassRow { Col1 = "9", Col2 = "Name3", Col3 = "Remark3" },
                new GlassRow { Col1 = "10", Col2 = "Name4", Col3 = "Remark4" },
                new GlassRow { Col1 = "11", Col2 = "Name5", Col3 = "Remark5" },
                new GlassRow { Col1 = "12", Col2 = "Name6", Col3 = "Remark6" }
            };

            DataContext = this;

            // 点击按钮弹出液态玻璃 Toast 通知
            ToastTriggerButton.Click += (_, _) =>
                DemoToast.Show("操作成功：这是一条液态玻璃 Toast 通知");

            // 每次点击在窗体顶部插入一条 Growl，新通知置顶、旧通知被挤下
            GrowlTriggerButton.Click += (_, _) =>
                DemoGrowlHost.Show($"第 {++_growlIndex} 条 Growl 通知，3 秒后自动消失");

            // 弹出 Dialog 并异步等待用户选择，结果用 Toast 提示
            DialogTriggerButton.Click += async (_, _) =>
            {
                var result = await DemoDialog.ShowAsync();
                DemoToast.Show(result switch
                {
                    true => "Dialog：点击了确定",
                    false => "Dialog：点击了取消",
                    _ => "Dialog：已关闭"
                });
            };
        }
    }
}
