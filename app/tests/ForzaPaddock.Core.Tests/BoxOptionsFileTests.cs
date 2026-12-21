using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using ForzaPaddock.Core.Presets;

namespace ForzaPaddock.Core.Tests;

/// <summary>Every option of the boxes written to the settings and read back (the review of 2026-12-19, after two pairs shared an order).</summary>
public sealed class BoxOptionsFileTests
{
    private static readonly FieldInfo[] Fields = typeof(BoxOptions).GetFields(BindingFlags.Public | BindingFlags.Instance)
        .Where(f => f.GetCustomAttribute<DataMemberAttribute>() != null).ToArray();

    /// <summary>The same options with every yes/no, number and text another than its default.</summary>
    private static BoxOptions Changed()
    {
        var options = new BoxOptions();
        foreach (var f in Fields)
        {
            var value = f.GetValue(options);
            if (value is bool yes) f.SetValue(options, !yes);
            else if (value is int n) f.SetValue(options, n + 1);
            else if (value is float x) f.SetValue(options, x + 0.5f);
            else if (value is double d) f.SetValue(options, d + 0.5);
            else if (f.FieldType == typeof(string)) f.SetValue(options, value + "~");
        }
        return options;
    }

    private static object? Plain(object? value) => value is Array a ? string.Join(",", a.Cast<object?>()) : value;

    [Fact]
    public void Every_option_has_an_order_of_its_own()
    {
        var shared = Fields.Select(f => (f.Name, f.GetCustomAttribute<DataMemberAttribute>()!.Order)).Where(x => x.Order >= 0)
            .GroupBy(x => x.Order).Where(g => g.Count() > 1).Select(g => g.Key + ": " + string.Join(", ", g.Select(x => x.Name)));
        Assert.Empty(shared);
    }

    [Fact]
    public void Every_option_comes_back_as_it_was_written()
    {
        var options = Changed();
        var back = Json.Read<BoxOptions>(Json.Write(options))!;
        Assert.True(Fields.Length > 70);
        Assert.Empty(Fields.Where(f => !Equals(Plain(f.GetValue(options)), Plain(f.GetValue(back)))).Select(f => f.Name));
    }

    [Fact]
    public void A_file_in_the_order_of_before_or_without_the_new_options_reads_the_same()
    {
        // As the build of 2026-12-19 wrote them: the races' two between the strip's.
        var back = Json.Read<BoxOptions>("{\"stripLeft\":true,\"stripBest\":false,\"racesTrack\":false,\"stripDelta\":false,\"racesConditions\":false,\"stripTotal\":true,\"races\":\"Focus\"}")!;
        Assert.Equal((false, false, false, false, true, true, "Focus"), (back.racesTrack, back.racesConditions, back.stripBest, back.stripDelta, back.stripTotal, back.stripLeft, back.races));
        var old = Json.Read<BoxOptions>("{\"races\":\"SideBySide\",\"racesCarPick\":false}")!;
        var fresh = new BoxOptions();
        var differ = Fields.Where(f => !Equals(Plain(f.GetValue(old)), Plain(f.GetValue(fresh)))).Select(f => f.Name);
        Assert.Equal(new[] { "races", "racesCarPick" }, differ.OrderBy(n => n, StringComparer.Ordinal));
    }
}
