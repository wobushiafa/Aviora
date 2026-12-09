using Aviora.Core.Charts;

namespace Aviora.Core.Tests;

public class ChartCoreTests
{
    [Fact]
    public void ChartPoint_implements_the_framework_independent_contract()
    {
        IChartPoint point = new ChartPoint
        {
            Key = "sales",
            Label = "Sales",
            Value = 42,
            ToolTip = "Sales: 42",
        };

        Assert.Equal("sales", point.Key);
        Assert.Equal("Sales", point.Label);
        Assert.Equal(42, point.Value);
        Assert.Equal("Sales: 42", point.ToolTip);
    }

    [Fact]
    public void Higher_values_match_the_highest_crossed_rule_regardless_of_order()
    {
        ThresholdRule[] rules =
        [
            new ThresholdRule { Value = 80, Label = "Danger" },
            new ThresholdRule { Value = 40, Label = "Normal" },
            new ThresholdRule { Value = 65, Label = "Warning" },
        ];

        ThresholdRule? result = ThresholdResolver.Resolve(
            72,
            rules,
            ThresholdDirection.HigherIsMoreSevere);

        Assert.Equal("Warning", result?.Label);
    }

    [Fact]
    public void Lower_values_match_the_lowest_crossed_rule_regardless_of_order()
    {
        ThresholdRule[] rules =
        [
            new ThresholdRule { Value = 30, Label = "Danger" },
            new ThresholdRule { Value = 50, Label = "Normal" },
            new ThresholdRule { Value = 42, Label = "Warning" },
        ];

        ThresholdRule? result = ThresholdResolver.Resolve(
            36,
            rules,
            ThresholdDirection.LowerIsMoreSevere);

        Assert.Equal("Warning", result?.Label);
    }

    [Fact]
    public void Threshold_resolver_ignores_non_finite_rules()
    {
        ThresholdRule[] rules =
        [
            new ThresholdRule { Value = double.NaN, Label = "Invalid" },
            new ThresholdRule { Value = 10, Label = "Valid" },
        ];

        ThresholdRule? result = ThresholdResolver.Resolve(
            20,
            rules,
            ThresholdDirection.HigherIsMoreSevere);

        Assert.Equal("Valid", result?.Label);
    }

    [Fact]
    public void Automatic_axis_includes_zero_and_uses_descending_ticks()
    {
        ChartAxisScale scale = ChartAxisCalculator.Calculate(
            [20, 80],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 5);

        Assert.True(scale.Minimum <= 0);
        Assert.True(scale.Maximum >= 80);
        Assert.True(scale.Ticks.Count >= 2);
        Assert.Equal(scale.Maximum, scale.Ticks[0]);
        Assert.Equal(scale.Minimum, scale.Ticks[^1]);
    }

    [Fact]
    public void Fixed_axis_normalizes_an_invalid_range()
    {
        ChartAxisScale scale = ChartAxisCalculator.Calculate(
            [],
            autoRange: false,
            minimum: 10,
            maximum: 5,
            desiredTickCount: 3);

        Assert.Equal(10, scale.Minimum);
        Assert.Equal(11, scale.Maximum);
        Assert.Equal([11, 10.5, 10], scale.Ticks);
    }

    [Fact]
    public void Automatic_axis_without_zero_fits_narrow_positive_range_tightly()
    {
        ChartAxisScale scale = ChartAxisCalculator.Calculate(
            [98.2, 99.1, 100.4],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 5,
            paddingRatio: 0.08,
            includeZero: false);

        Assert.True(scale.Minimum >= 95);
        Assert.True(scale.Minimum <= 98.2);
        Assert.True(scale.Maximum >= 100.4);
        Assert.True(scale.Maximum <= 105);
    }

    [Fact]
    public void Downsampler_Lttb_and_MinMax_preserve_endpoints_and_spikes()
    {
        var values = Enumerable.Range(0, 200)
            .Select(i => i == 77 ? 500.0 : i == 133 ? -250.0 : Math.Sin(i * 0.1) * 10.0)
            .ToArray();

        int[] lttb = ChartDownsampler.SelectIndices(values, 40, ChartDownsampleMode.Lttb);
        int[] minMax = ChartDownsampler.SelectIndices(values, 40, ChartDownsampleMode.MinMax);

        Assert.Equal(0, lttb[0]);
        Assert.Equal(values.Length - 1, lttb[^1]);
        Assert.True(lttb.Length <= 40);
        Assert.Contains(77, lttb);
        Assert.Contains(133, lttb);

        Assert.Equal(0, minMax[0]);
        Assert.Equal(values.Length - 1, minMax[^1]);
        Assert.Contains(77, minMax);
        Assert.Contains(133, minMax);
        for (int i = 1; i < minMax.Length; i++)
        {
            Assert.True(minMax[i] > minMax[i - 1]);
        }
    }

    [Fact]
    public void Downsampler_MinMax_preserves_non_finite_gaps_before_and_between_extrema()
    {
        var values = Enumerable.Range(0, 100).Select(i => (double)(i % 5)).ToArray();

        // Bucket with NaN before both min and max
        values[2] = double.NaN;
        values[5] = -50.0;
        values[9] = 100.0;

        // Bucket with NaN between min and max
        values[22] = -80.0;
        values[25] = double.NaN;
        values[29] = 120.0;

        // Bucket with +Infinity before both min and max (bucket 4 spans [44..54])
        values[45] = double.PositiveInfinity;
        values[48] = -60.0;
        values[52] = 90.0;

        int[] minMax = ChartDownsampler.SelectIndices(values, 20, ChartDownsampleMode.MinMax);

        Assert.Equal(0, minMax[0]);
        Assert.Equal(values.Length - 1, minMax[^1]);
        Assert.Contains(2, minMax);
        Assert.Contains(5, minMax);
        Assert.Contains(9, minMax);
        Assert.Contains(22, minMax);
        Assert.Contains(25, minMax);
        Assert.Contains(29, minMax);
        Assert.Contains(45, minMax);
        Assert.Contains(48, minMax);
        Assert.Contains(52, minMax);
        for (int i = 1; i < minMax.Length; i++)
        {
            Assert.True(minMax[i] > minMax[i - 1]);
        }
    }

    [Fact]
    public void Threshold_resolver_ignores_null_entries()
    {
        ThresholdRule[] rules =
        [
            null!,
            new ThresholdRule { Value = 50, Label = "Warning" },
            null!,
        ];

        ThresholdRule? result = ThresholdResolver.Resolve(
            60,
            rules,
            ThresholdDirection.HigherIsMoreSevere);

        Assert.Equal("Warning", result?.Label);

        ThresholdRule[] onlyNulls = [null!, null!];
        Assert.Null(ThresholdResolver.Resolve(60, onlyNulls, ThresholdDirection.HigherIsMoreSevere));
    }

    [Fact]
    public void Axis_calculator_treats_near_flat_large_values_as_flat_range()
    {
        double baseValue = 1_000_000.0;
        double jitteredValue = baseValue + 1e-10;

        ChartAxisScale scale = ChartAxisCalculator.Calculate(
            [baseValue, jitteredValue],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 5,
            paddingRatio: 0.08,
            includeZero: false);

        Assert.True(double.IsFinite(scale.Minimum));
        Assert.True(double.IsFinite(scale.Maximum));
        Assert.True(scale.Minimum <= baseValue);
        Assert.True(scale.Maximum >= jitteredValue);
        Assert.True(scale.Range > 1.0);
        Assert.InRange(scale.Ticks.Count, 2, 20);
    }

    [Fact]
    public void Axis_calculator_keeps_step_and_range_consistent_when_clamping_max_ticks()
    {
        ChartAxisScale scale = ChartAxisCalculator.Calculate(
            [0.001, 19.001],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 20,
            paddingRatio: 0,
            includeZero: false);

        Assert.InRange(scale.Ticks.Count, 2, 20);
        Assert.True(scale.Minimum <= 0.001);
        Assert.True(scale.Maximum >= 19.001);
        Assert.Equal(scale.Maximum, scale.Ticks[0]);
        Assert.Equal(scale.Minimum, scale.Ticks[^1]);

        double tickStep = scale.Ticks[0] - scale.Ticks[1];
        Assert.Equal(2.0, tickStep, precision: 8);
        for (int i = 1; i < scale.Ticks.Count; i++)
        {
            Assert.Equal(tickStep, scale.Ticks[i - 1] - scale.Ticks[i], precision: 8);
        }
    }

    [Fact]
    public void ChartPoint_raises_PropertyChanged_on_mutations()
    {
        var point = new ChartPoint { Key = "k1", Label = "A", Value = 10, ToolTip = "Initial" };
        var changed = new List<string?>();
        point.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        point.Value = 10; // identical value must not raise
        Assert.Empty(changed);

        point.Value = 25;
        point.Label = "B";
        point.Key = "k2";
        point.ToolTip = "Updated";

        Assert.Equal([nameof(ChartPoint.Value), nameof(ChartPoint.Label), nameof(ChartPoint.Key), nameof(ChartPoint.ToolTip)], changed);
    }

    [Fact]
    public void Logarithmic_axis_calculator_builds_decade_scales_and_ignores_non_positive_values()
    {
        ChartAxisScale autoScale = ChartAxisCalculator.CalculateLogarithmic(
            [-5, 0, double.NaN, 3.2, 420],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 5);

        Assert.Equal(1.0, autoScale.Minimum);
        Assert.Equal(1000.0, autoScale.Maximum);
        Assert.Equal([1000.0, 100.0, 10.0, 1.0], autoScale.Ticks);

        ChartAxisScale emptyScale = ChartAxisCalculator.CalculateLogarithmic(
            [-10, 0],
            autoRange: true,
            minimum: 0,
            maximum: 100,
            desiredTickCount: 5);
        Assert.True(emptyScale.Minimum > 0);
        Assert.True(emptyScale.Maximum > emptyScale.Minimum);

        ChartAxisScale fixedScale = ChartAxisCalculator.CalculateLogarithmic(
            [],
            autoRange: false,
            minimum: -5,
            maximum: 100,
            desiredTickCount: 3);
        Assert.True(fixedScale.Minimum > 0);
        Assert.Equal(100.0, fixedScale.Maximum);
    }

    [Fact]
    public void Threshold_resolver_supports_custom_IThresholdRule_implementations()
    {
        CustomRule[] rules =
        [
            new(30, "Low"),
            new(70, "High"),
        ];

        CustomRule? match = ThresholdResolver.Resolve(75, rules, ThresholdDirection.HigherIsMoreSevere);
        Assert.NotNull(match);
        Assert.Equal("High", match.Label);
    }

    [Fact]
    public void Axis_calculator_selects_all_and_interval_label_indices()
    {
        Assert.Empty(ChartAxisCalculator.SelectAllLabelIndices(0));
        Assert.Equal([0, 1, 2, 3], ChartAxisCalculator.SelectAllLabelIndices(4));

        Assert.Empty(ChartAxisCalculator.SelectIntervalLabelIndices(0, 2));
        Assert.Equal([0, 1], ChartAxisCalculator.SelectIntervalLabelIndices(2, 5));
        Assert.Equal([0, 2, 4, 5], ChartAxisCalculator.SelectIntervalLabelIndices(6, 2));
        Assert.Equal([0, 1, 2, 3], ChartAxisCalculator.SelectIntervalLabelIndices(4, 0));
    }

    [Fact]
    public void Axis_calculator_auto_label_selection_avoids_overlaps_and_preserves_endpoints()
    {
        double[] leftEdges = [0, 20, 40, 60, 80, 100];
        double[] rightEdges = [30, 50, 70, 90, 110, 130];

        IReadOnlyList<int> selected = ChartAxisCalculator.SelectLabelIndices(leftEdges, rightEdges, spacing: 6);

        Assert.Equal(0, selected[0]);
        Assert.Equal(5, selected[^1]);
        for (int i = 1; i < selected.Count; i++)
        {
            int prev = selected[i - 1];
            int curr = selected[i];
            Assert.True(curr > prev);
            Assert.True(leftEdges[curr] >= rightEdges[prev] + 6);
        }

        // Small lists always preserve all labels
        Assert.Empty(ChartAxisCalculator.SelectLabelIndices([], []));
        Assert.Equal([0], ChartAxisCalculator.SelectLabelIndices([0], [10]));
        Assert.Equal([0, 1], ChartAxisCalculator.SelectLabelIndices([0, 5], [10, 15]));
    }

    [Fact]
    public void Selection_state_resolves_by_reference_then_key_and_normalizes_indices()
    {
        var first = new ChartPoint { Key = "k1", Value = 10 };
        var second = new ChartPoint { Key = "k2", Value = 20 };
        var secondClone = new ChartPoint { Key = "k2", Value = 25 };
        var keyless = new ChartPoint { Key = null, Value = 30 };
        ChartPoint[] items = [first, second];

        Assert.Equal(0, ChartSelectionState.FindIndex(items, first));
        Assert.Equal(1, ChartSelectionState.FindIndex(items, secondClone));
        Assert.Equal(-1, ChartSelectionState.FindIndex(items, keyless));
        Assert.Equal(-1, ChartSelectionState.FindIndex(items, null));

        Assert.Equal(-1, ChartSelectionState.NormalizeIndex(-1, 3));
        Assert.Equal(2, ChartSelectionState.NormalizeIndex(2, 3));
        Assert.Equal(-1, ChartSelectionState.NormalizeIndex(3, 3));
        Assert.Equal(-1, ChartSelectionState.NormalizeIndex(0, 0));
    }

    [Theory]
    [InlineData(-1, 4, ChartSelectionNavigation.Next, 0)]
    [InlineData(0, 4, ChartSelectionNavigation.Next, 1)]
    [InlineData(3, 4, ChartSelectionNavigation.Next, 3)]
    [InlineData(0, 4, ChartSelectionNavigation.Previous, 0)]
    [InlineData(2, 4, ChartSelectionNavigation.Previous, 1)]
    [InlineData(2, 4, ChartSelectionNavigation.First, 0)]
    [InlineData(0, 4, ChartSelectionNavigation.Last, 3)]
    [InlineData(0, 0, ChartSelectionNavigation.Next, -1)]
    public void Selection_state_navigation_returns_expected_index(
        int current,
        int count,
        ChartSelectionNavigation nav,
        int expected)
    {
        Assert.Equal(expected, ChartSelectionState.Move(current, count, nav));
    }

    [Fact]
    public void Curve_math_computes_catmull_rom_controls_and_tension_factor()
    {
        Assert.Equal(0.0, ChartCurveMath.ComputeSmoothTensionFactor(-1.0), precision: 10);
        Assert.Equal(1.0 / 6.0, ChartCurveMath.ComputeSmoothTensionFactor(1.0), precision: 10);
        Assert.Equal(1.0 / 3.0, ChartCurveMath.ComputeSmoothTensionFactor(5.0), precision: 10);
        Assert.Equal(1.0 / 6.0, ChartCurveMath.ComputeSmoothTensionFactor(double.NaN), precision: 10);

        CubicBezierControls controls = ChartCurveMath.ComputeCatmullRomControls(
            0, 0,
            10, 10,
            20, 0,
            30, 10);

        Assert.Equal(13.3333333333, controls.Control1X, precision: 8);
        Assert.Equal(10.0, controls.Control1Y, precision: 8);
        Assert.Equal(16.6666666667, controls.Control2X, precision: 8);
        Assert.Equal(0.0, controls.Control2Y, precision: 8);
    }

    [Fact]
    public void Curve_math_monotone_cubic_prevents_overshoot_on_step_and_flat_plateaus()
    {
        double[] xs = [0, 10, 20, 30, 40];
        double[] ys = [0, 0, 100, 100, 100];

        CubicBezierControls[] controls = ChartCurveMath.ComputeMonotoneBezierControls(xs, ys);
        Assert.Equal(4, controls.Length);

        // Flat segments [0,1] and [2,3], [3,4] must stay completely flat with zero vertical slope
        Assert.Equal(0.0, controls[0].Control1Y, precision: 10);
        Assert.Equal(0.0, controls[0].Control2Y, precision: 10);
        Assert.Equal(100.0, controls[2].Control1Y, precision: 10);
        Assert.Equal(100.0, controls[2].Control2Y, precision: 10);
        Assert.Equal(100.0, controls[3].Control1Y, precision: 10);
        Assert.Equal(100.0, controls[3].Control2Y, precision: 10);

        // Rising step segment [1,2] must never overshoot below 0 or above 100 at any t in [0, 1]
        for (int step = 0; step <= 20; step++)
        {
            double t = step / 20.0;
            (double evalX, double evalY) = ChartCurveMath.EvaluateCubicBezier(
                xs[1], ys[1],
                controls[1].Control1X, controls[1].Control1Y,
                controls[1].Control2X, controls[1].Control2Y,
                xs[2], ys[2],
                t);
            Assert.InRange(evalX, xs[1] - 1e-9, xs[2] + 1e-9);
            Assert.InRange(evalY, 0.0 - 1e-9, 100.0 + 1e-9);
        }

        // Verify zero-allocation ComputeMonotoneSlopes produces identical tangents
        var h = new double[xs.Length - 1];
        var d = new double[xs.Length - 1];
        var m = new double[xs.Length];
        ChartCurveMath.ComputeMonotoneSlopes(xs, ys, xs.Length, h, d, m);
        Assert.Equal(0.0, m[0], precision: 10);
        Assert.Equal(0.0, m[1], precision: 10);
        Assert.Equal(0.0, m[2], precision: 10);
        Assert.Equal(0.0, m[3], precision: 10);
        Assert.Equal(0.0, m[4], precision: 10);

        Assert.Empty(ChartCurveMath.ComputeMonotoneBezierControls([1.0], [2.0]));
    }

    [Fact]
    public void Curve_math_monotone_clamps_steep_tangents_within_fritsch_carlson_circle()
    {
        double[] xs = [0, 1, 2, 3];
        double[] ys = [0, 1, 100, 101];

        var h = new double[3];
        var d = new double[3];
        var m = new double[4];
        ChartCurveMath.ComputeMonotoneSlopes(xs, ys, 4, h, d, m);

        for (int k = 0; k < 3; k++)
        {
            double alpha = m[k] / d[k];
            double beta = m[k + 1] / d[k];
            Assert.True((alpha * alpha) + (beta * beta) <= 9.0 + 1e-9);
        }
    }

    [Fact]
    public void Plot_math_linear_and_logarithmic_mapping_round_trips_normal_and_inverted()
    {
        var bounds = new ChartPlotBounds(Left: 40, Top: 10, Width: 200, Height: 100);
        Assert.Equal(240, bounds.Right);
        Assert.Equal(110, bounds.Bottom);
        Assert.False(bounds.IsEmpty);
        Assert.True(bounds.Contains(40, 10));
        Assert.True(bounds.Contains(240, 110));
        Assert.False(bounds.Contains(39.9, 10));

        var linearScale = new ChartAxisScale(0, 100, [100, 50, 0]);
        double y25 = ChartPlotMath.MapLinear(25, linearScale, bounds, isInverted: false);
        Assert.Equal(85.0, y25, precision: 8);
        Assert.Equal(25.0, ChartPlotMath.UnmapLinear(y25, linearScale, bounds, isInverted: false), precision: 8);

        double y25Inv = ChartPlotMath.MapLinear(25, linearScale, bounds, isInverted: true);
        Assert.Equal(35.0, y25Inv, precision: 8);
        Assert.Equal(25.0, ChartPlotMath.UnmapLinear(y25Inv, linearScale, bounds, isInverted: true), precision: 8);

        var logScale = new ChartAxisScale(1, 1000, [1000, 100, 10, 1]);
        double yLog10 = ChartPlotMath.MapLogarithmic(10, logScale, bounds, isInverted: false);
        Assert.Equal(10 + (100.0 * 2.0 / 3.0), yLog10, precision: 8);
        Assert.Equal(10.0, ChartPlotMath.UnmapLogarithmic(yLog10, logScale, bounds, isInverted: false), precision: 8);

        double yLog100Inv = ChartPlotMath.MapLogarithmic(100, logScale, bounds, isInverted: true);
        Assert.Equal(10 + (100.0 * 2.0 / 3.0), yLog100Inv, precision: 8);
        Assert.Equal(100.0, ChartPlotMath.UnmapLogarithmic(yLog100Inv, logScale, bounds, isInverted: true), precision: 8);

        // Non-positive value clamps safely to minimum on log scale
        Assert.Equal(bounds.Bottom, ChartPlotMath.MapLogarithmic(-5, logScale, bounds, isInverted: false), precision: 8);
        Assert.Equal(1.0, ChartPlotMath.ClampLogarithmic(double.NaN, 1, 1000), precision: 8);
        Assert.Equal(100.0, ChartPlotMath.ClampLinear(250, 0, 100), precision: 8);
        Assert.True(double.IsNaN(ChartPlotMath.UnmapLinear(double.NaN, linearScale, bounds)));
        Assert.True(double.IsNaN(ChartPlotMath.UnmapLogarithmic(50, logScale, new ChartPlotBounds(0, 0, 100, 0))));
    }

    [Fact]
    public void Plot_math_viewport_category_mapping_and_hit_testing_work_normal_and_inverted()
    {
        Assert.Equal((0, 0), ChartPlotMath.ResolveViewport(0, 0, 1, 3));
        Assert.Equal((0, 10), ChartPlotMath.ResolveViewport(10, 0, 1, 3));
        Assert.Equal((2, 4), ChartPlotMath.ResolveViewport(10, 0.2, 0.6, 3));
        Assert.Equal((7, 3), ChartPlotMath.ResolveViewport(10, 0.9, 0.95, 3));

        var bounds = new ChartPlotBounds(Left: 50, Top: 10, Width: 200, Height: 100);
        double slotWidth = 50.0; // 4 visible slots starting at index 2

        double x2 = ChartPlotMath.MapCategoryCenterX(bounds, viewportStartIndex: 2, slotWidth, categoryIndex: 2, isInverted: false);
        Assert.Equal(75.0, x2, precision: 8);
        Assert.Equal(2.0, ChartPlotMath.UnmapCategoryX(bounds, 2, slotWidth, x2, isInverted: false), precision: 8);

        double x2Inv = ChartPlotMath.MapCategoryCenterX(bounds, viewportStartIndex: 2, slotWidth, categoryIndex: 2, isInverted: true);
        Assert.Equal(225.0, x2Inv, precision: 8);
        Assert.Equal(2.0, ChartPlotMath.UnmapCategoryX(bounds, 2, slotWidth, x2Inv, isInverted: true), precision: 8);

        Assert.Equal(3, ChartPlotMath.HitTestCategory(bounds, 125, 50, viewportStartIndex: 2, viewportCount: 4, slotWidth, itemCount: 10, isInverted: false));
        Assert.Equal(4, ChartPlotMath.HitTestCategory(bounds, 125, 50, viewportStartIndex: 2, viewportCount: 4, slotWidth, itemCount: 10, isInverted: true));
        Assert.Equal(-1, ChartPlotMath.HitTestCategory(bounds, 10, 50, viewportStartIndex: 2, viewportCount: 4, slotWidth, itemCount: 10, isInverted: false));
    }

    private sealed record CustomRule(double Value, string? Label) : IThresholdRule;
}
