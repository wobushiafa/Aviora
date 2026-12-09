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

    private sealed record CustomRule(double Value, string? Label) : IThresholdRule;
}
