using Xunit;
using Travel.Application;
public class ValidationTests
{
    [Fact]
    public void Checks()
    {
        var validator = new PlaceValidator(); var p = new PlaceInput("大阪", "景點", EstimatedCost: 10, Currency: "JPY");
        Assert.True(validator.Validate(p).IsValid);
        Assert.False(validator.Validate(p with { Currency = null }).IsValid);
        Assert.False(validator.Validate(p with { MapUrl = "javascript:void(0)" }).IsValid);
        Assert.False(validator.Validate(p with { Latitude = 91 }).IsValid);
    }
}
