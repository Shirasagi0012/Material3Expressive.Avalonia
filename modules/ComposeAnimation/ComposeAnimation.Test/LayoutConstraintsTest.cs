using Avalonia;
using ComposeAnimation;

namespace ComposeAnimation.Test;

public class LayoutConstraintsTest
{
    [Fact]
    public void DefaultsAndFactories_DistinguishUnboundedAndFixedZero()
    {
        Assert.Equal(LayoutConstraints.Unbounded, new LayoutConstraints());
        Assert.Equal(LayoutConstraints.Fixed(default), default(LayoutConstraints));
        Assert.Equal(new Size(30, 40), LayoutConstraints.Fixed(new Size(30, 40)).MinSize);
        Assert.False(LayoutConstraints.AtMost(new Size(30, 40)).HasMinimum);
        Assert.True(LayoutConstraints.Fixed(new Size(30, 40)).HasFixedWidth);
    }

    [Theory]
    [InlineData(-1, 100, 0, 100)]
    [InlineData(double.NaN, 100, 0, 100)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity, 0, 100)]
    [InlineData(101, 100, 0, 100)]
    [InlineData(0, double.NaN, 0, 100)]
    [InlineData(0, -1, 0, 100)]
    [InlineData(0, 100, -1, 100)]
    [InlineData(0, 100, 0, double.NegativeInfinity)]
    public void RejectsInvalidRanges(double minW, double maxW, double minH, double maxH)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new LayoutConstraints(minW, maxW, minH, maxH));

    [Fact]
    public void DeflateAndOffset_PreserveUnboundedAxesAndClampAtZero()
    {
        var constraints = new LayoutConstraints(100, 300, 80, double.PositiveInfinity);
        Assert.Equal(new LayoutConstraints(70, 270, 10, double.PositiveInfinity),
            constraints.Deflate(new Thickness(10, 30, 20, 40)));
        Assert.Equal(new LayoutConstraints(0, 0, 0, double.PositiveInfinity), constraints.Offset(-400, -400));
        Assert.Equal(new LayoutConstraints(120, 320, 100, double.PositiveInfinity), constraints.Offset(20, 20));
        Assert.Throws<ArgumentOutOfRangeException>(() => constraints.Offset(double.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LayoutConstraints.Fixed(new Size(double.MaxValue, 10)).Offset(double.MaxValue, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LayoutConstraints.Fixed(new Size(double.PositiveInfinity, 10)));
    }

    [Fact]
    public void Constrain_FitsPreferencesInsideIncomingRanges()
    {
        var incoming = new LayoutConstraints(100, 200, 50, 150);
        Assert.Equal(new Size(100, 150), incoming.Constrain(new Size(20, 300)));
        Assert.Equal(new LayoutConstraints(200, 200, 50, 150),
            incoming.Constrain(new LayoutConstraints(300, 400, 10, 500)));
        Assert.Equal(new LayoutConstraints(0, 200, 0, 150), incoming.Loosen());
        Assert.Throws<ArgumentException>(() => incoming.Constrain(new Size(double.NaN, 0)));
    }
}
