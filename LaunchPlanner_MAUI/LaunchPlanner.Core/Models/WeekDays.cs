namespace LaunchPlanner.Core.Models;

// Giorni scelti per il periodo personalizzato. È un valore, non una raccolta:
// due eventi con gli stessi giorni restano uguali (l'editor ritrova le righe per uguaglianza).
[Flags]
public enum WeekDays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
}

public static class WeekDaysExtensions
{
    // Da lunedì a domenica: l'ordine del modulo e del file
    public static IReadOnlyList<WeekDays> InOrder { get; } =
    [
        WeekDays.Monday, WeekDays.Tuesday, WeekDays.Wednesday, WeekDays.Thursday,
        WeekDays.Friday, WeekDays.Saturday, WeekDays.Sunday,
    ];

    public static WeekDays ToWeekDay(this DayOfWeek day)
        => day == DayOfWeek.Sunday ? WeekDays.Sunday : (WeekDays)(1 << ((int)day - 1));

    // Solo per un giorno singolo, come quelli di InOrder
    public static DayOfWeek ToDayOfWeek(this WeekDays day)
        => day == WeekDays.Sunday ? DayOfWeek.Sunday : (DayOfWeek)(System.Numerics.BitOperations.Log2((uint)day) + 1);

    public static bool Includes(this WeekDays days, DayOfWeek day) => (days & day.ToWeekDay()) != 0;
}
