namespace Chlaemmerli.Content;

/// <summary>Verkleidung der Büroklammer, je nach Jahreszeit.</summary>
public enum Costume
{
    None,
    /// <summary>1.–30. Dezember: rote Zipfelmütze und Lichterkette um den Kopf.</summary>
    Christmas,
    /// <summary>31. Dezember – 2. Januar: Partyhut und Konfetti.</summary>
    NewYear,
    /// <summary>Palmsonntag bis Ostermontag: Hasenohren.</summary>
    Easter,
    /// <summary>25.–31. Oktober: Hexenhut und Kürbis.</summary>
    Halloween
}

public static class Seasons
{
    public static Costume For(DateOnly date)
    {
        var (month, day) = (date.Month, date.Day);
        if ((month == 12 && day == 31) || (month == 1 && day <= 2))
            return Costume.NewYear;
        if (month == 12)
            return Costume.Christmas;
        var easter = EasterSunday(date.Year);
        if (date >= easter.AddDays(-7) && date <= easter.AddDays(1))
            return Costume.Easter;
        if (month == 10 && day >= 25)
            return Costume.Halloween;
        return Costume.None;
    }

    /// <summary>Ostersonntag im gregorianischen Kalender (Algorithmus von Meeus/Jones/Butcher).</summary>
    public static DateOnly EasterSunday(int year)
    {
        var a = year % 19;
        var b = year / 100;
        var c = year % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var month = (h + l - 7 * m + 114) / 31;
        var day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(year, month, day);
    }
}
