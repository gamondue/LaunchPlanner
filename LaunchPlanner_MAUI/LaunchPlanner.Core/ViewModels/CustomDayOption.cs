using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LaunchPlanner.Core.Models;
using LaunchPlanner.Core.Resources;

namespace LaunchPlanner.Core.ViewModels;

// Una casella dei giorni del periodo personalizzato
public sealed partial class CustomDayOption(WeekDays day) : ObservableObject
{
    public WeekDays Day { get; } = day;

    // Nome breve del giorno nella lingua dell'interfaccia ("lun", "Mon")
    public string Caption => ShortName(Day);

    public event Action<CustomDayOption>? Toggled;

    [ObservableProperty]
    public partial bool IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool value) => Toggled?.Invoke(this);

    public static string ShortName(WeekDays day)
        => (Strings.Culture ?? CultureInfo.CurrentUICulture).DateTimeFormat.GetAbbreviatedDayName(day.ToDayOfWeek());
}
