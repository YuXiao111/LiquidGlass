using System.Collections.ObjectModel;
using System.Windows;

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
    public partial class MainWindow : Window
    {
        /// <summary>
        /// ListView 数据源（后端定义，XAML 通过绑定读取）
        /// </summary>
        public ObservableCollection<GlassRow> GlassRows { get; }

        public MainWindow()
        {
            InitializeComponent();

            GlassRows = new ObservableCollection<GlassRow>
            {
                new GlassRow { Col1 = "1", Col2 = "Name1", Col3 = "Remark1" },
                new GlassRow { Col1 = "1", Col2 = "Name2", Col3 = "Remark2" },
                new GlassRow { Col1 = "1", Col2 = "Name3", Col3 = "Remark3" }
            };

            DataContext = this;
        }
    }
}
