using Microsoft.Maui.Controls.Shapes;
using YWML.Src.ExtensionLibrary;
using YWML.Src.ExtensionLibrary.DataClasses;

namespace YWML.Android.Pages
{
    public partial class GamePickerPage : ContentPage
    {
        private readonly CGameCatalog _catalog;
        private readonly TaskCompletionSource<SGameEntry?> _result = new();
        private bool _closing;

        private GamePickerPage(CGameCatalog catalog)
        {
            InitializeComponent();
            _catalog = catalog;
            RenderGames();
        }

        private static Color CardSurface => (Color)Application.Current!.Resources["Secondary"];
        private static Color CardStroke => (Color)Application.Current!.Resources["Gray600"];

        public static async Task<SGameEntry?> ShowAsync(Page host, CGameCatalog catalog)
        {
            var page = new GamePickerPage(catalog);
            await host.Navigation.PushModalAsync(page, false);
            return await page._result.Task;
        }

        private void RenderGames()
        {
            GameList.Children.Clear();

            var games = _catalog.Search(SearchEntry.Text, includeDisabledAutoInstall: false);
            if (games.Count == 0)
            {
                GameList.Children.Add(new Label
                {
                    Text = "No matching games.",
                    FontSize = 12,
                    TextColor = Colors.Gray
                });
                return;
            }

            foreach (var game in games)
            {
                GameList.Children.Add(BuildGameRow(game));
            }
        }

        private Border BuildGameRow(SGameEntry game)
        {
            var grid = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                }
            };

            grid.Add(new Label
            {
                Text = game.DisplayName,
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center
            }, 0, 0);

            if (game.RequiresExtensionInstall)
            {
                grid.Add(new Label
                {
                    Text = "\u26A0",
                    TextColor = Color.FromArgb("#FFD60A"),
                    FontSize = 16,
                    FontAttributes = FontAttributes.Bold,
                    VerticalOptions = LayoutOptions.Center,
                    Margin = new Thickness(8, 0, 0, 0)
                }, 1, 0);
            }

            var border = new Border
            {
                BackgroundColor = CardSurface,
                Stroke = CardStroke,
                StrokeThickness = 1,
                StrokeShape = new RoundRectangle { CornerRadius = 12 },
                Padding = new Thickness(14, 12),
                Content = grid
            };

            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => _ = SelectAsync(game);
            border.GestureRecognizers.Add(tap);

            return border;
        }

        private async Task SelectAsync(SGameEntry? game)
        {
            if (_closing)
            {
                return;
            }

            _closing = true;
            try
            {
                await Navigation.PopModalAsync(false);
            }
            finally
            {
                _result.TrySetResult(game);
            }
        }

        private void OnSearchChanged(object? sender, TextChangedEventArgs e) => RenderGames();

        private void OnClose(object? sender, EventArgs e) => _ = SelectAsync(null);

        protected override bool OnBackButtonPressed()
        {
            _ = SelectAsync(null);
            return true;
        }
    }
}
