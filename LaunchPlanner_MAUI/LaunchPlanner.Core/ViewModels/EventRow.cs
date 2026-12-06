using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using LaunchPlanner.Core.Models;
using LaunchPlanner.Core.Resources;
using LaunchPlanner.Core.Services;

namespace LaunchPlanner.Core.ViewModels;

public sealed class EventRow(ScheduledEvent ev, IEventIconProvider? icons = null) : ObservableObject
{
    private const string GeneralDateFormat = "G"; // data e ora nel formato dell'utente
    private static readonly DateTime OpenEndedFinish = new(9999, 12, 31, 23, 59, 59);

    // Solo per i cambi fatti dalla casella della riga, non per quelli che arrivano dal modulo
    public event Action<EventRow, ScheduledEvent>? EnabledToggled;

    public ScheduledEvent Event
    {
        get => ev;
        set
        {
            ev = value;
            OnPropertyChanged(string.Empty);
        }
    }

    public bool IsEnabled
    {
        get => ev.Enabled;
        set
        {
            if (value == ev.Enabled)
                return;

            var before = ev;
            Event = ev with { Enabled = value };
            EnabledToggled?.Invoke(this, before);
        }
    }

    // Letta a ogni aggiornamento della riga: segue i cambi dell'URL fatti dal modulo
    public byte[]? Icon => icons?.GetIconPng(ev.Url);

    public string Start => ev.Start.ToString(GeneralDateFormat, CultureInfo.CurrentCulture);
    public string Finish => ev.Finish == OpenEndedFinish ? "" : ev.Finish.ToString(GeneralDateFormat, CultureInfo.CurrentCulture);
    public string Duration => ev.Duration.ToString("c", CultureInfo.InvariantCulture);
    public string Period => PeriodOption.All.First(option => option.Period == ev.Period).Caption + CustomDetails;

    // "personalizzato (lun gio)" oppure "personalizzato (ogni 1.02:00:00)"
    private string CustomDetails
    {
        get
        {
            if (ev.Period != Periodicity.Custom)
                return "";
            if (ev.CustomDays != WeekDays.None)
                return $" ({string.Join(' ', WeekDaysExtensions.InOrder.Where(day => ev.CustomDays.HasFlag(day)).Select(CustomDayOption.ShortName))})";
            if (ev.CustomInterval > TimeSpan.Zero)
                return $" ({string.Format(Strings.EventRow_CustomEvery, ev.CustomInterval.ToString("c", CultureInfo.InvariantCulture))})";
            return "";
        }
    }

    // Testo "Abilitato: Sì/No": si aggiorna insieme alla casella, perché cambia l'evento
    public string Enabled => ev.Enabled ? Strings.Common_Yes : Strings.Common_No;
    public string Description => ev.Description;
    public string Url => ev.Url;
}
