using System.Threading.Tasks;
using Mikew.NestCore.Framework;
using Mikew.NestCore.Helpers.Timing;
using Mikew.NestCore.Helpers.UI;
using Mikew.NestCore.Integrations.StardewUI.Dsl;
using StardewModdingAPI;
using StardewValley;

namespace NestCoreConsumerExample;

public sealed class ModEntry : Mod
{
    private StardewUiMenuHost? _menus;
    private NextTickScheduler? _scheduler;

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
                    menu.Context(() => new ExampleViewModel(_scheduler!));
                    menu.ConfigureController(controller => controller.EnableCloseButton());
                }));
            _menus = host.CreateMenuHost();
        };

        helper.Events.Input.ButtonPressed += (_, e) =>
        {
            if (e.Button != SButton.F8 || !Context.IsWorldReady || Game1.activeClickableMenu is not null || _menus is null)
                return;

            _scheduler ??= new NextTickScheduler(helper, Monitor);
            _menus.OpenAsActiveMenu("example");
        };

        helper.Events.GameLoop.ReturnedToTitle += (_, _) =>
        {
            _menus?.DisposeAll();
            _scheduler?.Dispose();
            _scheduler = null;
        };
    }
}

public sealed class ExampleViewModel : ObservableObject
{
    private readonly NextTickScheduler _scheduler;
    private string _message = "Ready";
    public string Message { get => _message; private set => SetProperty(ref _message, value); }

    public ExampleViewModel(NextTickScheduler scheduler) => _scheduler = scheduler;

    public void Refresh()
    {
        Message = "Working...";
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        // Stand-in for background work. Never write a bound property on this continuation.
        await Task.Delay(200).ConfigureAwait(false);
        _scheduler.TryEnqueue(() => Message = "Updated on the game thread.");
    }
}
