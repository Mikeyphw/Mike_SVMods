# Minimal NestCore StardewUI consumer

This example is opt-in, not an additional shipped mod or a member of the production
solution. In a checkout with Stardew Valley, SMAPI and NestCore build prerequisites:

1. Copy `Example.csproj.example` to `Example.csproj` and
   `manifest.json.example` to `manifest.json` in this directory.
2. Build the sample with `dotnet build Example.csproj`. Install the sample
   alongside NestCore and optionally StardewUI; do not copy a second NestCore DLL
   into the consumer.
3. Load a save, press F8, and click Refresh. The real
   `assets/views/example.sml` binds to the viewmodel.
4. Close and reopen; return to title during refresh and load another save.
   The closed view session cancels work and rejects stale results.
   Without StardewUI, the launcher safely does nothing.

Background work returns plain data to the view-owned async command. Only its
screen-bound game tick applies results; never touch game objects or bindings from a worker.
