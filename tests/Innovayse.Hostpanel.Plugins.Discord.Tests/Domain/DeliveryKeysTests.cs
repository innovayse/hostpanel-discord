using Innovayse.Hostpanel.Plugins.Discord.Domain;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Domain;

/// <summary>The store keys of a delivery.</summary>
public sealed class DeliveryKeysTests
{
    /// <summary>A key is stable, differs per event and per webhook, and holds neither.</summary>
    [Fact]
    public void Keys_AreStableAndSeparateAndOpaque()
    {
        var done = DeliveryKeys.Done("evt-1", "223704706495545344");

        Assert.Equal(done, DeliveryKeys.Done("evt-1", "223704706495545344"));
        Assert.NotEqual(done, DeliveryKeys.Done("evt-2", "223704706495545344"));
        Assert.NotEqual(done, DeliveryKeys.Done("evt-1", "223704706495545345"));
        Assert.NotEqual(done, DeliveryKeys.Lock("evt-1", "223704706495545344"));
        Assert.DoesNotContain("evt-1", done, StringComparison.Ordinal);
        Assert.Matches("^done:[0-9a-f]{40}$", done);
    }
}
