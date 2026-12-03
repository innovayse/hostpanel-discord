using Innovayse.Hostpanel.Plugins.Discord.Domain;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests.Domain;

/// <summary>The rules of the name a message is posted under.</summary>
public sealed class WebhookUsernameTests
{
    /// <summary>An ordinary name is accepted.</summary>
    [Fact]
    public void IsValid_OrdinaryName_IsAccepted()
    {
        Assert.True(WebhookUsername.IsValid("Hostpanel alerts"));
    }

    /// <summary>An empty or long name, or one with a word Discord refuses, is refused.</summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("My Discord bot")]
    [InlineData("CLYDE")]
    [InlineData("tab\tname")]
    public void IsValid_RefusedName_IsRefused(string name)
    {
        Assert.False(WebhookUsername.IsValid(name));
    }

    /// <summary>A name of 81 characters is refused.</summary>
    [Fact]
    public void IsValid_TooLong_IsRefused()
    {
        Assert.False(WebhookUsername.IsValid(new string('a', WebhookUsername.MaxLength + 1)));
    }
}
