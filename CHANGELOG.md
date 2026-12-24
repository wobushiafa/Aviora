# Changelog

All notable changes to this project will be documented in this file. The format
is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the
project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.9.0] - 2026-12-24

### Added

- Added `Aviora.Core.Input` pure text-input rule engine (`TextInputMode`, `TextInputCharacterCasing`, `TextInputCoerceTrigger`, `ITextInputFilter`, `TextInputFilterOptions`, `TextInputFilterEngine`) and `TextInputAssist` attached properties (`InputRejected` routed event, full-width CJK normalization, fixed-decimal zero-padding, min/max clamping, character classes, regex, and custom filter strategies).
- Added `OtpInput` segmented verification code / PIN control (`OtpInputStatus`, `OtpInputSize`, `OtpCompletedEventArgs`, `OtpInput.axaml`) with validation states, password masking (copy-blocked), grouped separators (`Separator` / `SeparatorInterval` / `SeparatorFactory`), smart paste, sparse slot editing, keyboard navigation, and `Completed` event/command.
- Added `Badge` control (`BadgeType`, `BadgePlacement`, `BadgePanel`, `BadgeWave`, `Badge.axaml`) supporting wrapped and standalone inline modes, `Max` overflow (`{Max}+`), numeric roll transitions, `Show`/`ShowZero`, `IsDot`/`DotSize`, pulsing `IsProcessing` wave halo, 4-corner placement with `Offset`, custom `Value`/`ValueTemplate`, and custom colors/cutout borders.
- Added semantic closed-path vector icons (`AvioraToastInfoIconGeometry`, `AvioraToastSuccessIconGeometry`, `AvioraToastWarningIconGeometry`, `AvioraToastErrorIconGeometry`, `AvioraToastCloseIconGeometry`) and custom `Icon`/`IconTemplate`/`ShowIcon` support on `Toast`.
- Added attached `Hero.Key` property (freeing `Control.Tag`), `HeroDepartureSession` coordinated departure API, `CompositionCompletionClock` VSync-coalesced completion scheduler, `HeroHost.ArcHeight`/`MaxSnapshotRenderScaling`/`IsCornerRadiusAnimationEnabled`, `HeroFlightEventArgs.IsCancelled`/`ShuttleMode`, and `HeroOverlay` Escape/focus-trapping/focus-restoration support.
- Added Chinese localization across `samples/Aviora.Demo` with new interactive showcase pages for `TextInputAssist`, `OtpInput`, and `Badge`, plus Light/Dark Skia-rendered preview boards in `README.md` and `README.en.md`.

### Changed

- Lowered `Aviora.Controls` minimum dependency baseline to `Avalonia 12.0.0` (`>= 12.0.0`) for maximum downstream compatibility across Avalonia 12.x, while upgrading `Aviora.Demo` and test projects to `Avalonia 12.2.2` and latest patch releases.
- Cached static `GaugeZone` pens/geometries and `ActiveArc` pens/geometries in `GaugeBase` and `Thermometer` to eliminate per-frame allocations during high-frequency `Value` updates.
- Added `EffectiveViewport` intersection checks and on-demand `LayoutUpdated` wake-on-unhide pausing to `BadgeWave`, `Loading`, and `ProgressRing` so offscreen or ancestor-hidden animations consume zero frames.

### Fixed

- Fixed single-frame fullscreen flicker and card blanking race during `HeroOverlay` + `HeroHost` `Direct` exits by unifying completion ownership under `HeroDepartureSession` and deferring source transform resets until after the overlay hides.
- Fixed first-open fullscreen offset jump and fresh padded-container morph jump in `HeroHost` by deferring arrival bounds sampling until `LayoutUpdated` and verifying the entire ancestor chain has settled (`IsMeasureValid && IsArrangeValid`).
- Fixed `HeroHost` shuttle `RenderTransformOrigin` (`TopLeft`) and aligned managed `Visual.Opacity` with compositor animation start values across `HeroHost`, `HeroTransitionControl`, and `HeroOverlay` so layout-triggered `SynchronizeCompositionProperties` never cancels GPU opacity fades.
- Fixed `Toast` close button rendering without `FluentTheme` and removed AOT-unsafe parent bindings in `Toast.axaml`.

## [0.8.0] - 2026-12-09

### Added

- Added unified composite host `AvioraHost` combining `HeroHost`, `Drawer`, `Dialog`, `LoadingOverlay`, and `ToastHost` under a single XAML root with per-layer toggles and optional `UseOverlayLayer` mounting.
- Added 3D stacked card deck mode (`ToastStackLayoutMode.Stacked`, `ToastStackPanel`) on `ToastHost` with per-placement hover-to-expand and grace-delayed collapse, customizable `MaxStackedVisible`, `StackPeekOffset`, `StackScaleStep`, `StackOpacityStep`, `StackTiltAngle`, `StackExpandDuration`, `StackExpandEasing`, `StackCollapseDelay`, `ExpandStackOnPointerOver`, and two-way `IsStackExpanded`, plus `:stacked`/`:stack-front`/`:stack-hidden` (`Toast`) and `:stack-expanded` (`ToastHost`) pseudo-classes, uniform-width deck alignment, overhang clipping for variable-height cards, and wrapped plain-string toast content.
- Added composable chart object model: abstract `ChartSeries : StyledElement` (logical-tree parented for `{Binding}` and `{DynamicResource}` inheritance), concrete `CartesianChart : TemplatedControl` supporting heterogeneous Combo Charts (`CompositeChartRenderer`), `IChartDataSource`, multi-axis `ChartAxis : StyledElement` (`Linear`, `Logarithmic`, `Category`, `DateTime`, secondary Left/Right Y-axes, titles, label rotation, inverted axes, and auto-measured Y-axis label widths), `LegendItemTemplate`, `EmptyContentTemplate`, `SharedToolTipTemplate` (`ChartSharedToolTipContext`), `UsePopupToolTip`, `ChartPlotContext.UnmapX`/`UnmapY`, box zoom (`IsBoxZoomEnabled`), and atomic `SetZoomRange`/`ResetZoom`.
- Added `IOverlayTransition` pluggable transition strategy interface (with built-in `FadeOverlayTransition`, `ScaleFadeOverlayTransition`, `SlideOverlayTransition`, and `NoneOverlayTransition`) and unified GPU `OverlayCompositionAnimator` across `Dialog`, `Drawer`, `ToastHost`, `LoadingOverlay`, `HeroOverlay`, and `HeroTransitionControl`.
- Added `DrawerServiceOptions`, `ToastServiceOptions`, `LoadingServiceOptions`, `LoadingRequestOptions`, and `ILoadingService` overloads supporting `CancellationToken`, content factories, and per-request overrides; unsealed presentation services with `protected virtual` extension hooks.
- Added `GaugeZone`, customizable `StartAngle`/`SweepAngle`, `ActiveArcBrush`, center `Content`/`ContentTemplate` slot, and `protected virtual` drawing hooks across `DialGauge` and `AngleGauge`; added horizontal `Orientation`, `TickPlacement`, and `Zones` on `Thermometer`; added center `Content`/`ContentTemplate`, `LineCap`, `SweepDirection`, `TrackThickness`, and `:indeterminate`/`:determinate`/`:completed` pseudo-classes on `ProgressRing`.
- Added modular per-control theme dictionaries under `Themes/Controls/*.axaml` merged by `Themes/Generic.axaml`, plus `IsTrimmable`, `IsAotCompatible`, `AvaloniaUseCompiledBindingsByDefault`, and full XML documentation coverage.
- Sunk pure chart algorithms (`SelectLabelIndices`, `ChartSelectionState`, `ChartCurveMath`, `ChartPlotMath`, and `ChartAxisCalculator.CalculateLogarithmic`) into `Aviora.Core.Charts`.

### Changed

- **Breaking**: Upgraded `CartesianChart` from `Control` to `TemplatedControl`; `LineChartSeries` and `ColumnChartSeries` now inherit `ChartSeries` and share `CartesianChart.Series` (`AvaloniaList<ChartSeries>`).
- **Breaking**: Upgraded `BackdropBlur` from sealed `TemplatedControl` to unsealed `ContentControl` with `BoxShadow`, `FallbackBrush`, and `BackgroundSizing`/`BorderThickness`-aware blur clipping.
- **Breaking**: Upgraded `GaugeBase` and `Thermometer` to inherit `RangeBase`.
- **Breaking**: Upgraded `ChartThreshold` to `StyledElement` and removed duplicate `Aviora.Controls.ThresholdDirection` (unified on `Aviora.Core.Charts.ThresholdDirection`); unsealed `ChartDataPoint` with `INotifyPropertyChanged`.
- **Breaking**: Standardized presentation host identifier constants to `DialogHostIds`, `DrawerHostIds`, `LoadingHostIds`, and `ToastHostIds` (eliminating the `ToastHost` type name collision); unified `GaugeBase` (`DialGauge`/`AngleGauge`) and `ProgressRing` `StartAngle` onto standard screen degrees (`0°` = 3 o'clock, clockwise); renamed `CartesianChart.MinValue`/`MaxValue` to `Minimum`/`Maximum` and `LineChart`/`LineChartSeries.LineThickness` + `LineChart.LineDashArray` to `StrokeThickness`/`StrokeDashArray`; renamed `HeroOverlay.BackdropBrush` to `OverlayBrush`, upgraded `HeroHost.ActiveFlightCount` to `DirectProperty`, removed dead `DrawerCloseReason.Replaced`, and removed pre-0.7 `[Obsolete]` aliases.
- **Breaking**: Changed `Drawer` and `Dialog` default `SurfaceBackground` from hardcoded `White` to `{DynamicResource AvioraSurfaceBrush}` and removed hardcoded `Width`/`Height` from `Loading` and `ProgressRing` themes.
- Rewrote `ResourceKeyBinding` on Avalonia's dynamic resource mechanism so Light/Dark theme switching and local `ThemeVariantScope` update live without throwing on missing keys.
- Enabled `inherits: true` on `SmoothScrollAssist` tuning properties for container-level defaults, with cached `ResolvedOptions` snapshots and `PART_ScrollViewer`-first binding.
- Split chart static plotting from `ChartInteractionOverlay` (crosshair/hover-only invalidation), added `SkiaLineSeriesDrawOperation` batched rendering, O(S) stacked hit-testing and shared tooltips, incremental `ObservableCollection` `Add`/`Replace`/`Remove` sync, `HeroHost` tag dictionary index (removing window-wide `LayoutUpdated`), single shared deadline timer in `ToastHost`, and static geometry caching across gauges/thermometer/loading/progress.

### Fixed

- Fixed first-open animation timing race in `Drawer`, `Dialog`, and `ToastHost` via `PresentationFrameScheduler` (`TopLevel.RequestAnimationFrame` → `DispatcherPriority.Loaded`), and fixed compositor animation state desynchronization on `Drawer` (including Top/Bottom/Left placements).
- Fixed transition-binding crash on `Thermometer`, `GaugeBase`, and `ProgressRing` when `Transitions` change values dynamically.
- Fixed `BackdropBlur` rectangular shadow clipping ghosting when customizing large `CornerRadius` values.
- Fixed `Palette.axaml` root-level fallback brushes shadowing `ThemeDictionaries["Dark"]` across all controls.
- Fixed memory, timer, GPU surface, and bitmap leaks across `BackdropBlur`, `ToastHost`, `Drawer`, `Dialog`, `LoadingOverlay`, `HeroHost`, `ChartTextLayout`, `ChartDataObserver`, `Loading`, `ProgressRing`, and presentation services; fixed `SmoothScrollAssist` detach deadlock and interactive child wheel hijacking.

## [0.7.0] - 2026-11-20

### Added

- Added `SmoothScrollAssist` universal attached properties (`Default`, `Snappy`, and `Silky` presets, `Exponential` and `Easing` curve modes, vertical/horizontal/auto-2D wheel handling, `Shift` horizontal scrolling, composite `Control` host resolution, Demo showcase page, unit tests, and documentation).
- Added `ChartDownsampler` (`Lttb` and `MinMax` modes) and single-pass zero-allocation `ChartAxisCalculator` (`includeZero` overload) in `Aviora.Core`.
- Added `ColumnChart` multi-series support (`ColumnChartSeries` with `Grouped`, `Stacked`, and `Stacked100` layouts), asymmetric `BarCornerRadius`, `MinBarWidth`/`MaxBarWidth`, `HoverSlotBrush`, and `ShowDataLabels` (`OutsideTop`, `InsideTop`, `Center`).
- Added `LineChart` `MonotoneSmooth`, `StepBefore`, `StepAfter`, and `StepMiddle` interpolation modes, configurable `LineTension`, `LineDashArray`, `PointShape` (`Circle`, `Square`, `Diamond`, `Triangle`), `HoverPointRadius`/`HoverHaloBrush`, and reactive `AvaloniaObject`-based per-series style overrides on `LineChartSeries`.
- Added shared `CartesianChart` customization and interactions: POCO `DataSource` (`CategoryMemberSelector`, `ValueMemberSelector`, `PointBrushSelector`), `AutoRangeIncludeZero`, `PlotPadding`, plot/axis/zero-line/vertical-grid brushes, threshold bands (`BandEndValue`, `BandBrush`), `CrosshairMode`, clickable interactive `ShowLegend` (`Top`, `Bottom`, `Right`), `SharedCategory` tooltip mode, wheel zoom & drag pan (`IsZoomEnabled`, `IsPanEnabled`, `MinZoomCategorySpan`, `ResetZoom()`), and `PlotBackgroundRenderer`/`PlotOverlayRenderer` custom drawing hooks.

### Changed

- Replaced coarse full-state chart cache resets with fine-grained `ChartInvalidationFlags` dirty tracking so hover, focus, and selection updates reuse cached axis layouts, `TextLayout` instances, pens, and geometries without allocations.
- Added throttled deferred item materialization, incremental `INotifyPropertyChanged` point observation, and reusable `double[]` animation buffers across chart controls.
- Reorganized repository structure: moved surface controls into `src/Aviora.Controls/Surfaces/`, assists into `src/Aviora.Controls/Assists/`, shared package icon to `assets/aviora.png`, and grouped unit tests into module subdirectories.

## [0.6.3] - 2026-11-19

### Fixed

- Fixed a one-frame flash before `Hero` flights by pre-hiding arriving matched heroes and launching flights synchronously upon first layout pass before rendering.
- Fixed hidden `Loading` inside closed `LoadingOverlay` (and hidden `ProgressRing`) running background `RequestAnimationFrame` loops while invisible.

### Changed

- Replaced single-cell overlay `Grid` containers in control templates (`LoadingOverlay`, `Dialog`, `ToastHost`, `HeroHost`, `HeroTransitionControl`, `HeroOverlay`) with lightweight `Panel`.
- Reduced per-frame rendering allocations in `Loading`, `ProgressRing`, and `DialGauge` by using `StreamGeometry` arcs and reusing cached `Pen` instances.

## [0.6.2] - 2026-11-19

### Added

- Added `HeroShuttleMode` (`Snapshot` and `Direct`) on `HeroHost` and `Hero` to support zero-snapshot, pure `CompositionVisual` (`Translation` + `Scale`) transitions for live video and fullscreen surfaces.
- Added `HeroHost.MaxSnapshotSize` (default `1280` px) to cap longest-edge snapshot rasterization dimensions on high-DPI and fullscreen views.

### Fixed

- Fixed `HeroHost.StartFlight` and `HeroHost.NotifyHeroDeparting` unconditionally calling `CaptureSnapshot` (`RenderTargetBitmap.Render`) before checking `ShuttleTemplate` or `ShuttleMode`.

## [0.6.1] - 2026-11-18

### Changed

- Moved `HeroHost`, `HeroOverlay`, and `HeroTransitionControl` animations onto Avalonia `CompositionVisual` keyframe animations (`Translation`, `Scale`, and `Opacity`) so hero flights run off the UI thread.
- Avoided per-frame `CornerRadius` clip geometry rebuilds on large/fullscreen hero shuttles and capped snapshot rasterization scale at `1.0x` for large surfaces to improve smoothness on low-spec devices.

## [0.6.0] - 2026-11-16

### Added

- Added `HeroHost` and `Hero` for Flutter-style shared-element transitions with `Arc` and `Linear` flight modes, corner-radius interpolation, mid-flight interruption handling, custom `ShuttleTemplate` support, and `RenderTargetBitmap` cross-fade shuttles.
- Added `HeroTransitionControl` and `HeroOverlay` for smooth content cross-fades and fullscreen modal enter/exit transitions coordinated with `HeroHost`.
- Added an interactive Hero demo page in `Aviora.Demo` showcasing fullscreen enter/exit, gallery-to-detail transitions, and circular-to-card morphing, plus `HeroTests` regression coverage.

### Changed

- Updated `LineChart` demo in `Aviora.Demo` to support incremental random point additions via `ObservableCollection`.

## [0.5.0] - 2026-10-08

### Added

- Added `BackdropBlur` for blurring previously rendered page content beneath a tinted surface, with DIP blur radius, asymmetric corners, and standard border styling.
- Added configurable `RenderScale` (0.25–1, default 1), an interactive Demo page, rendering regression tests, and a desktop GPU performance probe.
- Added BackdropBlur usage documentation and measured performance reports.

### Changed

- Optimized backdrop rendering with native Skia backdrop layers, visible-region sampling with blur halos, reference-counted render resources, and work texture capacity reuse during size changes.
- Standardized overlay animation APIs and dialog service options, including compatibility aliases for previous API names.
- Improved dialog accessibility metadata, initial/restored focus handling, and cancellable closing behavior.

## [0.3.2] - 2026-07-27

### Changed

- Centered Y-axis labels using rendered glyph metrics so alignment remains correct across font sizes.
- Disabled the default selected-point visual for `LineChart`; applications can still opt in with `SelectedPointBrush` or `SelectedPointRadius`.

## [0.3.1] - 2026-07-22

### Added

- Added per-series `AreaFillBrush` support for multi-series `LineChart` charts.
- Added opt-in single-layer navigation and visually stacked Dialog presentations that restore the parent after the topmost Dialog closes.

## [0.3.0] - 2026-07-22

### Added

- Added `ProgressRing` with determinate and indeterminate ring rendering.
- Added Wave, Orbit, and DoubleRing loading indicator styles.
- Added multi-series `LineChart` data, styling, documentation, tests, and demo
  examples.

### Changed

- Added a configurable 250 ms Tooltip hide grace period and reused unchanged
  Tooltip content to avoid redundant layout passes.
- Reworked LineChart hit testing to use cached projected points, zero-allocation
  squared-distance checks, and per-series X-coordinate lookup.
- Cached line segments, static geometries, pens, and X-axis label layouts to
  reduce render time and managed allocations.

## [0.2.0] - 2026-07-21

### Added

- Added a queued, multi-host `Dialog` presentation service with asynchronous
  results, sessions, cancellation, and customizable content.
- Added `Loading` with Ring, Dots, Pulse, and Bars indicators, theme-aware
  appearance properties, and fully custom content support.
- Added a global `LoadingOverlay`, framework-independent `ILoadingService`,
  disposable loading sessions, exception-safe `RunAsync` helpers, concurrent
  operation handling, multi-host routing, and customizable loading content.
- Added configurable loading show delay, minimum visible duration, and delayed
  close behavior with automatic cancellation when a new operation begins.
- Initial solution structure, control library, demo application, and tests.
- Initial `AvioraCard` control and Fluent theme integration.
- Added `ColumnChart`, reusable chart data contracts, documentation, tests, and
  rich/simple binding examples in the demo gallery.
- Added ordered and reverse threshold evaluation, configurable update throttling,
  usable axis defaults, and external axis text styling examples.
- Added threshold labels at their Y-axis positions, full-height per-column
  background tracks, and customizable selected-column fill, overlay, and stroke
  effects.
- Selection remains functional but has no visual effect until selection styling
  is explicitly configured.
