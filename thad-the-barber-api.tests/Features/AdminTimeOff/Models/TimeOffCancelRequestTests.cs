using System.ComponentModel.DataAnnotations;
using ThadTheBarber.Api.Features.AdminTimeOff.Models;

namespace ThadTheBarber.Api.Tests.Features.AdminTimeOff.Models;

public sealed class TimeOffCancelRequestTests
{
    private static List<ValidationResult> Validate(TimeOffCancelRequest request) =>
        [.. request.Validate(new ValidationContext(request))];

    private static List<string> Ids(int count) => [.. Enumerable.Range(1, count).Select(number => $"bk_{number}")];

    [Theory]
    [InlineData(1)]
    [InlineData(TimeOffCancelRequest.MaxBookingIds)]
    public void OneIdUpToAMonthOfTimesIsFine(int count) =>
        Assert.Empty(Validate(new TimeOffCancelRequest(Ids(count))));

    [Fact]
    public void ThereMustBeAnIdAndNotTooMany()
    {
        Assert.Single(Validate(new TimeOffCancelRequest([])));
        Assert.Single(Validate(new TimeOffCancelRequest(Ids(TimeOffCancelRequest.MaxBookingIds + 1))));
    }

    [Fact]
    public void ABlankIdIsRefused() =>
        Assert.Single(Validate(new TimeOffCancelRequest(["bk_1", " "])));
}
