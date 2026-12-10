using Chlaemmerli.Content;

namespace Chlaemmerli.Tests;

public class SeasonTests
{
    [Theory]
    [InlineData(2024, 3, 31)]
    [InlineData(2025, 4, 20)]
    [InlineData(2026, 4, 5)]
    [InlineData(2027, 3, 28)]
    [InlineData(2038, 4, 25)]
    public void EasterSunday_IsCorrect(int year, int month, int day) =>
        Assert.Equal(new DateOnly(year, month, day), Seasons.EasterSunday(year));

    [Theory]
    [InlineData("2026-11-30", Costume.None)]
    [InlineData("2026-12-01", Costume.Christmas)]
    [InlineData("2026-12-24", Costume.Christmas)]
    [InlineData("2026-12-30", Costume.Christmas)]
    [InlineData("2026-12-31", Costume.NewYear)]
    [InlineData("2027-01-02", Costume.NewYear)]
    [InlineData("2027-01-03", Costume.None)]
    [InlineData("2026-03-28", Costume.None)]
    [InlineData("2026-03-29", Costume.Easter)] // Palmsonntag
    [InlineData("2026-04-06", Costume.Easter)] // Ostermontag
    [InlineData("2026-04-07", Costume.None)]
    [InlineData("2026-10-24", Costume.None)]
    [InlineData("2026-10-31", Costume.Halloween)]
    [InlineData("2026-08-01", Costume.None)]
    public void For_PicksTheCostume(string date, Costume expected) =>
        Assert.Equal(expected, Seasons.For(DateOnly.Parse(date, System.Globalization.CultureInfo.InvariantCulture)));
}
