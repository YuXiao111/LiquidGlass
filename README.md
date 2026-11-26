# LiquidGlass

WPF 液体玻璃控件库。基于像素着色器（`GlassyEffect.ps`）实现磨砂、折射、边缘高光/阴影的液态玻璃效果，并提供一整套开箱即用的玻璃化控件。

- 目标框架：`net8.0-windows`（WPF）
- 核心库项目：`LiquidGlass/`
- 演示项目：`LiquidGlass.Demo/`

## 目录结构

```
LiquidGlass/
├─ Controls/          # 所有自定义控件与着色器效果类
├─ Styles/            # 控件样式与模板资源字典
├─ Themes/generic.xaml# WPF 自定义控件主题入口
└─ Assets/
   ├─ PS/GlassyEffect.ps  # 像素着色器
   └─ Image/              # 图标资源
```

## 工作原理

玻璃效果由三层构成：

1. **磨砂层**：`VisualBrush` 采样背景 Visual，叠加 `BlurEffect` 高斯模糊
2. **折射层**：`GlassyEffect`（`ShaderEffect`）对模糊结果做边缘折射与高光/阴影处理
3. **色调层**：半透明 `SolidColorBrush` 提供玻璃色调与可读性

控件通过 `BackdropVisual` 指定要采样/折射的背景元素，内部按控件在背景中的位置动态设置 `VisualBrush.Viewbox/Viewport` 与着色器参数（`TextureSize` / `GlassCenter` / `GlassSize`）。

> 控件在尺寸变化、可见性变化、父 ScrollViewer 滚动时都会自动重新采样，因此切换 Tab、折叠恢复或滚动进入视口后玻璃效果仍正常。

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

库程序集通过 `Themes/generic.xaml` → `Styles/Generic.xaml` 合并全部样式，控件默认样式自动生效。在应用的 `App.xaml` 中无需额外合并（演示项目中已通过 `App.xaml` 合并 `Styles/Generic.xaml`）。

## 控件一览

除 `LiquidGlassWindow` 外，所有控件都支持 `BackdropVisual : Visual`（默认 `null`），用法一致：

```xml
BackdropVisual="{Binding ElementName=ContentRoot}"
```

### 基础控件

| 控件 | 基类 | 特有属性（默认值） |
|------|------|------------------|
| `LiquidGlassButton` | `Button` | — |
| `LiquidGlassCheckBox` | `CheckBox` | 两种样式：默认方框、开关（用 `Style` 选择） |
| `LiquidGlassComboBox` | `ComboBox` | 下拉展开时玻璃变通透 |
| `LiquidGlassTextBox` | `TextBox` | `Watermark : string`（空） |
| `LiquidGlassPasswordBox` | `Control` | `Password : string`（空）、`Watermark : string`（空）、`IsPasswordVisible : bool`（false） |
| `LiquidGlassSlider` | `Slider` | `CornerRadius : double`（6，轨道圆角）；继承 `Minimum`/`Maximum`/`Value` |
| `LiquidGlassBorder` | `Border` | `GlassContent : object`（null）、`TintBrush : Brush`（#60F2F5FA）、`FrostRadius : double`（2）、`BezelWidth : float`（30） |

常见玻璃参数（多数尺寸自适应控件具备）：
- `CornerRadius : CornerRadius`（各控件默认 8~18）
- `FrostRadius : double`（磨砂模糊半径，1.5 / 2）
- `BezelWidth : float`（折射边缘区宽度，12~30）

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

### 圆角窗体

`LiquidGlassWindow` 是**纯圆角窗体**（无液态玻璃效果），带自定义标题栏（可拖动、双击最大化、最小化/最大化/关闭按钮）。

| 属性 | 类型 | 默认值 |
|------|------|--------|
| `CornerRadius` | `CornerRadius` | 18 |
| `WindowBorderBrush` | `Brush` | #605A6A9A |
| `WindowBorderThickness` | `Thickness` | 1 |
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
| `LiquidGlassComboBoxItemStyle` | ComboBox 下拉项样式 |
| `LiquidGlassTextBlockStyle` / `LiquidGlassLabelStyle` | 玻璃文字样式（浅紫白、半粗体、柔和光晕） |
| `LiquidGlassSliderThumbStyle` | Slider 圆形滑块 |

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
2. **Freezable 只读**：`ControlTemplate` 内的 `VisualBrush` / `GlassyEffect` / `RectangleGeometry` 等会被 WPF 冻结为只读。所有玻璃控件已在 `OnApplyTemplate` 中用代码新建未冻结实例替换，自定义模板时请遵循同样做法。
3. **资源引用**：跨资源字典引用请使用 `DynamicResource` 或在当前字典中合并依赖字典，避免"找不到资源"。
4. **滚动条**：`ScrollBarStyle.xaml` 定义了全局隐式 `ScrollBar` 样式，所有滚动条自动应用玻璃风格，无需手动引用。
5. **边框与标题栏**：`LiquidGlassWindow` 为无边框透明窗体，关闭运行中的 Demo / VS 调试会话后再重新生成，避免 DLL 被锁定（MSB3026 / CS2012）。
