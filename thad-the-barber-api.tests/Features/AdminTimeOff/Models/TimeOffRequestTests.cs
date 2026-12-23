using System.ComponentModel.DataAnnotations;
using ThadTheBarber.Api.Features.AdminTimeOff.Models;

namespace ThadTheBarber.Api.Tests.Features.AdminTimeOff.Models;

public sealed class TimeOffRequestTests
{
    private static readonly DateOnly day = new(2026, 10, 7);

    private static List<ValidationResult> Validate(TimeOffRequest request) =>
        [.. request.Validate(new ValidationContext(request))];

    [Fact]
    public void AWholeDayAndAPartOfADayAreBothFine()
    {
        Assert.Empty(Validate(new TimeOffRequest(day, day)));
        Assert.Empty(Validate(new TimeOffRequest(day, day.AddDays(30), new TimeOnly(9, 0), new TimeOnly(10, 30))));
    }

    [Fact]
    public void ARangeThatEndsBeforeItStartsIsRefused() =>
        Assert.Equal(["To"], Assert.Single(Validate(new TimeOffRequest(day, day.AddDays(-1)))).MemberNames);

    [Fact]
    public void ThirtyOneDaysIsTooMany() =>
        Assert.Equal(["To"], Assert.Single(Validate(new TimeOffRequest(day, day.AddDays(31)))).MemberNames);

    [Fact]
    public void OneTimeWithoutTheOtherIsRefused()
    {
        Assert.Single(Validate(new TimeOffRequest(day, day, new TimeOnly(9, 0), null)));
        Assert.Single(Validate(new TimeOffRequest(day, day, null, new TimeOnly(9, 0))));
    }

    [Theory]
    [InlineData(10, 0, 10, 0)]
    [InlineData(11, 0, 10, 0)]
    public void AnEndThatIsNotAfterTheStartIsRefused(int startHour, int startMinute, int endHour, int endMinute) =>
        Assert.Equal(["EndTime"], Assert.Single(Validate(new TimeOffRequest(day, day, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute)))).MemberNames);
}
