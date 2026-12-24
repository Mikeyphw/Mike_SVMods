using System.Threading.Tasks;
using Mikew.NestCore.Framework;
using Mikew.NestCore.Helpers.UI;
using Mikew.NestCore.Integrations.StardewUI.Dsl;
using StardewModdingAPI;
using StardewValley;

namespace NestCoreConsumerExample;

public sealed class ModEntry : Mod
{
    private StardewUiMenuHost? _menus;

    public override void Entry(IModHelper helper)
    {
        helper.Events.GameLoop.GameLaunched += (_, _) =>
        {
            var api = helper.ModRegistry.GetApi<INestCoreApi>("Mikew.nestcore");
            var host = api?.TryCreateStardewUiHost(helper, ModManifest);
            if (host is null)
                return;

            host.RebuildLayout(layout =>
                layout.Menu("example", menu =>
                {
                    menu.View("example");
                    menu.Context(launch => new ExampleViewModel(launch.Session));
                    menu.ConfigureController((controller, _) => controller.EnableCloseButton());
                }));
            _menus = host.CreateMenuHost();
        };

        helper.Events.Input.ButtonPressed += (_, e) =>
        {
            if (e.Button != SButton.F8 || !Context.IsWorldReady || Game1.activeClickableMenu is not null || _menus is null)
                return;

            _menus.OpenAsActiveMenu("example");
        };

        helper.Events.GameLoop.ReturnedToTitle += (_, _) =>
        {
            _menus?.DisposeCurrentScreen();
        };
    }
}

public sealed class ExampleViewModel : ObservableObject
{
    private string _message = "Ready";
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public AsyncRelayCommand<object?, string> RefreshCommand { get; }

    public ExampleViewModel(UiDispatchSession session)
    {
        RefreshCommand = new(session, async (_, token) =>
        {
            await Task.Delay(200, token).ConfigureAwait(false);
            return "Updated on the game thread.";
        }, result => Message = result, onError: error => Message = error.Message);
    }

    public void Refresh()
    {
        if (!RefreshCommand.CanExecute(null)) return;
        Message = "Working...";
        RefreshCommand.Execute(null);
    }
}
