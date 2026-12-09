<p align="center">
  <img src="https://raw.githubusercontent.com/wobushiafa/Aviora/main/assets/aviora.svg" width="168" height="168" alt="Aviora logo" />
</p>

# Aviora

[简体中文](https://github.com/wobushiafa/Aviora/blob/main/README.md) | English

Aviora is a modern, cross-platform open-source control library for [Avalonia](https://avaloniaui.net/), with charts, gauges, loading indicators, drawers, dialogs, toast notifications, and general-purpose surfaces.

> The project is in its early development stage. Public APIs may change before the first stable release.

## Controls

- `AvioraHost`: unified single-tag composite host combining `HeroHost`, `Drawer`, `Dialog`, `LoadingOverlay`, and `ToastHost` with per-layer toggles and optional `UseOverlayLayer` mounting.
- `AvioraCard`: a themed surface for grouping related content.
- [`BackdropBlur`](docs/backdrop-blur.md): a `ContentControl` backdrop blur container supporting direct foreground content, adjustable blur radius, sampling resolution, `BoxShadow`, `FallbackBrush`, and `BackgroundSizing`-aware clipping.
- `CartesianChart` / `ColumnChart` / `LineChart`: high-performance composable charts built on `ChartSeries : StyledElement` and `ChartAxis : StyledElement`, supporting heterogeneous Combo Charts, multi-Y-axis, logarithmic/DateTime scales, auto-measured axis widths, static/interaction layer separation, Skia batched fast paths, box zoom, interactive legends, and templated shared tooltips.
- `Thermometer`: inherits `RangeBase`, with vertical and horizontal orientations, dual tick placement, `GaugeZone` range bands, gradient mapping, and transitions.
- `DialGauge` / `AngleGauge`: inherit `RangeBase`, with customizable `StartAngle`/`SweepAngle`, `GaugeZone` bands, active progress arcs, center XAML content slots, and `protected virtual` draw hooks.
- `ProgressRing`: circular determinate and indeterminate progress with center content slot, `LineCap`, `SweepDirection`, `TrackThickness`, and state pseudo-classes.
- `Loading`: Ring, Dots, Pulse, Bars, Wave, Orbit, and DoubleRing indicators with `DrawIndicator` extensibility and custom content support.
- `LoadingOverlay`: global loading mask with asynchronous scopes, `CancellationToken`, content factories, per-request overrides, fade transitions, and focus trapping.
- `Drawer`: multiple placements, overlay/push modes, pluggable `IOverlayTransition`, GPU compositor animations, and service options.
- `Dialog`: modal custom content with asynchronous results, single-layer navigation and stacking, pluggable `IOverlayTransition`, focus trapping, and configurable alignment/scale.
- `ToastHost`: global notifications with single shared deadline timer, configurable stack ordering, 3D perspective card stacking with hover-to-expand, O(N) FLIP reflow, GPU compositor animations, and custom container factories.
- `HeroHost` / `Hero` / `HeroOverlay` / `HeroTransitionControl`: tag-indexed shared-element transitions with linear/arc flights, overshoot easing support, custom shuttle templates, and fullscreen overlays.
- [`SmoothScrollAssist`](docs/smooth-scroll.md): universal attached properties with container-level inherited options, exponential damping and duration/easing curves, built-in presets, vertical/horizontal axes, trackpad pass-through, and automatic yielding to interactive child controls.

> **0.8.0 Highlights**: full Light/Dark theme support, modular per-control `Themes/Controls/*.axaml` dictionaries, `AvaloniaUseCompiledBindingsByDefault`, `IsTrimmable` / `IsAotCompatible`, and complete XML documentation.

## Installation

```powershell
dotnet add package Aviora.Controls
```

Reference the framework-independent chart contracts and algorithms separately when needed:

```powershell
dotnet add package Aviora.Core
```

Reference only the ViewModel-facing presentation contracts when needed:

```powershell
dotnet add package Aviora.Presentation.Abstractions
```

## Setup

Load the control themes in `App.axaml`:

```xml
<Application.Resources>
  <ResourceDictionary>
    <ResourceDictionary.MergedDictionaries>
      <ResourceInclude Source="avares://Aviora.Controls/Themes/Generic.axaml" />
    </ResourceDictionary.MergedDictionaries>
  </ResourceDictionary>
</Application.Resources>
```

Declare the Aviora XML namespace in each AXAML view that uses the controls:

```xml
xmlns:aviora="https://github.com/wobushiafa/Aviora"
```

## Usage

### AvioraHost (Unified Presentation Host)

```xml
<aviora:AvioraHost x:Name="AppHost"
                   DialogService="{Binding DialogService}"
                   DrawerService="{Binding DrawerService}"
                   LoadingService="{Binding LoadingService}"
                   ToastService="{Binding ToastService}">
  <!-- Your application root content -->
</aviora:AvioraHost>
```

### AvioraCard

```xml
<aviora:AvioraCard Padding="20">
  <StackPanel Spacing="8">
    <TextBlock FontSize="18" FontWeight="SemiBold" Text="System status" />
    <TextBlock Opacity="0.65" Text="All services are operational" />
  </StackPanel>
</aviora:AvioraCard>
```

### ColumnChart

```xml
<aviora:ColumnChart Height="280"
                    ItemsSource="{Binding Sales}"
                    AutoRange="True"
                    XAxisLabelMode="All"
                    IsToolTipEnabled="True"
                    SelectedItem="{Binding SelectedSale}" />
```

```csharp
public IReadOnlyList<IChartDataPoint> Sales { get; } =
[
    new ChartDataPoint { Label = "Jan", Value = 42, ToolTip = "January: 42" },
    new ChartDataPoint { Label = "Feb", Value = 56, ToolTip = "February: 56" },
    new ChartDataPoint { Label = "Mar", Value = 71, ToolTip = "March: 71" },
];
```

### LineChart

```xml
<aviora:LineChart Height="280"
                  Values="{Binding TrendValues}"
                  XAxisLabelsSource="{Binding TrendLabels}"
                  InterpolationMode="Smooth"
                  ShowPoints="True"
                  AreaFillBrush="#332563EB"
                  IsAnimationEnabled="True" />
```

### Thermometer

```xml
<aviora:Thermometer Width="120"
                    Height="300"
                    Minimum="-20"
                    Maximum="120"
                    Value="{Binding Temperature}"
                    TickCount="7"
                    ShowTickLabels="True"
                    TickLabelFormat="0"
                    LiquidBrushMappingMode="FullRange" />
```

### DialGauge

```xml
<aviora:DialGauge Width="280"
                  Height="220"
                  Minimum="0"
                  Maximum="100"
                  Value="{Binding Usage}"
                  TickCount="11"
                  ShowTickLabels="True"
                  TickColorMode="Range" />
```

### Loading

The circular progress bar supports determinate values and an indeterminate animation matching the Loading Ring:

```xml
<aviora:ProgressRing Width="52"
                     Height="52"
                     Value="65"
                     StrokeThickness="5" />

<aviora:ProgressRing IsIndeterminate="True" />
```

Select a built-in style and optionally configure its brush, size, thickness, and cycle duration:

```xml
<aviora:Loading Width="44"
                Height="44"
                IndicatorStyle="Dots"
                IndicatorBrush="#0F766E"
                StrokeThickness="4"
                AnimationDuration="0:0:0.7" />
```

Setting `Content`, optionally with a `ContentTemplate`, replaces the built-in renderer, so any Avalonia control can be used:

```xml
<aviora:Loading Width="180" Height="6">
  <ProgressBar IsIndeterminate="True" />
</aviora:Loading>
```

Set `IsActive="False"` to stop the animation and hide the indicator.

#### Global loading overlay

Place `LoadingOverlay` at the outermost window layer. It blocks input through the mask and covers nested pages, drawers, and dialogs:

```xml
<aviora:LoadingOverlay x:Name="LoadingHost"
                       ShowDelay="0:0:0.1"
                       CloseDelay="0:0:0.2"
                       MinimumShowDuration="0:0:0.35">
  <!-- Main page content -->
</aviora:LoadingOverlay>
```

Create the service at the composition root, connect the host, and inject `ILoadingService` into the ViewModel:

```csharp
var loadingService = new LoadingService();
LoadingHost.Service = loadingService;
DataContext = new MainViewModel(loadingService);
```

The ViewModel only depends on `Aviora.Presentation.Loadings`. `RunAsync` closes its loading session after success, failure, or cancellation:

```csharp
public sealed class MainViewModel(ILoadingService loadingService)
{
    public Task RefreshAsync(CancellationToken cancellationToken) =>
        loadingService.RunAsync(
            token => RefreshDataAsync(token),
            new LoadingRequest("Refreshing data"),
            cancellationToken);
}
```

Use a manual scope when loading spans multiple statements:

```csharp
using ILoadingSession loading = loadingService.Show(
    new LoadingRequest("Synchronizing workspace"));
await SynchronizeAsync();
```

Sessions may overlap. Closing one session removes only its request, and the overlay remains until the final session closes. Use `HostId` for multi-window routing and `LoadingContentTemplate` for message ViewModels. `ShowDelay` filters short operations, `MinimumShowDuration` guarantees a minimum visible period once opened, and `CloseDelay` keeps the overlay visible briefly after the final operation. A new request automatically invalidates a pending delayed close.

### Drawer

Place a Drawer host in the view:

```xml
<aviora:Drawer x:Name="DrawerHost"
               Placement="Right"
               DrawerSize="380">
  <Grid>
    <!-- Main page content -->
  </Grid>
</aviora:Drawer>
```

When `DrawerSize` is not set, Drawer measures the content's desired size in the presentation direction: width for left/right and height for top/bottom. Set a numeric value to keep a fixed size.

Create the Avalonia implementation at the application composition root, pass the host interface to the View, and inject the client interface into the ViewModel:

```csharp
var drawerService = new DrawerService();
DrawerHost.Service = drawerService;
DataContext = new MainWindowViewModel(drawerService);
```

The ViewModel depends only on `Aviora.Presentation.Drawers`:

```csharp
using Aviora.Presentation.Drawers;

public sealed class SettingsViewModel(IDrawerService drawerService)
{
    public Task<DrawerResult> OpenAsync() =>
        drawerService.ShowAsync(new DrawerRequest(this)
        {
            Placement = DrawerPlacement.Right,
            Size = 380,
        });
}
```

### Dialog

Place a Dialog host at the outermost window layer and connect its service at the composition root:

```xml
<aviora:Dialog x:Name="DialogHost">
  <!-- Main page content -->
</aviora:Dialog>
```

```csharp
var dialogService = new DialogService(new DialogOptions
{
    IsAnimationEnabled = true,
    IsEscapeKeyEnabled = false,
    IsLightDismissEnabled = false,
    IsOverlayVisible = true,
});
DialogHost.Service = dialogService;
DataContext = new MainWindowViewModel(dialogService);
```

These are also the built-in defaults. An individual `DialogRequest` can still override them when needed.

A ViewModel can present content directly. Use a session factory when the content must close itself and return a result:

```csharp
await dialogService.ShowAsync(new MessageViewModel());

DialogResult result = await dialogService.ShowAsync(
    session => new EditProfileViewModel(session));
```

Use `Navigate` to show only the current level, or `Stack` to render a child Dialog visually above its parent. Both restore the parent after the child closes; requests use the existing queue behavior by default:

```csharp
DialogResult childResult = await dialogService.ShowAsync(new DialogRequest(childViewModel)
{
    PresentationMode = DialogPresentationMode.Stack, // or Navigate
});
```

### Toast

Place `ToastHost` at the outermost window layer and connect the global service. The host defaults to the top-right corner, a four-second duration, and no visible-count limit; set a positive `MaxVisible` value to enable queueing:

```xml
<aviora:ToastHost x:Name="ToastHost"
                  Placement="TopRight"
                  MaxVisible="0"
                  StackLayoutMode="Stacked"
                  MaxStackedVisible="3"
                  StackPeekOffset="12"
                  StackScaleStep="0.05"
                  StackTiltAngle="4"
                  ExpandStackOnPointerOver="True"
                  IsClickDismissEnabled="True"
                  EntryAnimationDuration="0:0:0.22"
                  ExitAnimationDuration="0:0:0.15">
  <!-- Pages, Drawer, Dialog, and LoadingOverlay -->
</aviora:ToastHost>
```

```csharp
var toastService = new ToastService();
ToastHost.Service = toastService;

toastService.ShowSuccess("Settings are synchronized", "Saved");
toastService.ShowError("Check your connection and try again", "Upload failed", ToastPlacement.BottomRight);
```

A request can override placement, duration, button or content-click dismissal, and can expose an action. The returned session can dismiss the toast or observe its exact completion reason:

```csharp
IToastSession session = toastService.Show(new ToastRequest("The file was moved to the archive")
{
    Title = "Archived",
    Severity = ToastSeverity.Information,
    Placement = ToastPlacement.BottomCenter,
    Duration = Timeout.InfiniteTimeSpan,
    IsClickDismissEnabled = false,
    ActionText = "Undo",
    ActionCommand = UndoCommand,
});

ToastDismissReason reason = await session.Completion;
```

Set `ToastTemplate` to replace the notification content or `ToastTheme` to replace the complete ControlTheme. Clicking non-interactive toast content dismisses it by default; the action and close buttons retain their own behavior, and complex custom content can opt out with `IsClickDismissEnabled="False"`. Set `StackLayoutMode="Stacked"` to enable the 3D stacked card deck mode: notifications in each placement region compact with depth-based scaling, 3D X-axis perspective tilt, and layered peek offsets (customizable via `MaxStackedVisible`, `StackPeekOffset`, `StackScaleStep`, `StackOpacityStep`, `StackTiltAngle`, `StackExpandDuration`, `StackExpandEasing`, and `StackCollapseDelay`), automatically expand per placement when hovered (coordinating with `PauseOnPointerOver`), collapse after a grace delay on pointer exit, and also support programmatic two-way control via `IsStackExpanded`. Custom themes can target `:information`, `:success`, `:warning`, `:error`, `:dismissible`, `:actionable`, `:untitled`, `:stacked`, `:stack-front`, `:stack-hidden` on `Toast` and `:stack-expanded` on `ToastHost`. `EntryAnimationDuration` controls entry timing, `ExitAnimationDuration` makes exit faster, and `ReflowAnimationDuration` controls the smooth repositioning of remaining notifications when a notification enters or leaves the stack; bind `IsAnimationEnabled` to the application's reduced-motion preference to disable translation and fading.

## Build from source

```powershell
dotnet restore
dotnet build --no-restore
dotnet test --no-build
dotnet run --project samples/Aviora.Demo
```

See the [documentation index](https://github.com/wobushiafa/Aviora/tree/main/docs) and the demo application for more examples.

## Contributing

Read [CONTRIBUTING.md](https://github.com/wobushiafa/Aviora/blob/main/CONTRIBUTING.md) before opening an issue or pull request.

## License

Aviora is licensed under the [MIT License](https://github.com/wobushiafa/Aviora/blob/main/LICENSE).
