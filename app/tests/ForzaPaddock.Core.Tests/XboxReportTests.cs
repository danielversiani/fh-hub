using ForzaPaddock.Core.Pad;

namespace ForzaPaddock.Core.Tests;

/// <summary>The Xbox controller's rumble report, its links and its pace (ADR-0034).</summary>
public class XboxReportTests
{
    private const string AdapterPath = @"\\?\hid#vid_045e&pid_0b00&ig_00#8&2b5c3a1&0&0000#{ec87f1e3-c13b-4100-b5f7-8b84d54260cb}";
    private const string CablePath = @"\\?\hid#vid_045e&pid_02ff&ig_00#9&1f2e3d4c&0&0000#{ec87f1e3-c13b-4100-b5f7-8b84d54260cb}";
    private const string BlePath = @"\\?\hid#{00001812-0000-1000-8000-00805f9b34fb}&dev&vid_045e&pid_0b22&rev_0517&aabbccddeeff&ig_00#a&1234abcd&0&0000#{ec87f1e3-c13b-4100-b5f7-8b84d54260cb}";
    private const string ClassicBtPath = @"\\?\hid#{00001124-0000-1000-8000-00805f9b34fb}_vid&0002045e_pid&0b13&col01#8&3c4d5e6f&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}";
    private const string ThirdPartyPath = @"\\?\hid#vid_0e6f&pid_02a4&ig_00#7&11aa22bb&0&0000#{ec87f1e3-c13b-4100-b5f7-8b84d54260cb}";

    [Fact]
    public void TheReportCarriesTheFourMotorsInItsOrder()
    {
        // The left grip 0.5, the right grip 0.2, the left trigger 0.8, the right trigger 1.
        var r = XboxReport.Build(new XboxMotors(0.5f, 0.2f, 0.8f, 1f));
        Assert.Equal(new byte[] { 0x03, 0x0F, 80, 100, 50, 20, XboxReport.Duration, 0, 0 }, r);
    }

    [Fact]
    public void OffKeepsTheMaskAndNeverRepeats()
    {
        var off = XboxReport.Build(XboxMotors.Off);
        Assert.Equal(new byte[] { 0x03, 0x0F, 0, 0, 0, 0, XboxReport.Duration, 0, 0 }, off);
        foreach (var m in new[] { XboxMotors.Off, new XboxMotors(1f, 0f, 0f, 0f), new XboxMotors(0f, 0f, 0f, 0.3f) })
        {
            var r = XboxReport.Build(m, XboxReport.LongLength);
            Assert.Equal(XboxReport.AllMotors, r[1]);
            // The duration is finite (0.5 s at most), with no delay and no repeat.
            Assert.InRange(r[6], 1, 50);
            Assert.Equal(0, r[7]);
            Assert.Equal(0, r[8]);
        }
        Assert.Equal(500, XboxReport.DurationMs);
    }

    [Fact]
    public void TheLongFormIsPaddedWithZerosAndABufferIsReused()
    {
        var into = new byte[XboxReport.LongLength];
        for (var i = 0; i < into.Length; i++) into[i] = 0xEE;
        var r = XboxReport.Build(new XboxMotors(0f, 1f, 0f, 0f), XboxReport.LongLength, into);
        Assert.Same(into, r);
        Assert.Equal(new byte[] { 0x03, 0x0F, 0, 0, 0, 100, XboxReport.Duration, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, r);
        Assert.Throws<ArgumentOutOfRangeException>(() => XboxReport.Build(XboxMotors.Off, 8));
        Assert.Throws<ArgumentException>(() => XboxReport.Build(XboxMotors.Off, 9, new byte[16]));
    }

    [Fact]
    public void LevelsAreClampedToTheReportsRange()
    {
        Assert.Equal(0, XboxReport.Level(0f));
        Assert.Equal(50, XboxReport.Level(0.5f));
        Assert.Equal(100, XboxReport.Level(1f));
        Assert.Equal(100, XboxReport.Level(1.3f));
        Assert.Equal(0, XboxReport.Level(-1f));
        Assert.Equal(0, XboxReport.Level(float.NaN));
        // The motors' 2% steps land on whole numbers.
        for (var step = 0; step <= 50; step++)
            Assert.Equal(step * 2, XboxReport.Level(new XboxMotors(step / 50f, 0f, 0f, 0f).LeftMotor));
        Assert.Equal(0, XboxReport.XInputLevel(0f));
        Assert.Equal(32768, XboxReport.XInputLevel(0.5f));
        Assert.Equal(65535, XboxReport.XInputLevel(1f));
        Assert.Equal(65535, XboxReport.XInputLevel(2f));
        Assert.Equal(0, XboxReport.XInputLevel(float.NaN));
    }

    [Fact]
    public void TheLinkComesFromTheDevicePath()
    {
        Assert.Equal(XboxLink.CableOrAdapter, XboxReport.LinkFromDevicePath(AdapterPath));
        Assert.Equal(XboxLink.CableOrAdapter, XboxReport.LinkFromDevicePath(CablePath));
        Assert.Equal(XboxLink.Bluetooth, XboxReport.LinkFromDevicePath(BlePath));
        Assert.Equal(XboxLink.Bluetooth, XboxReport.LinkFromDevicePath(ClassicBtPath));
        Assert.Equal(XboxLink.CableOrAdapter, XboxReport.LinkFromDevicePath(ThirdPartyPath));
        Assert.Equal(XboxLink.Unknown, XboxReport.LinkFromDevicePath(""));
        Assert.Equal(XboxLink.Unknown, XboxReport.LinkFromDevicePath(null));

        // Windows.Gaming.Input's "wireless" tells the adapter from the cable; Bluetooth stays.
        Assert.Equal(XboxLink.Adapter, XboxReport.Refine(XboxLink.CableOrAdapter, true));
        Assert.Equal(XboxLink.Cable, XboxReport.Refine(XboxLink.CableOrAdapter, false));
        Assert.Equal(XboxLink.CableOrAdapter, XboxReport.Refine(XboxLink.CableOrAdapter, null));
        Assert.Equal(XboxLink.Bluetooth, XboxReport.Refine(XboxLink.Bluetooth, false));
    }

    [Fact]
    public void TheIdsComeFromTheDevicePath()
    {
        Assert.Equal((0x045E, 0x0B00), Ids(AdapterPath));
        Assert.Equal((0x045E, 0x02FF), Ids(CablePath));
        Assert.Equal((0x045E, 0x0B22), Ids(BlePath));
        Assert.Equal((0x045E, 0x0B13), Ids(ClassicBtPath));
        Assert.Equal((0x0E6F, 0x02A4), Ids(ThirdPartyPath));
        Assert.False(XboxReport.TryVendorProduct(@"\\?\root#system#0001", out _, out _));
        Assert.False(XboxReport.TryVendorProduct(null, out _, out _));
    }

    private static (int vendor, int product) Ids(string path)
    {
        Assert.True(XboxReport.TryVendorProduct(path, out var vendor, out var product));
        return (vendor, product);
    }

    [Fact]
    public void TheResendFollowsTheLink()
    {
        Assert.Equal(1, XboxReport.ResendMs(XboxLink.Adapter));
        Assert.Equal(1, XboxReport.ResendMs(XboxLink.Cable));
        Assert.Equal(1, XboxReport.ResendMs(XboxLink.CableOrAdapter));
        Assert.Equal(3, XboxReport.ResendMs(XboxLink.Bluetooth));
        Assert.Equal(3, XboxReport.ResendMs(XboxLink.Unknown));
    }

    [Fact]
    public void ThePathsGoInOrderAndXInputNeverMixesWithTheReport()
    {
        Assert.Equal(XboxPath.Report, XboxReport.FirstPath(true, true));
        Assert.Equal(XboxPath.HidReport, XboxReport.FirstPath(false, true));
        Assert.Equal(XboxPath.XInput, XboxReport.FirstPath(false, false));
        Assert.Equal(XboxPath.HidReport, XboxReport.NextPath(XboxPath.Report, true));
        Assert.Equal(XboxPath.XInput, XboxReport.NextPath(XboxPath.Report, false));
        Assert.Equal(XboxPath.XInput, XboxReport.NextPath(XboxPath.HidReport, true));
        Assert.Equal(XboxPath.None, XboxReport.NextPath(XboxPath.XInput, true));

        // One controller on the report keeps XInput away from all of them.
        Assert.False(XboxReport.UseXInput(new[] { XboxPath.XInput, XboxPath.Report }));
        Assert.False(XboxReport.UseXInput(new[] { XboxPath.HidReport }));
        Assert.True(XboxReport.UseXInput(new[] { XboxPath.XInput, XboxPath.None }));
        Assert.True(XboxReport.UseXInput(Array.Empty<XboxPath>()));

        Assert.Equal(XboxPath.Report, XboxReport.Best(new[] { XboxPath.HidReport, XboxPath.Report }));
        Assert.Equal(XboxPath.HidReport, XboxReport.Best(new[] { XboxPath.None, XboxPath.HidReport }));
        Assert.Equal(XboxPath.XInput, XboxReport.Best(new[] { XboxPath.XInput }));
        Assert.Equal(XboxPath.None, XboxReport.Best(Array.Empty<XboxPath>()));
    }

    [Fact]
    public void OnlyALastingRunOfErrorsOrAWrongFormLeavesAWay()
    {
        // Ten failures at a 1 ms resend are 10 ms: a hiccup, not a refusal.
        Assert.False(XboxReport.MoveOnAfter(10, 10));
        Assert.False(XboxReport.MoveOnAfter(9, 5000));
        Assert.True(XboxReport.MoveOnAfter(10, 1000));
        Assert.True(XboxReport.MoveOnAfter(400, 1200));

        // Errors that say the device does not take this form.
        foreach (var e in new[] { 1, 24, 50, 87, 122, 1784 }) Assert.True(XboxReport.WrongForm(e));
        // Gone, timed out, device busy or a general failure: the same form is tried again.
        foreach (var e in new[] { 0, 5, 21, 31, 1167, 1460 }) Assert.False(XboxReport.WrongForm(e));
    }

    [Fact]
    public void NothingIsDueBeforeTheFirstChange()
    {
        var pacer = new XboxPacer(1);
        Assert.True(pacer.Idle);
        Assert.False(pacer.IsDue(1_000_000));
        // Zero when everything is already zero is no change: nothing is written when the app opens.
        Assert.False(pacer.Want(XboxMotors.Off, 0));
        Assert.True(pacer.Idle);
    }

    [Fact]
    public void AChangeGoesAtOnceAndThenEveryResend()
    {
        var pacer = new XboxPacer(3);
        var on = new XboxMotors(0f, 0f, 0.6f, 0f);
        Assert.True(pacer.Want(on, 100));
        Assert.True(pacer.IsDue(100));
        Assert.Equal(100, pacer.NextDue);
        pacer.Wrote(true, 100);
        Assert.Equal(on, pacer.Written);
        // The keep-alive: the same motors every 3 ms, even with no change.
        Assert.False(pacer.IsDue(102));
        Assert.Equal(103, pacer.NextDue);
        Assert.False(pacer.Want(on, 102));
        Assert.Equal(103, pacer.NextDue);
        pacer.Wrote(true, 103);
        Assert.Equal(106, pacer.NextDue);
        // A change does not wait for the keep-alive.
        var more = new XboxMotors(0f, 0f, 0.8f, 0f);
        Assert.True(pacer.Want(more, 104));
        Assert.True(pacer.IsDue(104));
        Assert.Equal(more, pacer.Wanted);
        pacer.ResendMs = 0;
        Assert.Equal(1, pacer.ResendMs);
    }

    [Fact]
    public void ZeroGoesThreeTimesThenSilence()
    {
        var pacer = new XboxPacer(1);
        pacer.Want(new XboxMotors(1f, 1f, 1f, 1f), 0);
        pacer.Wrote(true, 0);
        pacer.Want(XboxMotors.Off, 5);
        var zeros = 0;
        for (long t = 5; t < 100; t++)
        {
            if (!pacer.IsDue(t)) continue;
            zeros++;
            pacer.Wrote(true, t);
        }
        Assert.Equal(XboxPacer.ZeroRepeats, zeros);
        Assert.True(pacer.Idle);
        Assert.Equal(XboxMotors.Off, pacer.Written);
        // Staying zero sends nothing more; the stop button forces the zeros again.
        Assert.False(pacer.Want(XboxMotors.Off, 200));
        Assert.True(pacer.Idle);
        pacer.Force(XboxMotors.Off, 300);
        Assert.True(pacer.IsDue(300));
    }

    [Fact]
    public void AFailedWriteIsTriedAgainWhenTheNextOneIsDue()
    {
        var pacer = new XboxPacer(3);
        var on = new XboxMotors(0.4f, 0f, 0f, 0f);
        pacer.Want(on, 10);
        pacer.Wrote(false, 10);
        Assert.Equal(XboxMotors.Off, pacer.Written);
        Assert.Equal(13, pacer.NextDue);
        pacer.Wrote(true, 13);
        Assert.Equal(on, pacer.Written);

        // A failed zero does not count among the three.
        pacer.Want(XboxMotors.Off, 20);
        pacer.Wrote(false, 20);
        pacer.Wrote(true, 23);
        pacer.Wrote(true, 26);
        Assert.False(pacer.Idle);
        pacer.Wrote(true, 29);
        Assert.True(pacer.Idle);
    }
}
