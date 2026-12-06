using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LaunchPlanner.Core.Models;
using LaunchPlanner.Core.Resources;
using LaunchPlanner.Core.Services;

namespace LaunchPlanner.Core.ViewModels;

public sealed partial class EventsViewModel : ObservableObject
{
    private const string TimeFormat = "HH:mm:ss";
    private static readonly DateTime OpenEndedFinish = new(9999, 12, 31, 23, 59, 59);
    private const int MaximumDurationField = 9999; // i valori enormi non stanno in un TimeSpan

    private readonly EventStore store;
    private readonly IEventLauncher launcher;
    private readonly IBackgroundScheduler background;
    private readonly IShellActions shell;
    private readonly ActivityLog log;
    private readonly IEventIconProvider icons;
    private bool isLoadingForm;
    private RowSnapshot? snapshot;

    // La riga in modifica com'era quando è stata selezionata (o salvata l'ultima volta)
    private sealed record RowSnapshot(EventRow Row, ScheduledEvent Event, bool HadUnsavedChanges);

    public EventsViewModel(
        EventStore store, IEventLauncher launcher, IBackgroundScheduler background,
        IShellActions shell, ActivityLog log, IEventIconProvider icons)
    {
        this.store = store;
        this.launcher = launcher;
        this.background = background;
        this.shell = shell;
        this.log = log;
        this.icons = icons;
        foreach (var day in CustomDays)
            day.Toggled += OnCustomDayToggled;
        store.Changed += Refresh;
        store.UnsavedChangesChanged += () => OnPropertyChanged(nameof(HasUnsavedChanges));
        Refresh();
        PrepareNewEventForm();
    }

    public ObservableCollection<EventRow> Rows { get; } = [];

    // Il pulsante Salva lo mostra finché le modifiche non sono scritte sul file
    public bool HasUnsavedChanges => store.HasUnsavedChanges;

    public IReadOnlyList<PeriodOption> Periods => PeriodOption.All;
    public IReadOnlyList<NowOffsetUnit> NowOffsetUnits => NowOffsetUnit.All;

    [ObservableProperty]
    public partial EventRow? SelectedRow { get; set; }

    [ObservableProperty]
    public partial DateTime? StartDate { get; set; }

    [ObservableProperty]
    public partial string StartTime { get; set; } = "";

    [ObservableProperty]
    public partial DateTime? FinishDate { get; set; }

    [ObservableProperty]
    public partial string FinishTime { get; set; } = "";

    [ObservableProperty]
    public partial string NowOffsetValue { get; set; } = "0";

    [ObservableProperty]
    public partial NowOffsetUnit? SelectedNowOffsetUnit { get; set; }

    [ObservableProperty]
    public partial string DurationDays { get; set; } = "0";

    [ObservableProperty]
    public partial string DurationHours { get; set; } = "0";

    [ObservableProperty]
    public partial string DurationMinutes { get; set; } = "0";

    [ObservableProperty]
    public partial string DurationSeconds { get; set; } = "0";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomPeriod))]
    public partial PeriodOption? SelectedPeriod { get; set; }

    // I controlli del periodo personalizzato si vedono solo quando servono
    public bool IsCustomPeriod => SelectedPeriod?.Period == Periodicity.Custom;

    // Periodo personalizzato: giorni della settimana oppure intervallo, mai entrambi
    public IReadOnlyList<CustomDayOption> CustomDays { get; } =
        [.. WeekDaysExtensions.InOrder.Select(day => new CustomDayOption(day))];

    [ObservableProperty]
    public partial string CustomIntervalDays { get; set; } = "0";

    [ObservableProperty]
    public partial string CustomIntervalHours { get; set; } = "0";

    [ObservableProperty]
    public partial string CustomIntervalMinutes { get; set; } = "0";

    [ObservableProperty]
    public partial string CustomIntervalSeconds { get; set; } = "0";

    [ObservableProperty]
    public partial string Description { get; set; } = "";

    [ObservableProperty]
    public partial string Url { get; set; } = "";

    [ObservableProperty]
    public partial bool IsEventEnabled { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsMessageError))]
    public partial string Message { get; set; } = "";

    // La riga di stato contiene solo errori e avvisi: se c'è un testo, va in rosso e in grassetto
    public bool IsMessageError => Message.Length > 0;

    public void Refresh()
    {
        snapshot = null; // le righe vengono ricreate: non c'è più niente da ripristinare
        SelectedRow = null;
        Rows.Clear();
        foreach (var ev in store.Events
                     .OrderBy(ev => ev.Start.TimeOfDay)
                     .ThenBy(ev => ev.Start)
                     .ThenBy(ev => ev.Description, StringComparer.CurrentCulture))
        {
            var row = new EventRow(ev, icons);
            row.EnabledToggled += (toggledRow, before) => OnRowEnabledToggled(toggledRow, before);
            Rows.Add(row);
        }
    }

    // La casella della riga vale come una modifica del modulo: subito in memoria, sul file con Salva
    private void OnRowEnabledToggled(EventRow row, ScheduledEvent before)
    {
        var index = StoreIndexOf(before);
        if (index < 0)
            return;

        store.Update(index, row.Event);
        SortRows();
        // La casella di un'altra riga è una modifica a sé: resta da salvare anche dopo un ripristino
        if (snapshot is not null && snapshot.Row != row)
            snapshot = snapshot with { HadUnsavedChanges = true };
        if (row != SelectedRow)
            return;

        isLoadingForm = true;
        IsEventEnabled = row.Event.Enabled;
        isLoadingForm = false;
    }

    partial void OnSelectedRowChanged(EventRow? value)
    {
        if (value is null)
            return;

        if (snapshot?.Row != value)
        {
            RevertUnsavedRow();
            snapshot = new RowSnapshot(value, value.Event, store.HasUnsavedChanges);
        }
        FillForm(value.Event);
    }

    // Lasciare una riga senza salvare ne annulla le modifiche
    private void RevertUnsavedRow()
    {
        if (snapshot is not { } previous)
            return;

        snapshot = null;
        var index = StoreIndexOf(previous.Row.Event);
        if (index < 0)
            return;

        store.Revert(index, previous.Event, previous.HadUnsavedChanges);
        previous.Row.Event = previous.Event;
        SortRows();
    }

    partial void OnStartDateChanged(DateTime? value) => ApplyForm();
    partial void OnStartTimeChanged(string value) => ApplyForm();
    partial void OnFinishDateChanged(DateTime? value) => ApplyForm();
    partial void OnFinishTimeChanged(string value) => ApplyForm();
    partial void OnDurationDaysChanged(string value) => ApplyForm();
    partial void OnDurationHoursChanged(string value) => ApplyForm();
    partial void OnDurationMinutesChanged(string value) => ApplyForm();
    partial void OnDurationSecondsChanged(string value) => ApplyForm();

    partial void OnSelectedPeriodChanged(PeriodOption? value)
    {
        // Il selettore di una pagina sostituita può azzerarsi: la riga selezionata ha sempre un periodo
        if (value is null && SelectedRow is not null)
            SelectedPeriod = PeriodOption.All.First(option => option.Period == SelectedRow.Event.Period);
        else
            ApplyForm();
    }

    partial void OnCustomIntervalDaysChanged(string value) => OnCustomIntervalChanged(value);
    partial void OnCustomIntervalHoursChanged(string value) => OnCustomIntervalChanged(value);
    partial void OnCustomIntervalMinutesChanged(string value) => OnCustomIntervalChanged(value);
    partial void OnCustomIntervalSecondsChanged(string value) => OnCustomIntervalChanged(value);

    // Un intervallo diverso da zero toglie i giorni scelti
    private void OnCustomIntervalChanged(string value)
    {
        if (!isLoadingForm && Number(value) != 0)
            WithoutApplying(() =>
            {
                foreach (var day in CustomDays)
                    day.IsChecked = false;
            });
        ApplyForm();
    }

    // Un giorno scelto azzera l'intervallo
    private void OnCustomDayToggled(CustomDayOption day)
    {
        if (!isLoadingForm && day.IsChecked)
            WithoutApplying(() => SetCustomInterval(TimeSpan.Zero));
        ApplyForm();
    }

    // Più campi cambiati insieme valgono come una modifica sola
    private void WithoutApplying(Action change)
    {
        var wasLoading = isLoadingForm;
        isLoadingForm = true;
        change();
        isLoadingForm = wasLoading;
    }

    private void SetCustomInterval(TimeSpan interval)
    {
        CustomIntervalDays = interval.Days.ToString(CultureInfo.InvariantCulture);
        CustomIntervalHours = interval.Hours.ToString(CultureInfo.InvariantCulture);
        CustomIntervalMinutes = interval.Minutes.ToString(CultureInfo.InvariantCulture);
        CustomIntervalSeconds = interval.Seconds.ToString(CultureInfo.InvariantCulture);
    }

    private void SetCustomDays(WeekDays days)
    {
        foreach (var day in CustomDays)
            day.IsChecked = days.HasFlag(day.Day);
    }

    partial void OnDescriptionChanged(string value) => ApplyForm();
    partial void OnUrlChanged(string value) => ApplyForm();
    partial void OnIsEventEnabledChanged(bool value) => ApplyForm();

    [RelayCommand]
    private void Add()
    {
        if (SelectedPeriod is null)
        {
            Message = Strings.Error_PeriodRequired;
            return;
        }
        if (ReadForm(SelectedPeriod.Period) is not { } ev)
        {
            Message = Strings.Error_InvalidTime;
            return;
        }

        Message = "";
        store.Add(ev);
        PrepareNewEventForm();
    }

    [RelayCommand]
    private void Clear()
    {
        Message = "";
        RevertUnsavedRow();
        PrepareNewEventForm();
    }

    [RelayCommand]
    private void Erase()
    {
        if (SelectedRow is not null)
        {
            var index = StoreIndexOf(SelectedRow.Event);
            if (index >= 0)
                store.RemoveAt(index);
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (Rows.Count == 0 && store.CanSave)
        {
            Message = Strings.Error_AddBeforeSave;
            return;
        }

        try
        {
            store.Save();
        }
        catch (Exception ex)
        {
            // Qualunque causa impedisca il salvataggio va mostrata, non solo gli errori di I/O
            Message = string.Format(Strings.Error_CannotWriteFile, ex.Message);
            log.Add(Message);
            return;
        }

        // Quello che è sul file diventa il nuovo punto di ripristino
        if (snapshot is not null)
            snapshot = snapshot with { Event = snapshot.Row.Event, HadUnsavedChanges = false };
        Message = "";
        background.Rearm();
    }

    [RelayCommand]
    private async Task TestAsync()
    {
        if (LaunchTarget.Resolve(Url) is null)
        {
            Message = Strings.Error_UrlRequired;
            return;
        }

        try
        {
            Message = "";
            await launcher.LaunchAsync(new ScheduledEvent { Description = Description, Url = Url });
        }
        catch (Exception ex)
        {
            Message = string.Format(Strings.Error_CannotOpenTarget, ex.Message);
        }
    }

    [RelayCommand]
    private void Close() => shell.CloseEditor();

    [RelayCommand]
    private void StartNow()
    {
        if (!TryReadNowOffset(out var amount, out var unit))
        {
            Message = Strings.Error_InvalidNowOffset;
            return;
        }

        var now = DateTime.Now;
        if (ApplyNowOffset(now, amount, unit) is not { } finish)
        {
            Message = Strings.Error_InvalidNowOffset;
            return;
        }

        StartDate = now.Date;
        StartTime = now.ToString(TimeFormat, CultureInfo.InvariantCulture);
        FinishDate = finish.Date;
        FinishTime = finish.ToString(TimeFormat, CultureInfo.InvariantCulture);
        Message = "";
    }

    private void PrepareNewEventForm()
    {
        var now = DateTime.Now;
        isLoadingForm = true;
        SelectedRow = null;
        StartDate = now.Date;
        StartTime = "";
        FinishDate = now.Date;
        FinishTime = "";
        NowOffsetValue = "0";
        SelectedNowOffsetUnit = NowOffsetUnit.Default;
        DurationDays = "0";
        DurationHours = "0";
        DurationMinutes = "0";
        DurationSeconds = "0";
        SelectedPeriod = null;
        SetCustomDays(WeekDays.None);
        SetCustomInterval(TimeSpan.Zero);
        Description = "";
        Url = "";
        IsEventEnabled = true;
        isLoadingForm = false;
    }

    private void FillForm(ScheduledEvent ev)
    {
        isLoadingForm = true;
        StartDate = ev.Start.Date;
        StartTime = ev.Start.ToString(TimeFormat, CultureInfo.InvariantCulture);
        if (ev.Finish == OpenEndedFinish)
        {
            FinishDate = ev.Start.Date;
            FinishTime = "";
        }
        else
        {
            FinishDate = ev.Finish.Date;
            FinishTime = ev.Finish.ToString(TimeFormat, CultureInfo.InvariantCulture);
        }
        DurationDays = ev.Duration.Days.ToString(CultureInfo.InvariantCulture);
        DurationHours = ev.Duration.Hours.ToString(CultureInfo.InvariantCulture);
        DurationMinutes = ev.Duration.Minutes.ToString(CultureInfo.InvariantCulture);
        DurationSeconds = ev.Duration.Seconds.ToString(CultureInfo.InvariantCulture);
        SelectedPeriod = PeriodOption.All.First(option => option.Period == ev.Period);
        SetCustomDays(ev.CustomDays);
        SetCustomInterval(ev.CustomInterval);
        Description = ev.Description;
        Url = ev.Url;
        IsEventEnabled = ev.Enabled;
        isLoadingForm = false;
    }

    // La riga selezionata segue il modulo a ogni modifica, come in LaunchPlanner_Forms
    private void ApplyForm()
    {
        if (isLoadingForm || SelectedRow is null || SelectedPeriod is null)
            return;
        if (ReadForm(SelectedPeriod.Period) is not { } ev)
            return;

        var index = StoreIndexOf(SelectedRow.Event);
        if (index < 0)
            return;

        store.Update(index, ev);
        SelectedRow.Event = ev;
        SortRows();
    }

    private void SortRows()
    {
        var ordered = Rows
            .OrderBy(row => row.Event.Start.TimeOfDay)
            .ThenBy(row => row.Event.Start)
            .ThenBy(row => row.Event.Description, StringComparer.CurrentCulture)
            .ToList();

        for (var targetIndex = 0; targetIndex < ordered.Count; targetIndex++)
        {
            var row = ordered[targetIndex];
            var currentIndex = Rows.IndexOf(row);
            if (currentIndex != targetIndex)
                Rows.Move(currentIndex, targetIndex);
        }
    }

    private int StoreIndexOf(ScheduledEvent ev)
    {
        for (var index = 0; index < store.Events.Count; index++)
        {
            if (Equals(store.Events[index], ev))
                return index;
        }
        return -1;
    }

    private ScheduledEvent? ReadForm(Periodicity period)
    {
        if (Combine(StartDate, StartTime) is not { } start)
            return null;
        if (!TryCombineOptional(FinishDate, FinishTime, out var finish))
            return null;

        // Gli altri periodi non portano con sé i dettagli rimasti nei controlli nascosti
        var isCustom = period == Periodicity.Custom;
        var customDays = isCustom
            ? CustomDays.Where(day => day.IsChecked).Aggregate(WeekDays.None, (days, day) => days | day.Day)
            : WeekDays.None;
        var customInterval = isCustom
            ? new TimeSpan(Number(CustomIntervalDays), Number(CustomIntervalHours), Number(CustomIntervalMinutes), Number(CustomIntervalSeconds))
            : TimeSpan.Zero;

        return new ScheduledEvent
        {
            Start = start,
            Finish = finish ?? OpenEndedFinish,
            Duration = new TimeSpan(Number(DurationDays), Number(DurationHours), Number(DurationMinutes), Number(DurationSeconds)),
            Period = period,
            CustomDays = customDays,
            CustomInterval = customInterval,
            Description = Description,
            Url = Url,
            Enabled = IsEventEnabled,
        };
    }

    private static DateTime? Combine(DateTime? date, string time)
        => date is { } day && TimeOnly.TryParse(time, CultureInfo.InvariantCulture, out var clock)
            ? day.Date + clock.ToTimeSpan()
            : null;

    private static bool TryCombineOptional(DateTime? date, string time, out DateTime? combined)
    {
        combined = null;
        if (string.IsNullOrWhiteSpace(time))
            return true;

        if (Combine(date, time) is not { } value)
            return false;

        combined = value;
        return true;
    }

    private bool TryReadNowOffset(out int amount, out OffsetUnit unit)
    {
        amount = 0;
        unit = default;

        if (SelectedNowOffsetUnit is null)
            return false;
        if (!int.TryParse(NowOffsetValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            return false;

        amount = Math.Clamp(value, 0, MaximumDurationField);
        unit = SelectedNowOffsetUnit.Unit;
        return true;
    }

    private static DateTime? ApplyNowOffset(DateTime value, int amount, OffsetUnit unit)
    {
        try
        {
            return unit switch
            {
                OffsetUnit.Seconds => value.AddSeconds(amount),
                OffsetUnit.Minutes => value.AddMinutes(amount),
                OffsetUnit.Hours => value.AddHours(amount),
                OffsetUnit.Days => value.AddDays(amount),
                OffsetUnit.Months => value.AddMonths(amount),
                OffsetUnit.Years => value.AddYears(amount),
                _ => null,
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static int Number(string text)
        => int.TryParse(text, out var value) ? Math.Clamp(value, 0, MaximumDurationField) : 0;
}
