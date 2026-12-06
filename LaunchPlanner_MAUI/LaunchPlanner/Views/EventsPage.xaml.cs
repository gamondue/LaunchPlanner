using LaunchPlanner.Core.Services;
using LaunchPlanner.Core.ViewModels;
using Microsoft.Maui.Layouts;

namespace LaunchPlanner.Views
{
    public partial class EventsPage : ContentPage
    {
        public FlexDirection EventListDirection { get; private set; } = FlexDirection.Column;

        public EventsPage(EventsViewModel viewModel, EventStore store)
        {
            InitializeComponent();
            BindingContext = viewModel;
            store.EnsureLoaded();
        }

        // Altezza sotto la quale l'elenco degli eventi non scende: il modulo può crescere fino a lì
        private const double MinListHeight = 150;

        protected override void OnSizeAllocated(double width, double height)
        {
            base.OnSizeAllocated(width, height);

            LimitFormHeight(height);

            var direction = width > height ? FlexDirection.Row : FlexDirection.Column;
            if (EventListDirection == direction)
            {
                return;
            }

            EventListDirection = direction;
            OnPropertyChanged(nameof(EventListDirection));
        }

        // La riga del modulo è Auto: è alta quanto il suo contenuto, che in landscape o su uno schermo stretto
        // va a capo e cresce. Qui si fissa solo il tetto, perché all'elenco resti uno spazio minimo;
        // oltre il tetto il modulo scorre
        private void LimitFormHeight(double pageHeight)
        {
            var padding = PageGrid.Padding.VerticalThickness;
            var fixedRows = PageGrid.RowSpacing * 2 + 1; // due spazi tra le righe + il separatore
            FormScroll.MaximumHeightRequest = Math.Max(0, pageHeight - padding - fixedRows - MinListHeight);
        }
    }
}
