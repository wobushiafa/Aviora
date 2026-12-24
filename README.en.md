<div align="center">

<img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/aviora.svg" width="136" height="136" alt="Aviora Logo" />

# Aviora

**A modern, high-performance open-source control library for Avalonia**

<p>
  <a href="https://www.nuget.org/packages/Aviora.Controls"><img src="https://img.shields.io/nuget/v/Aviora.Controls?style=flat-square&color=0F766E&label=NuGet" alt="NuGet" /></a>
  <img src="https://img.shields.io/badge/Avalonia-12.0%2B-2563EB?style=flat-square" alt="Avalonia 12.0+" />
  <img src="https://img.shields.io/badge/.NET-8.0%20%7C%2010.0-512BD4?style=flat-square" alt=".NET 8 | 10" />
  <img src="https://img.shields.io/badge/Native%20AOT-Compatible-16A34A?style=flat-square" alt="AOT Compatible" />
  <a href="https://github.com/wobushiafa/Aviora/blob/main/LICENSE"><img src="https://img.shields.io/badge/License-MIT-64748B?style=flat-square" alt="MIT License" /></a>
</p>

<p>
  <a href="https://github.com/wobushiafa/Aviora/blob/main/README.md">简体中文</a> · <strong>English</strong>
</p>

<p>
  <a href="#-highlights">Highlights</a> ·
  <a href="#-visual-showcase">Showcase</a> ·
  <a href="#-control-catalog">Controls</a> ·
  <a href="#-quick-start">Quick Start</a> ·
  <a href="#-usage-examples">Examples</a> ·
  <a href="https://github.com/wobushiafa/Aviora/tree/main/docs">Docs</a>
</p>

</div>

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-dark.png" />
    <source media="(prefers-color-scheme: light)" srcset="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-light.png" />
    <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/hero-overview-light.png" width="100%" alt="Aviora Control Library Showcase (adapts to Light and Dark mode)" />
  </picture>
  <br />
  <sub>Adapts automatically to GitHub Light / Dark themes · All previews rendered live with <code>Aviora.Controls</code> + Skia</sub>
</p>

> [!NOTE]
> Aviora is actively evolving; public APIs may still be refined before the first 1.0 stable release. Explore every control interactively in the [Demo app](https://github.com/wobushiafa/Aviora/tree/main/samples/Aviora.Demo).

---

## ✨ Highlights

| Area | Engineering Highlights |
| --- | --- |
| **High-Performance Rendering** | Direct Skia `ICustomDrawOperation` for line/combo charts and real-time backdrop blur; GPU `CompositionVisual` animations for overlays, drawers, dialogs, 3D toast stacks, and Hero flights; cached gauge/zone geometry & pens with automatic offscreen animation pausing |
| **Light & Dark Theme Ready** | Full Light/Dark theme support with modular `Themes/Controls/*.axaml` overrides and self-contained vector templates that render crisply even without `FluentTheme` |
| **Clean MVVM Separation** | UI-agnostic chart algorithms and input rule engines live in `Aviora.Core`; ViewModel-facing dialog/drawer/loading/toast contracts live in `Aviora.Presentation.Abstractions` with `HostId` routing and async results |
| **Modern .NET & AOT** | Built with `AvaloniaUseCompiledBindingsByDefault`, `IsTrimmable`, `IsAotCompatible`, full XML documentation, and 430+ unit and headless pixel-rendering tests |

---

## 🖼️ Visual Showcase

### Data Visualization · `CartesianChart` / `LineChart` / `ColumnChart`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-charts.png" width="100%" alt="Aviora Combo Chart and Multi-Series LineChart Preview" />
</p>

### Gauges & Thermometer · `DialGauge` / `AngleGauge` / `Thermometer`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-gauges.png" width="100%" alt="Aviora DialGauge, AngleGauge, and Thermometer Preview" />
</p>

### Real-Time Backdrop Blur · `BackdropBlur`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-backdrop-blur.png" width="100%" alt="Aviora BackdropBlur Light and Dark Frosted Glass Preview" />
</p>

### OTP, Input Constraints & Badges · `OtpInput` / `TextInputAssist` / `Badge`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-inputs-badges.png" width="100%" alt="Aviora OtpInput, TextInputAssist, and Badge Preview" />
</p>

### Notifications & Indicators · `Toast` / `Loading` / `ProgressRing`

<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/previews/preview-feedback.png" width="100%" alt="Aviora Semantic Vector Toast, Loading, and ProgressRing Preview" />
</p>

---

## 🧩 Control Catalog

### Data Visualization

| Control | Capabilities | Docs |
| --- | --- | --- |
| `CartesianChart` / `ColumnChart` / `LineChart` | Composable `ChartSeries` & `ChartAxis`, heterogeneous combo charts, multi-Y axes, log/DateTime scales, Skia batched rendering, box zoom, interactive legends, and shared tooltips | [ColumnChart](https://github.com/wobushiafa/Aviora/blob/main/docs/column-chart.md) · [LineChart](https://github.com/wobushiafa/Aviora/blob/main/docs/line-chart.md) · [Tooltips](https://github.com/wobushiafa/Aviora/blob/main/docs/chart-tooltips.md) |
| `DialGauge` / `AngleGauge` | Inherits `RangeBase`; customizable `StartAngle`/`SweepAngle`, cached zero-allocation `GaugeZone` bands, active arcs, center XAML slots, and virtual draw hooks | — |
| `Thermometer` | Inherits `RangeBase`; vertical/horizontal orientations, dual tick placement, cached `GaugeZone` bands, and `FilledArea`/`FullRange` gradient mapping | — |

### Surfaces, Motion & Interaction

| Control | Capabilities | Docs |
| --- | --- | --- |
| `BackdropBlur` | Real-time Skia Gaussian blur `ContentControl` with `BlurRadius`, `RenderScale` downsampling, `BoxShadow`, `FallbackBrush`, and automatic GPU surface cleanup | [BackdropBlur Guide](https://github.com/wobushiafa/Aviora/blob/main/docs/backdrop-blur.md) |
| `HeroHost` / `Hero` / `HeroOverlay` / `HeroTransitionControl` | Shared-element transitions with attached `Hero.Key`, arc/linear trajectories, `Snapshot` and zero-snapshot `Direct` modes, and flicker-free coordinated overlay exit | — |
| `SmoothScrollAssist` | Universal smooth wheel scrolling attached properties with exponential damping & `Easing` curves, built-in presets, dual axes, Shift-wheel horizontal scroll, and trackpad pass-through | [SmoothScroll Guide](https://github.com/wobushiafa/Aviora/blob/main/docs/smooth-scroll.md) |
| `AvioraCard` | Themed card surface with consistent corner radius, borders, and elevation | — |

### Inputs & Status Indicators

| Control | Capabilities |
| --- | --- |
| `OtpInput` | Segmented verification code / PIN input with `Small`/`Medium`/`Large` sizes, `Default`/`Success`/`Warning`/`Error` statuses, password masking (copy-blocked), grouped separators, full-width normalization, smart paste, and `Completed` event/command |
| `TextInputAssist` | Attached properties for `TextBox` enforcing digits-only, integers, fixed-precision decimals (zero-padding), min/max clamping, English letters, alphanumeric, hex, regex, and custom `ITextInputFilter` strategies with `InputRejected` events |
| `Badge` | Status dot, numeric counter, text tag, or custom icon badge supporting wrapped and standalone inline modes, `Max` overflow (`99+`), numeric roll transitions, `ShowZero`, `BadgeWave` processing pulse, 5 semantic types, 4-corner placement, and `Offset` |

### Presentation Host & Feedback

| Control | Capabilities |
| --- | --- |
| `AvioraHost` | Single-tag composite host integrating `HeroHost`, `Drawer`, `Dialog`, `LoadingOverlay`, and `ToastHost` with per-layer toggles and optional `UseOverlayLayer` |
| `ToastHost` / `Toast` | Global notifications with crisp semantic vector icons & custom icon support, 6-corner 3D stacked decks with hover-to-expand, FLIP reflow, shared timer, and action buttons |
| `Dialog` | Modal host with async results, `Navigate`/`Stack` nested child dialogs, pluggable `IOverlayTransition`, focus trapping, and focus restoration |
| `Drawer` | Edge drawer supporting 4 placements, `Overlay`/`Push` display modes, GPU compositor transitions, and async results |
| `Loading` / `LoadingOverlay` | 7 built-in vector styles (`Ring`/`Dots`/`Pulse`/`Bars`/`Wave`/`Orbit`/`DoubleRing`), custom content, automatic offscreen pausing; `LoadingOverlay` adds concurrent scopes and anti-flicker delays |
| `ProgressRing` | Determinate & indeterminate circular progress with center content slot, quantized arc cache, and automatic offscreen pausing |

---

## 🚀 Quick Start

### 1. Install NuGet Packages

| Package | Targets | Purpose | Command |
| --- | --- | --- | --- |
| `Aviora.Controls` | `net8.0`, `net10.0` | Full Avalonia UI control library & themes | `dotnet add package Aviora.Controls` |
| `Aviora.Core` | `netstandard2.0` | UI-agnostic chart models, algorithms & input filter engine | `dotnet add package Aviora.Core` |
| `Aviora.Presentation.Abstractions` | `netstandard2.0` | ViewModel-facing dialog/drawer/loading/toast contracts | `dotnet add package Aviora.Presentation.Abstractions` |

### 2. Load Control Themes

Add `Generic.axaml` in `App.axaml`:

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Aviora.Controls/Themes/Generic.axaml" />
    </ResourceDictionary.MergedDictionaries>
  </ResourceDictionary>
</Application.Resources>
```

### 3. Declare the XML Namespace & Mount `AvioraHost`

```xml
xmlns:aviora="https://github.com/wobushiafa/Aviora"
```

```xml
<aviora:AvioraHost x:Name="AppHost"
                   DialogService="{Binding DialogService}"
                   DrawerService="{Binding DrawerService}"
                   LoadingService="{Binding LoadingService}"
                   ToastService="{Binding ToastService}">
  <!-- Your application root content -->
</aviora:AvioraHost>
```

---

## 📖 Usage Examples

### `OtpInput`

```xml
<aviora:OtpInput Value="{Binding VerifyCode}"
                 Length="6"
                 Status="{Binding VerifyStatus}"
                 Separator="—"
                 SeparatorInterval="3"
                 CompletedCommand="{Binding VerifyOtpCommand}" />

<!-- Masked PIN mode -->
<aviora:OtpInput Value="{Binding PinCode}"
                 Length="6"
                 IsPassword="True" />
```

### `TextInputAssist`

```xml
<!-- Fixed 2-decimal range clamped & zero-padded on Enter / LostFocus -->
<TextBox Text="{Binding PriceText}"
         PlaceholderText="0.00 - 9999.99"
         aviora:TextInputAssist.Mode="Decimal"
         aviora:TextInputAssist.DecimalPlaces="2"
         aviora:TextInputAssist.Minimum="0"
         aviora:TextInputAssist.Maximum="9999.99"
         aviora:TextInputAssist.PadDecimalPlaces="True" />

<!-- Letters only with automatic Upper casing -->
<TextBox Text="{Binding Code}"
         aviora:TextInputAssist.Mode="LettersOnly"
         aviora:TextInputAssist.CharacterCasing="Upper" />
```

### `Badge`

```xml
<!-- Wrapped target with max overflow -->
<aviora:Badge Value="{Binding UnreadCount}" Max="99">
  <Button Content="Messages" />
</aviora:Badge>

<!-- Processing online status dot with cutout ring on circular avatar -->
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

<!-- Standalone inline badge -->
<aviora:Badge Value="NEW" Type="Info" />
```

### `Hero`

```xml
<!-- Attach Hero.Key directly without occupying Control.Tag -->
<Border aviora:Hero.Key="card-01" CornerRadius="12" Background="#0F766E" />

<!-- Or pair with HeroOverlay for coordinated fullscreen transitions -->
<aviora:HeroOverlay IsOpen="{Binding IsFullscreenOpen, Mode=TwoWay}">
  <Panel Margin="40">
    <aviora:Hero Key="card-01" CornerRadius="20">
      <!-- Fullscreen detail content -->
    </aviora:Hero>
  </Panel>
</aviora:HeroOverlay>
```

<details>
<summary><strong>Expand: Charts (ColumnChart / LineChart / CartesianChart)</strong></summary>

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

</details>

<details>
<summary><strong>Expand: Gauges & Thermometer (DialGauge / Thermometer)</strong></summary>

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
<summary><strong>Expand: Loading & ProgressRing</strong></summary>

```xml
<aviora:ProgressRing Width="52" Height="52" Value="72" StrokeThickness="5" />
<aviora:Loading Width="44" Height="44" IndicatorStyle="DoubleRing" IndicatorBrush="#0F766E" />
```

```csharp
await loadingService.RunAsync(
    token => RefreshDataAsync(token),
    new LoadingRequest("Refreshing workspace"),
    cancellationToken);
```

</details>

<details>
<summary><strong>Expand: Drawer, Dialog & 3D Stacked ToastHost</strong></summary>

```csharp
// Drawer
DrawerResult drawerResult = await drawerService.ShowAsync(new DrawerRequest(settingsVm)
{
    Placement = DrawerPlacement.Right,
    Size = 380,
});

// Dialog (supports Stack / Navigate nested dialogs)
DialogResult dialogResult = await dialogService.ShowAsync(
    session => new EditProfileViewModel(session));

// Toast (semantic vector icons, action button & 3D hover-to-expand deck)
toastService.ShowSuccess("Your settings are synced across devices.", "Settings saved");
IToastSession session = toastService.Show(new ToastRequest("The item was archived.")
{
    Title = "Archived",
    Severity = ToastSeverity.Information,
    ActionText = "Undo",
    ActionCommand = UndoCommand,
});
```

</details>

---

## 🛠️ Build from Source & Run Demo

```powershell
dotnet restore Aviora.sln
dotnet build Aviora.sln -c Release --no-restore
dotnet test Aviora.sln -c Release --no-build
dotnet run --project samples/Aviora.Demo
```

See the [docs directory](https://github.com/wobushiafa/Aviora/tree/main/docs) for deep dives ([architecture](https://github.com/wobushiafa/Aviora/blob/main/docs/architecture.md), [BackdropBlur](https://github.com/wobushiafa/Aviora/blob/main/docs/backdrop-blur.md), [SmoothScrollAssist](https://github.com/wobushiafa/Aviora/blob/main/docs/smooth-scroll.md)).

## 🤝 Contributing

Please read [CONTRIBUTING.md](https://github.com/wobushiafa/Aviora/blob/main/CONTRIBUTING.md) and the [Code of Conduct](https://github.com/wobushiafa/Aviora/blob/main/CODE_OF_CONDUCT.md) before opening an Issue or Pull Request.

## 📄 License

Aviora is licensed under the [MIT License](https://github.com/wobushiafa/Aviora/blob/main/LICENSE).
