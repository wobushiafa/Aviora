<div align="center">

<img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/aviora.svg" width="136" height="136" alt="Aviora Logo" />

# Aviora

**面向 Avalonia 的现代化、高性能开源控件库**

<p>
  <a href="https://www.nuget.org/packages/Aviora.Controls"><img src="https://img.shields.io/nuget/v/Aviora.Controls?style=flat-square&color=0F766E&label=NuGet" alt="NuGet" /></a>
  <img src="https://img.shields.io/badge/Avalonia-12.0%2B-2563EB?style=flat-square" alt="Avalonia 12.0+" />
  <img src="https://img.shields.io/badge/.NET-8.0%20%7C%2010.0-512BD4?style=flat-square" alt=".NET 8 | 10" />
  <img src="https://img.shields.io/badge/Native%20AOT-Compatible-16A34A?style=flat-square" alt="AOT Compatible" />
  <a href="https://github.com/wobushiafa/Aviora/blob/main/LICENSE"><img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" /></a>
</p>

<p>
  <strong>简体中文</strong> · <a href="https://github.com/wobushiafa/Aviora/blob/main/README.en.md">English</a>
</p>

<p>
  <a href="#-核心特性">核心特性</a> ·
  <a href="#-控件视觉预览">视觉预览</a> ·
  <a href="#-控件一览">控件一览</a> ·
  <a href="#-快速开始">快速开始</a> ·
  <a href="#-使用示例">使用示例</a> ·
  <a href="https://github.com/wobushiafa/Aviora/tree/main/docs">文档目录</a>
</p>

</div>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-light.png" />
    <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-light.png" width="100%" alt="Aviora 控件库总览（自动适配深浅主题）" />
  </picture>
  <br />
  <sub>自动跟随 GitHub 深浅主题切换 · 全部预览图均由 <code>Aviora.Controls</code> + Skia 实景渲染</sub>
</p>

> [!NOTE]
> 项目处于快速迭代期，首个 1.0 稳定版发布前部分公共 API 仍可能持续打磨。欢迎通过 [Demo 应用](https://github.com/wobushiafa/Aviora/tree/main/samples/Aviora.Demo) 体验全部交互效果。

---

## ✨ 核心特性

| 维度 | 设计与工程亮点 |
| --- | --- |
| **高性能渲染管线** | 折线/组合图表与背景模糊直连 Skia `ICustomDrawOperation`；浮层、抽屉、对话框、Toast 3D 堆叠与 Hero 共享元素均走 GPU `CompositionVisual` 合成器；刻度/色带/弧线缓存，离屏或隐藏动画自动暂停 |
| **深浅双主题与低耦合样式** | 原生支持 Light / Dark 动态切换与模块化 `Themes/Controls/*.axaml` 覆写；控件采用自包含矢量模板，不强依赖 `FluentTheme` 即可清晰渲染 |
| **清晰分层与 MVVM 友好** | 无 UI 依赖的算法与输入规则引擎独立于 `Aviora.Core`，ViewModel 展示契约独立于 `Aviora.Presentation.Abstractions`，支持多宿主 `HostId` 路由与异步结果 |
| **现代 .NET 与 AOT 就绪** | 全面支持 `AvaloniaUseCompiledBindingsByDefault`、`IsTrimmable`、`IsAotCompatible` 与完整 XML 文档注释，附带 430+ 单元与无头像素渲染测试 |

---

## 🖼️ 控件视觉预览

### 数据可视化 · `CartesianChart` / `LineChart` / `ColumnChart`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-charts.png" width="100%" alt="Aviora 组合图表与多系列折线图预览" />
</p>

### 仪表盘与温度计 · `DialGauge` / `AngleGauge` / `Thermometer`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-gauges.png" width="100%" alt="Aviora 仪表盘、角度仪与温度计预览" />
</p>

### 实时背景模糊 · `BackdropBlur`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-backdrop-blur.png" width="100%" alt="Aviora BackdropBlur 浅色与深色毛玻璃预览" />
</p>

### 验证码、输入约束与标记 · `OtpInput` / `TextInputAssist` / `Badge`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-inputs-badges.png" width="100%" alt="Aviora OtpInput、TextInputAssist 与 Badge 预览" />
</p>

### 通知反馈与加载进度 · `Toast` / `Loading` / `ProgressRing`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-feedback.png" width="100%" alt="Aviora Toast 语义矢量通知、Loading 与 ProgressRing 预览" />
</p>

---

## 🧩 控件一览

### 数据可视化

| 控件 | 核心能力 | 文档 |
| --- | --- | --- |
| `CartesianChart` / `ColumnChart` / `LineChart` | 可组合 `ChartSeries` 与 `ChartAxis`，支持柱线异构组合图、多 Y 轴、对数/时间轴、Skia 批绘制快路径、框选缩放、交互图例与共享 Tooltip | [柱状图](https://github.com/wobushiafa/Aviora/blob/main/docs/column-chart.md) · [折线图](https://github.com/wobushiafa/Aviora/blob/main/docs/line-chart.md) · [提示框](https://github.com/wobushiafa/Aviora/blob/main/docs/chart-tooltips.md) |
| `DialGauge` / `AngleGauge` | 继承 `RangeBase`，支持任意起止角、`GaugeZone` 区间色带（缓存零分配）、进度弧、中心 XAML 插槽与虚拟绘制钩子 | — |
| `Thermometer` | 继承 `RangeBase`，支持纵/横双方向、双侧刻度、`GaugeZone` 色带与 `FilledArea` / `FullRange` 渐变映射 | — |

### 表面、动效与交互

| 控件 | 核心能力 | 文档 |
| --- | --- | --- |
| `BackdropBlur` | 继承 `ContentControl` 的 Skia 实时高斯模糊容器，支持 `BlurRadius`、`RenderScale` 降采样、`BoxShadow`、降级画刷与显存表面自动回收 | [BackdropBlur 文档](https://github.com/wobushiafa/Aviora/blob/main/docs/backdrop-blur.md) |
| `HeroHost` / `Hero` / `HeroOverlay` / `HeroTransitionControl` | 共享元素跨视图飞行过渡，支持 `Hero.Key` 附加属性、弧线/直线轨迹、`Snapshot` 与零快照 `Direct` 双模式、全屏退场单一完成点协调 | — |
| `SmoothScrollAssist` | 通用滚轮平滑滚动附加属性，支持指数阻尼与 `Easing` 双曲线、内置预设、纵横双轴、`Shift` 横滚与触控板直通 | [SmoothScroll 文档](https://github.com/wobushiafa/Aviora/blob/main/docs/smooth-scroll.md) |
| `AvioraCard` | 主题化内容卡片容器，统一圆角、边框与表面层次 | — |

### 输入与状态标识

| 控件 | 核心能力 |
| --- | --- |
| `OtpInput` | 分段式验证码 / PIN 输入框，支持 `Small`/`Medium`/`Large` 尺寸、`Default`/`Success`/`Warning`/`Error` 状态、密码遮罩（禁复制）、分组分隔符、全角归一化、智能粘贴与 `Completed` 命令 |
| `TextInputAssist` | `TextBox` 输入约束附加属性，支持纯数字、整数、定长小数（补零）、上下限夹紧、纯英文、字母数字、十六进制、自定义正则与 `ITextInputFilter` 策略，提供 `InputRejected` 路由事件 |
| `Badge` | 通用标记控件，支持包裹目标与独立行内模式、数字溢出封顶（`{Max}+`）、数值滚动过渡、`ShowZero`、红点与 `BadgeWave` 呼吸波纹、5 种语义色、自定义内容/颜色、四角定位与 `Offset` 偏移 |

### 统一宿主与反馈

| 控件 | 核心能力 |
| --- | --- |
| `AvioraHost` | 单标签复合宿主，一次性集成 `HeroHost`、`Drawer`、`Dialog`、`LoadingOverlay` 与 `ToastHost`，支持按层开关与 `UseOverlayLayer` |
| `ToastHost` / `Toast` | 全局通知宿主，内置矢量语义图标与自定义图标支持、六方位 3D 透视堆叠与悬停展开、FLIP 平滑重排、单一定时器调度与操作按钮 |
| `Dialog` | 模态对话框宿主，支持异步返回值、`Navigate` / `Stack` 多级嵌套、自定义 `IOverlayTransition`、焦点陷阱与自动焦点恢复 |
| `Drawer` | 四方向抽屉宿主，支持 `Overlay` / `Push` 模式、GPU 合成器滑入淡变动画与异步结果 |
| `Loading` / `LoadingOverlay` | 7 种内置矢量动画（`Ring`/`Dots`/`Pulse`/`Bars`/`Wave`/`Orbit`/`DoubleRing`）、自定义内容、离屏自动暂停；`LoadingOverlay` 支持并发作用域与防抖延迟 |
| `ProgressRing` | 环形确定/不确定进度条，支持中心插槽、线帽/方向定制、量化弧线缓存与离屏自动暂停 |

---

## 🚀 快速开始

### 1. 安装 NuGet 包

| 包名 | 目标框架 | 适用场景 | 安装命令 |
| --- | --- | --- | --- |
| `Aviora.Controls` | `net8.0`, `net10.0` | 完整 Avalonia UI 控件与主题 | `dotnet add package Aviora.Controls` |
| `Aviora.Core` | `netstandard2.0` | 无 UI 依赖的图表模型、算法与输入过滤引擎 | `dotnet add package Aviora.Core` |
| `Aviora.Presentation.Abstractions` | `netstandard2.0` | 供 ViewModel 层引用的弹窗/抽屉/加载/通知服务契约 | `dotnet add package Aviora.Presentation.Abstractions` |

### 2. 注册主题资源

在 `App.axaml` 中引入 `Generic.axaml`：

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Aviora.Controls/Themes/Generic.axaml" />
    </ResourceDictionary.MergedDictionaries>
  </ResourceDictionary>
</Application.Resources>
```

### 3. 声明命名空间并挂载 `AvioraHost`

在页面 AXAML 中声明统一命名空间：

```xml
xmlns:aviora="https://github.com/wobushiafa/Aviora"
```

使用单标签 `AvioraHost` 即可一次接入全局共享元素、抽屉、对话框、加载遮罩与轻提示：

```xml
<aviora:AvioraHost x:Name="AppHost"
                   DialogService="{Binding DialogService}"
                   DrawerService="{Binding DrawerService}"
                   LoadingService="{Binding LoadingService}"
                   ToastService="{Binding ToastService}">
  <!-- 你的应用主界面 -->
</aviora:AvioraHost>
```

---

## 📖 使用示例

### `OtpInput`（验证码输入框）

```xml
<aviora:OtpInput Value="{Binding VerifyCode}"
                 Length="6"
                 Status="{Binding VerifyStatus}"
                 Separator="—"
                 SeparatorInterval="3"
                 CompletedCommand="{Binding VerifyOtpCommand}" />

<!-- 密码 PIN 模式 -->
<aviora:OtpInput Value="{Binding PinCode}"
                 Length="6"
                 IsPassword="True" />
```

### `TextInputAssist`（文本输入约束）

```xml
<!-- 定长 2 位小数，范围 0 ~ 9999.99，失焦/回车自动夹紧并补零 -->
<TextBox Text="{Binding PriceText}"
         PlaceholderText="0.00 - 9999.99"
         aviora:TextInputAssist.Mode="Decimal"
         aviora:TextInputAssist.DecimalPlaces="2"
         aviora:TextInputAssist.Minimum="0"
         aviora:TextInputAssist.Maximum="9999.99"
         aviora:TextInputAssist.PadDecimalPlaces="True" />

<!-- 纯英文自动转大写 -->
<TextBox Text="{Binding Code}"
         aviora:TextInputAssist.Mode="LettersOnly"
         aviora:TextInputAssist.CharacterCasing="Upper" />
```

### `Badge`（标记）

```xml
<!-- 包裹元素：溢出封顶 99+ -->
<aviora:Badge Value="{Binding UnreadCount}" Max="99">
  <Button Content="消息中心" />
</aviora:Badge>

<!-- 头像右下角镂空在线呼吸点 -->
<aviora:Badge IsDot="True"
              DotSize="12"
              IsProcessing="True"
              Type="Success"
              Placement="BottomRight"
              Offset="-6,-6"
              BadgeBorderBrush="{DynamicResource AvioraSurfaceBrush}"
              BadgeBorderThickness="2">
  <Border Width="48" Height="48" CornerRadius="24" Background="#0F766E" />
</aviora:Badge>

<!-- 独立行内使用 -->
<aviora:Badge Value="NEW" Type="Info" />
```

### `Hero`（共享元素过渡）

```xml
<!-- 使用 Hero.Key 附加属性，不占用 Control.Tag -->
<Border aviora:Hero.Key="card-01" CornerRadius="12" Background="#0F766E" />

<!-- 或包裹为 Hero 容器并搭配 HeroOverlay 实现全屏展开/退场 -->
<aviora:HeroOverlay IsOpen="{Binding IsFullscreenOpen, Mode=TwoWay}">
  <Panel Margin="40">
    <aviora:Hero Key="card-01" CornerRadius="20">
      <!-- 全屏详情内容 -->
    </aviora:Hero>
  </Panel>
</aviora:HeroOverlay>
```

<details>
<summary><strong>展开查看：图表（ColumnChart / LineChart / CartesianChart）示例</strong></summary>

```xml
<aviora:ColumnChart Height="280"
                    ItemsSource="{Binding Sales}"
                    AutoRange="True"
                    XAxisLabelMode="All"
                    IsToolTipEnabled="True"
                    SelectedItem="{Binding SelectedSale}" />

<aviora:LineChart Height="280"
                  Values="{Binding TrendValues}"
                  XAxisLabelsSource="{Binding TrendLabels}"
                  InterpolationMode="Smooth"
                  ShowPoints="True"
                  AreaFillBrush="#332563EB"
                  IsAnimationEnabled="True" />
```

```csharp
public IReadOnlyList<IChartDataPoint> Sales { get; } =
[
    new ChartDataPoint { Label = "1月", Value = 42, ToolTip = "1月：42" },
    new ChartDataPoint { Label = "2月", Value = 56, ToolTip = "2月：56" },
    new ChartDataPoint { Label = "3月", Value = 71, ToolTip = "3月：71" },
];
```

</details>

<details>
<summary><strong>展开查看：仪表盘与温度计（DialGauge / Thermometer）示例</strong></summary>

```xml
<aviora:DialGauge Width="260"
                  Height="220"
                  Minimum="0"
                  Maximum="100"
                  Value="{Binding Usage}"
                  TickCount="20"
                  ShowTickLabels="True"
                  TickColorMode="Range"
                  ActiveArcBrush="#0F766E" />

<aviora:Thermometer Width="110"
                    Height="280"
                    Minimum="-20"
                    Maximum="120"
                    Value="{Binding Temperature}"
                    TickCount="7"
                    ShowTickLabels="True"
                    LiquidBrushMappingMode="FullRange" />
```

</details>

<details>
<summary><strong>展开查看：加载与进度环（Loading / ProgressRing / LoadingOverlay）示例</strong></summary>

```xml
<aviora:ProgressRing Width="52" Height="52" Value="72" StrokeThickness="5" />
<aviora:Loading Width="44" Height="44" IndicatorStyle="DoubleRing" IndicatorBrush="#0F766E" />
```

```csharp
await loadingService.RunAsync(
    token => RefreshDataAsync(token),
    new LoadingRequest("正在刷新工作区"),
    cancellationToken);
```

</details>

<details>
<summary><strong>展开查看：抽屉、对话框与 3D 堆叠轻提示（Drawer / Dialog / ToastHost）示例</strong></summary>

```csharp
// Drawer
DrawerResult drawerResult = await drawerService.ShowAsync(new DrawerRequest(settingsVm)
{
    Placement = DrawerPlacement.Right,
    Size = 380,
});

// Dialog（支持 Stack / Navigate 多级子弹窗）
DialogResult dialogResult = await dialogService.ShowAsync(
    session => new EditProfileViewModel(session));

// Toast（支持矢量语义图标、操作按钮与 3D 堆叠悬停展开）
toastService.ShowSuccess("配置已同步至所有设备", "保存成功");
IToastSession session = toastService.Show(new ToastRequest("文件已移入归档")
{
    Title = "已归档",
    Severity = ToastSeverity.Information,
    ActionText = "撤销",
    ActionCommand = UndoCommand,
});
```

</details>

---

## 🛠️ 从源码构建与运行 Demo

```powershell
dotnet restore Aviora.sln
dotnet build Aviora.sln -c Release --no-restore
dotnet test Aviora.sln -c Release --no-build
dotnet run --project samples/Aviora.Demo
```

更多专题设计说明请查阅 [docs 文档目录](https://github.com/wobushiafa/Aviora/tree/main/docs)（含 [架构设计](https://github.com/wobushiafa/Aviora/blob/main/docs/architecture.md)、[BackdropBlur 指南](https://github.com/wobushiafa/Aviora/blob/main/docs/backdrop-blur.md) 与 [SmoothScrollAssist 指南](https://github.com/wobushiafa/Aviora/blob/main/docs/smooth-scroll.md)）。

## 🤝 参与贡献

提交 Issue 或 Pull Request 前，请阅读 [CONTRIBUTING.md](https://github.com/wobushiafa/Aviora/blob/main/CONTRIBUTING.md) 与 [行为准则](https://github.com/wobushiafa/Aviora/blob/main/CODE_OF_CONDUCT.md)。

## 📄 许可证

Aviora 基于 [MIT License](https://github.com/wobushiafa/Aviora/blob/main/LICENSE) 开源。
