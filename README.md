# LiquidGlass

WPF 液体玻璃控件库。基于像素着色器（`GlassyEffect.ps`）实现磨砂、折射、边缘高光/阴影的液态玻璃效果，提供 29 个自定义控件（含 1 个纯圆角窗体），覆盖基础按钮、输入、选择、容器列表、通知浮层与圆角窗体。

- 目标框架：`net8.0-windows`（WPF）
- 核心库项目：`LiquidGlass/`
- 演示项目：`LiquidGlass.Demo/`

## 目录结构

```
LiquidGlass/
├─ Controls/             # 29 个自定义控件 + GlassyEffect 着色器效果类
├─ Extensions/           # GlassUpdateHelper：滚动/尺寸/可见性变化时的自动重采样
├─ Styles/               # 27 个资源字典：26 个样式/模板 + Generic.xaml 合并入口
│  └─ Generic.xaml       # 按顺序合并其余 26 个字典
├─ Themes/generic.xaml   # WPF 自定义控件主题入口
├─ Properties/           # 程序集信息
└─ Assets/
   ├─ PS/GlassyEffect.ps  # 像素着色器
   └─ Image/              # 图标资源（.ico / .png）
```

## 工作原理

玻璃效果由三层构成：

1. **磨砂层**：`VisualBrush` 采样背景 Visual，叠加 `BlurEffect` 高斯模糊
2. **折射层**：`GlassyEffect`（`ShaderEffect`）对模糊结果做边缘折射与高光/阴影处理
3. **色调层**：半透明画刷（纯色或径向渐变）提供玻璃色调与可读性

控件通过 `BackdropVisual` 指定要采样/折射的背景元素，内部按控件在背景中的位置动态设置 `VisualBrush.Viewbox/Viewport` 与着色器参数（`TextureSize` / `GlassCenter` / `GlassSize`）。

> 控件在尺寸变化、可见性变化、父 `ScrollViewer` 滚动时都会通过 `GlassUpdateHelper` 自动重新采样，因此切换 Tab、折叠恢复或滚动进入视口后玻璃效果仍正常。

按尺寸处理方式分为两类：

| 类型 | 代表控件 | 行为 |
|------|----------|------|
| **固定尺寸型** | `Button` / `CheckBox` / `RadioButton` / `ToggleButton` / `ProgressBar` | 模板中 shader 参数按固定尺寸（多为 240×72，ProgressBar 为 240×18）写死，代码只动态更新采样位置。改尺寸需同步改模板的 `TextureSize`/`GlassCenter`/`GlassSize` |
| **尺寸自适应型** | `TextBox` 系列 / `DatePicker` / `NumericUpDown` / `Slider` / 容器 / 浮层 | `UpdateGlass()` 按 `ActualWidth/Height` 实时更新磨砂裁剪、圆角与全部 shader 参数 |

浮层类控件（`Toast` / `GrowlHost` / `Dialog`）隐藏时 `Visibility=Collapsed`，不占布局空间；显示后主动重新采样背景。

## 快速开始

### 1. 引用命名空间

```xml
xmlns:control="clr-namespace:LiquidGlass.Controls;assembly=LiquidGlass"
```

### 2. 定义背景 Visual

玻璃效果需要采样一个背景元素，通常是承载内容的 Grid：

```xml
<Grid x:Name="ContentRoot">
    <Grid.Background>
        <LinearGradientBrush StartPoint="0,0" EndPoint="1,1">
            <GradientStop Color="#FF2A2A2A" Offset="0" />
            <GradientStop Color="#FF1A1A1A" Offset="1" />
        </LinearGradientBrush>
    </Grid.Background>
    <!-- 点阵、图片等内容，用于体现折射效果 -->
</Grid>
```

### 3. 使用控件

```xml
<control:LiquidGlassButton Content="液体玻璃按钮"
                           BackdropVisual="{Binding ElementName=ContentRoot}" />
```

### 资源加载

库程序集通过 `Themes/generic.xaml` → `Styles/Generic.xaml` 合并全部 26 个样式字典，控件默认样式自动生效。在应用的 `App.xaml` 中无需额外合并（演示项目中已通过 `App.xaml` 合并 `Styles/Generic.xaml`）。

## 控件一览

除 `LiquidGlassWindow` 外，所有控件都支持 `BackdropVisual : Visual`（默认 `null`），用法一致：

```xml
BackdropVisual="{Binding ElementName=ContentRoot}"
```

> 例外：`LiquidGlassToolTip` 未显式设置时，会从 `PlacementTarget` 沿可视/逻辑树向上查找带 `BackdropVisual` 的祖先并自动继承，解决弹层无法用 `ElementName` 绑定的问题。

### 基础控件（固定尺寸型）

| 控件 | 基类 | 说明 |
|------|------|------|
| `LiquidGlassButton` | `Button` | 240×72 玻璃卡片；按下时模糊降低、色调变通透 |
| `LiquidGlassCheckBox` | `CheckBox` | 两种样式：默认方框、开关（用 `Style` 选择） |
| `LiquidGlassRadioButton` | `RadioButton` | 240×72 圆形单选指示器；`GroupName` 由 WPF 自动互斥，选中时玻璃切为亮蓝 |
| `LiquidGlassToggleButton` | `ToggleButton` | 关闭＝蓝色玻璃 + `Off`，开启＝红色玻璃 + `On` |
| `LiquidGlassProgressBar` | `ProgressBar` | 240×18 玻璃轨道，圆角胶囊光带无限循环（一直加载），`IsIndeterminate=True`；光带按轨道圆角裁剪，两端不会变直角 |
| `LiquidGlassSlider` | `Slider` | `CornerRadius : double`（6，轨道圆角）；继承 `Minimum`/`Maximum`/`Value` |
| `LiquidGlassBorder` | `Border` | `GlassContent : object`（null）、`TintBrush : Brush`（#60F2F5FA）、`FrostRadius : double`（2）、`BezelWidth : float`（30） |

### 输入与选择控件（尺寸自适应）

| 控件 | 基类 | 特有属性（默认值）/ 说明 |
|------|------|------------------------|
| `LiquidGlassTextBox` | `TextBox` | `Watermark : string`（空） |
| `LiquidGlassSearchBox` | `TextBox` | `Watermark : string`（空）；右侧清空按钮仅在有文本时显示，点击用 `SetCurrentValue` 清空 `Text`（保留绑定）并回焦 |
| `LiquidGlassRichTextBox` | `RichTextBox` | `Watermark : string`（空）；内容为 `FlowDocument`，空文档（含空白段落）显示水印 |
| `LiquidGlassPasswordBox` | `Control` | `Password : string`（空）、`Watermark : string`（空）、`IsPasswordVisible : bool`（false） |
| `LiquidGlassDatePicker` | `DatePicker` | `Watermark : string`（空）；完整保留 `SelectedDate`/`DisplayDate`/`SelectedDateFormat`/`BlackoutDates`；下拉 Calendar 自动包裹玻璃面板 |
| `LiquidGlassNumericUpDown` | `Control` | `Value : double`（0，默认双向绑定）、`Minimum`（0）、`Maximum`（100）、`Increment`（1，自动取正）、`DecimalPlaces`（0）；`ValueChanged` 冒泡路由事件 |
| `LiquidGlassComboBox` | `ComboBox` | 下拉展开时玻璃变通透 |

`NumericUpDown` 交互：右侧上下 `RepeatButton` 长按连续增减（`Delay=400ms`、`Interval=60ms`）；也可直接输入，回车/失焦提交、Esc 还原、↑/↓ 单步、PageUp/PageDown 十倍步长；数值自动钳制到范围并按小数位四舍五入。

### 容器与列表控件

| 控件 | 基类 | 说明 |
|------|------|------|
| `LiquidGlassGroupBox` | `GroupBox` | Header 浮在左上角，内容居中 |
| `LiquidGlassTabControl` | `TabControl` | 自动把背景传播给各 TabItem |
| `LiquidGlassTabItem` | `TabItem` | 标签头自身为玻璃卡片 |
| `LiquidGlassListBox` | `ListView` | 列表项由 `LiquidGlassListBoxItem` 承载（自动继承背景） |
| `LiquidGlassListBoxItem` | `ListViewItem` | 每项独立玻璃卡片 |
| `LiquidGlassListView` | `ListView` | GridView 多列表格，自动生成 `LiquidGlassListViewItem` |
| `LiquidGlassListViewItem` | `ListViewItem` | 每行独立玻璃卡片，选中时背景仍透明 |
| `LiquidGlassDataGrid` | `DataGrid` | 可编辑表格，自动生成 `LiquidGlassDataGridRow` |
| `LiquidGlassDataGridRow` | `DataGridRow` | 每行独立玻璃卡片 |

### 通知与浮层控件（尺寸自适应）

| 控件 | 基类 | 特有属性（默认值）/ API |
|------|------|------------------------|
| `LiquidGlassToolTip` | `ToolTip` | 通过 `ToolTipService.ToolTip` 挂在宿主控件上；自动继承 `BackdropVisual` |
| `LiquidGlassToast` | `ContentControl` | `Message`、`IsOpen`（false）、`Duration`（3 秒，0＝常驻）；`Show()` / `Show(string)` / `Hide()`；右下角单条通知，淡入上滑（0.28s）/ 淡出（0.20s） |
| `LiquidGlassGrowlHost` | `ItemsControl` | `Duration`（3）、`MaxItems`（0＝不限）；`Show(string)` / `Show(string, double)` / `Clear()`；窗体顶部垂直堆叠，新项插入索引 0 置顶，旧项被平滑挤下 |
| `LiquidGlassGrowlItem` | `ContentControl` | `Message`、`Duration`（3）、`RequestDismiss()` + `DismissRequested` 事件；单条通知由 Host 创建，用 `LayoutTransform` 高度动画挤下/回弹相邻项 |
| `LiquidGlassDialog` | `ContentControl` | `Title`（提示）、`Message`、`IsOpen`（false）、`DialogResult`（null）、`PrimaryButtonText`（确定）、`SecondaryButtonText`（取消）、`ShowSecondaryButton`（true）、`CloseOnMaskClick`（false）；`Show()` / `Close()` / `ShowAsync()` / `Closed` 事件 |

**`ShowAsync()`** 返回 `Task<bool?>`：`true`＝确定、`false`＝取消、`null`＝关闭按钮/遮罩/直接关闭。Dialog 带半透明遮罩与居中玻璃面板，采用**厚磨砂**配置（`FrostRadius=14`、扩边 24、中心近全不透明的径向渐变色调层，仅边缘透光保留折射亮边）。

> 浮层请放在窗口最外层 `Grid` 的末尾，且 `Dialog` 应排在 `Toast` / `GrowlHost` 之后，才能覆盖其他浮层。

### 常见玻璃参数（尺寸自适应控件具备）

| 参数 | 类型 | 典型默认值 |
|------|------|-----------|
| `CornerRadius` | `CornerRadius` | 8 ~ 18（Dialog 16、Toast 14） |
| `FrostRadius` | `double` | 1.5 / 2；**Dialog 为 14**（厚磨砂） |
| `BezelWidth` | `float` | 12 ~ 30（Dialog 24、Toast 20） |

### 圆角窗体

`LiquidGlassWindow` 是**纯圆角窗体**（无液态玻璃效果），带自定义标题栏（可拖动、双击最大化、最小化/最大化/关闭按钮），四边及四角可拖拽缩放（遵循 `ResizeMode`、`MinWidth`/`MaxWidth` 等约束，最大化时自动禁用）。最大化时按当前显示器工作区（`rcWork`）铺开，不会遮挡任务栏，兼容多显示器与不同 DPI。

| 属性 | 类型 | 默认值 |
|------|------|--------|
| `CornerRadius` | `CornerRadius` | 18 |
| `WindowBorderBrush` | `Brush` | #605A6A9A |
| `WindowBorderThickness` | `Thickness` | 1 |
| `ResizeBorderThickness` | `Thickness` | 6（四边缩放热区宽度，设为 0 关闭） |
| `MaximizeToWorkArea` | `bool` | true（false 则为全屏最大化，会盖住任务栏） |
| `TitleBarBackground` | `Brush` | #FF303A5E |

设置 `TitleBarBackground` 会同步改变边框与主体色调。作为主窗体使用：

```xml
<control:LiquidGlassWindow x:Class="...MainWindow"
                           xmlns:control="clr-namespace:LiquidGlass.Controls;assembly=LiquidGlass"
                           Title="液体玻璃主窗体"
                           TitleBarBackground="Red"
                           Icon="/LiquidGlass;component/Assets/Image/LiquidGlass.ico"
                           Height="700" Width="900">
    <!-- 内容 -->
</control:LiquidGlassWindow>
```

对应后台类继承 `LiquidGlassWindow`，`App.xaml` 的 `StartupUri` 保持不变。

## 常用样式资源（带 x:Key）

| 资源 Key | 用途 |
|----------|------|
| `LiquidGlassSwitchStyle` | CheckBox 开关样式（点击切换、鼠标再次移入眼睛区域自动回归暗文的是 PasswordBox；开关样式直接指定即可） |
| `LiquidGlassBorderStyle` | Border 默认尺寸/圆角/参数 |
| `LiquidGlassColumnHeaderStyle` | ListView GridView 列头（整行连续、居中、不可点击） |
| `LiquidGlassListViewItemStyle` | ListView 行项样式（由 ItemContainerStyle 自动应用） |
| `LiquidGlassListBoxItemStyle` | ListBox 项样式 |
| `LiquidGlassDataGridColumnHeaderStyle` / `LiquidGlassDataGridRowStyle` / `LiquidGlassDataGridCellStyle` / `LiquidGlassDataGridEditingTextBoxStyle` | DataGrid 各部分样式 |
| `LiquidGlassComboBoxItemStyle` / `LiquidGlassComboBoxToggleButton` | ComboBox 下拉项与下拉按钮模板 |
| `LiquidGlassTextBlockStyle` / `LiquidGlassLabelStyle` | 玻璃文字样式（浅紫白、半粗体、柔和光晕） |
| `LiquidGlassSliderThumbStyle` | Slider 圆形滑块 |
| `LiquidGlassWindowButtonStyle` | 窗体标题栏按钮 |
| `LiquidGlassNumericSpinButtonStyle` | NumericUpDown 上下微调 RepeatButton |
| `LiquidGlassCalendarItemStyle` / `LiquidGlassCalendarDayButtonStyle` / `LiquidGlassCalendarButtonStyle` / `LiquidGlassDatePickerCalendarStyle` / `LiquidGlassDatePickerButtonTemplate` | DatePicker 下拉日历配色（圆角高亮、透明底、日历图标按钮） |
| `LiquidGlassDialogButtonStyle` / `LiquidGlassDialogCloseButtonStyle` | Dialog 底部玻璃胶囊按钮与右上角关闭按钮 |
| `GlassScrollPageButtonStyle` / `GlassScrollThumbStyle` / `LiquidGlassVerticalScrollBarTemplate` / `LiquidGlassHorizontalScrollBarTemplate` | 全局玻璃滚动条 |

> 带 `x:Key` 的按钮/RepeatButton 样式是**显式样式**，不会影响全局 `Button`/`RepeatButton`。

## 使用示例

### CheckBox 两种样式

```xml
<!-- 默认方框 -->
<control:LiquidGlassCheckBox Content="液体玻璃复选框"
                             BackdropVisual="{Binding ElementName=ContentRoot}" />

<!-- 开关样式 -->
<control:LiquidGlassCheckBox Style="{StaticResource LiquidGlassSwitchStyle}"
                             Content="液体玻璃开关"
                             BackdropVisual="{Binding ElementName=ContentRoot}" />
```

### RadioButton / ToggleButton / ProgressBar

```xml
<!-- 同 GroupName 自动互斥 -->
<control:LiquidGlassRadioButton Content="选项 A" GroupName="GlassGroup" IsChecked="True"
                                BackdropVisual="{Binding ElementName=ContentRoot}" />
<control:LiquidGlassRadioButton Content="选项 B" GroupName="GlassGroup"
                                BackdropVisual="{Binding ElementName=ContentRoot}" />

<!-- 关=蓝色 Off，开=红色 On -->
<control:LiquidGlassToggleButton BackdropVisual="{Binding ElementName=ContentRoot}" />

<!-- 光带无限循环，持续加载 -->
<control:LiquidGlassProgressBar BackdropVisual="{Binding ElementName=ContentRoot}" />
```

### TextBox / PasswordBox / SearchBox / RichTextBox

```xml
<control:LiquidGlassTextBox Watermark="请输入内容"
                            BackdropVisual="{Binding ElementName=ContentRoot}" />

<control:LiquidGlassPasswordBox Watermark="请输入密码"
                                BackdropVisual="{Binding ElementName=ContentRoot}" />

<control:LiquidGlassSearchBox Watermark="搜索..."
                              BackdropVisual="{Binding ElementName=ContentRoot}"
                              Text="{Binding Keyword}" />

<control:LiquidGlassRichTextBox Watermark="请输入内容"
                                BackdropVisual="{Binding ElementName=ContentRoot}">
    <FlowDocument>
        <Paragraph>
            <Run Text="普通文本" />
            <Run Text="粗体" FontWeight="Bold" />
        </Paragraph>
    </FlowDocument>
</control:LiquidGlassRichTextBox>
```

PasswordBox 右侧眼睛按钮：点击切换明文/暗文，鼠标再次移入眼睛按钮自动回归暗文。SearchBox 输入文本后右侧才出现清空按钮。

### DatePicker / NumericUpDown

```xml
<control:LiquidGlassDatePicker Watermark="选择日期"
                               BackdropVisual="{Binding ElementName=ContentRoot}"
                               SelectedDate="{Binding Date}" />

<control:LiquidGlassNumericUpDown Value="{Binding Count}"
                                  Minimum="0" Maximum="100"
                                  Increment="0.5" DecimalPlaces="1"
                                  BackdropVisual="{Binding ElementName=ContentRoot}" />
```

DatePicker 点击右侧日历按钮展开玻璃日历；`SelectedDate` 等原生语义不变。NumericUpDown 支持长按增减与键盘操作，可监听 `ValueChanged`。

### ToolTip

```xml
<control:LiquidGlassButton Content="悬停查看提示"
                           BackdropVisual="{Binding ElementName=ContentRoot}">
    <ToolTipService.ToolTip>
        <control:LiquidGlassToolTip Content="这是液态玻璃 ToolTip" />
    </ToolTipService.ToolTip>
</control:LiquidGlassButton>
```

ToolTip 尺寸随内容自适应，`BackdropVisual` 从宿主自动继承，无需在弹层上再绑定。

### Toast / Growl

窗口最外层 Grid 末尾：

```xml
<!-- 右下角单条通知 -->
<control:LiquidGlassToast x:Name="DemoToast"
                          BackdropVisual="{Binding ElementName=ContentRoot}"
                          Duration="3" Margin="0,0,70,70" />

<!-- 顶部堆叠多条通知 -->
<control:LiquidGlassGrowlHost x:Name="Growl"
                              BackdropVisual="{Binding ElementName=ContentRoot}"
                              Duration="3" Margin="0,70,0,0" />
```

后台：

```csharp
DemoToast.Show("操作成功：这是一条液态玻璃 Toast 通知");

Growl.Show("第 1 条通知");
Growl.Show("第 2 条通知");   // 置顶，第 1 条被挤下
Growl.Show("常驻通知", 0);  // Duration=0 表示不自动消失
```

`Duration` 默认 3 秒；`MaxItems` 可限制同时显示条数（0 不限）。

### Dialog

窗口最外层 Grid 末尾（放在其他浮层之后）：

```xml
<control:LiquidGlassDialog x:Name="Dlg"
                           BackdropVisual="{Binding ElementName=ContentRoot}"
                           Title="确认"
                           Message="确定要继续吗？"
                           PrimaryButtonText="确定"
                           SecondaryButtonText="取消"
                           CloseOnMaskClick="True" />
```

```csharp
var result = await Dlg.ShowAsync();   // true=确定 / false=取消 / null=关闭
if (result == true) { /* 确定 */ }

// 或者不等待结果：
Dlg.Show("标题", "消息");
```

Dialog 的磨砂比其余控件更厚（`FrostRadius=14`、扩边 24、中心近全不透明渐变）。若需更实，把 `DialogStyle.xaml` 中 `TintLayer` 渐变边缘的 `#D8DCE6F0` 提高 alpha 即可，但折射亮边会相应变弱。

### ListView 多列（数据绑定）

后台定义数据：

```csharp
public ObservableCollection<GlassRow> GlassRows { get; }

public MainWindow()
{
    InitializeComponent();
    GlassRows = new ObservableCollection<GlassRow>
    {
        new GlassRow { Col1 = "1", Col2 = "Name1", Col3 = "Remark1" }
    };
    DataContext = this;
}
```

XAML：

```xml
<control:LiquidGlassListView BackdropVisual="{Binding ElementName=ContentRoot}"
                             ItemsSource="{Binding GlassRows}"
                             SelectedIndex="0">
    <ListView.View>
        <GridView ColumnHeaderContainerStyle="{StaticResource LiquidGlassColumnHeaderStyle}">
            <GridViewColumn Header="title1" DisplayMemberBinding="{Binding Col1}" Width="120" />
            <GridViewColumn Header="title2" DisplayMemberBinding="{Binding Col2}" Width="140" />
            <GridViewColumn Header="title3" DisplayMemberBinding="{Binding Col3}" Width="160" />
        </GridView>
    </ListView.View>
</control:LiquidGlassListView>
```

> 使用 `ItemsSource` 时控件会自动生成 `LiquidGlassListViewItem` 容器并传递 `BackdropVisual`，无需手动写行项。

### DataGrid（可编辑）

```xml
<control:LiquidGlassDataGrid BackdropVisual="{Binding ElementName=ContentRoot}"
                             ItemsSource="{Binding GlassRows}">
    <DataGrid.Columns>
        <DataGridTextColumn Header="title1"
                            Binding="{Binding Col1, UpdateSourceTrigger=PropertyChanged}"
                            EditingElementStyle="{StaticResource LiquidGlassDataGridEditingTextBoxStyle}"
                            Width="120" />
    </DataGrid.Columns>
</control:LiquidGlassDataGrid>
```

双击单元格进入编辑，列头固定在顶部不随滚动移动。

### TabControl

```xml
<control:LiquidGlassTabControl BackdropVisual="{Binding ElementName=ContentRoot}">
    <control:LiquidGlassTabItem Header="选项卡一">
        <TextBlock Text="内容" />
    </control:LiquidGlassTabItem>
    <control:LiquidGlassTabItem Header="选项卡二">
        <!-- 内容 -->
    </control:LiquidGlassTabItem>
</control:LiquidGlassTabControl>
```

### TextBox / PasswordBox

```xml
<control:LiquidGlassTextBox Watermark="请输入内容"
                            BackdropVisual="{Binding ElementName=ContentRoot}" />

<control:LiquidGlassPasswordBox Watermark="请输入密码"
                                BackdropVisual="{Binding ElementName=ContentRoot}" />
```

PasswordBox 右侧眼睛按钮：点击切换明文/暗文，鼠标再次移入眼睛按钮自动回归暗文。

### Slider

```xml
<control:LiquidGlassSlider BackdropVisual="{Binding ElementName=ContentRoot}"
                           Minimum="0" Maximum="100" Value="50" />
```

圆形滑块，按住时大小不变；拖动时进度条中间显示当前值气泡，两端显示最小/最大值。

### Border

```xml
<control:LiquidGlassBorder Style="{StaticResource LiquidGlassBorderStyle}"
                           BackdropVisual="{Binding ElementName=ContentRoot}">
    <control:LiquidGlassBorder.GlassContent>
        <TextBlock Text="液体玻璃 Border"
                   Style="{StaticResource LiquidGlassTextBlockStyle}" />
    </control:LiquidGlassBorder.GlassContent>
</control:LiquidGlassBorder>
```

## 演示项目

`LiquidGlass.Demo/MainWindow.xaml` 分三个选项卡展示全部控件：「基本控件」「集合控件」「扩展控件」。浮层（Toast / GrowlHost / Dialog 与触发按钮）集中在扩展控件页与根 Grid 末尾。

## GlassyEffect 着色器效果

`GlassyEffect` 可直接用于任意元素的 `Effect`。参数分两类：

**语义参数（0~100，推荐）**

| 属性 | 默认值 | 说明 |
|------|--------|------|
| `RefractionIntensity` | 100 | 折射强度 |
| `EdgeGlow` | 100 | 边缘高光 |
| `EdgeShadow` | 40 | 边缘阴影 |
| `FrostOpacity` | 100 | 磨砂不透明度 |

**物理参数（高级直通）**

| 属性 | 类型 | 默认值 |
|------|------|--------|
| `TextureSize` / `GlassCenter` / `GlassSize` | `Point` | (1,1) / (0,0) / (120,80) |
| `EdgeHighlight` / `EdgeDarkness` | `float` | 0.55 / 0.45 |
| `CornerRadius` / `BezelWidth` | `float` | 0 / 30 |
| `GlassThickness` / `RefractiveIndex` / `FrostAlpha` | `float` | 60 / 1.5 / 1.0 |

```xml
<Border.Effect>
    <control:GlassyEffect CornerRadius="18"
                          BezelWidth="30"
                          RefractiveIndex="1.5"
                          TextureSize="240,72"
                          GlassCenter="120,36"
                          GlassSize="240,72" />
</Border.Effect>
```

## 注意事项

1. **颜色格式**：XAML 颜色必须是 3/4/6/8 位十六进制（如 `#AARRGGBB`），否则运行时报"无法从文本创建 Background"。
2. **Freezable 只读**：`ControlTemplate` 内的 `VisualBrush` / `GlassyEffect` / `RectangleGeometry` / `BlurEffect` 等会被 WPF 冻结为只读。所有玻璃控件已在 `OnApplyTemplate` 中用代码新建未冻结实例替换，自定义模板时请遵循同样做法。
3. **资源引用**：跨资源字典引用请使用 `DynamicResource` 或在当前字典中合并依赖字典，避免"找不到资源"。
4. **滚动条**：`ScrollBarStyle.xaml` 定义了全局隐式 `ScrollBar` 样式，所有滚动条自动应用玻璃风格，无需手动引用。
5. **边框与标题栏**：`LiquidGlassWindow` 为无边框透明窗体，关闭运行中的 Demo / VS 调试会话后再重新生成，避免 DLL 被锁定（MSB3026 / CS2012）。
6. **固定尺寸型控件**：修改 `Button`/`CheckBox`/`RadioButton`/`ToggleButton`/`ProgressBar` 的 `Width`/`Height` 时，需同步修改其样式模板中 `GlassyEffect` 的 `TextureSize`/`GlassCenter`/`GlassSize` 以及 `FrostLayer` 的 `RectangleGeometry`，否则折射会错位。
7. **浮层放置顺序**：`Toast`/`GrowlHost`/`Dialog` 必须放在窗口最外层 `Grid` 末尾，`Dialog` 最后，才能覆盖其他内容与浮层。三者默认 `Collapsed`，不占布局空间。
8. **强模糊与扩边**：提高 `FrostRadius` 时需同步增大 `FrostMargin` 与样式中 `FrostLayer` 的 `Margin`/裁剪起点，否则边缘会因采样像素不足出现透明或发虚（Dialog 使用 14 / 24）。
9. **动画与采样**：浮层的进出场动画通过 `RenderTransform`/`LayoutTransform` 实现，玻璃尺寸取模板根的布局尺寸（`ActualWidth/Height` 不受 RenderTransform 影响），动画期间 shader 参数保持稳定；动画结束后控件会重新采样背景。
