using RoosterControl.Application;
using Xunit;

namespace RoosterControl.Tests;

public sealed class RoosterStartupKeyTests
{
    [Theory]
    [InlineData("cockwhite")]
    [InlineData("cockbrown")]
    [InlineData("cockblue")]
    [InlineData("cockvoid")]
    [InlineData("cockgold")]
    public void DefaultProviderKeysAreOnlyRequiredWhenProviderIsInstalled(string key)
    {
        Assert.False(RoosterCoordinator.IsRequiredFarmAnimalKey(key, mearaInstalled: false));
        Assert.True(RoosterCoordinator.IsRequiredFarmAnimalKey(key, mearaInstalled: true));
    }

    [Fact]
    public void MissingExplicitCustomKeyStillFailsValidation()
        => Assert.True(RoosterCoordinator.IsRequiredFarmAnimalKey("custom-rooster", mearaInstalled: false));
}
