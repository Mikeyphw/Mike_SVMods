using System;
using Microsoft.Xna.Framework.Graphics;
using Mikew.NestCore.Models;
using Mikew.NestCore.Helpers.Logging;
using Mikew.NestCore.Helpers.Content;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using xTile;

namespace Mikew.NestCore.Helpers
{
    public partial class ModAssetHandler
    {
        private readonly ILog _log;
        private readonly string _modID;
        private readonly string _root;
        private readonly List<AssetData> _definitions = new();
        private ModAssetRegistry _registry;

        public ModAssetHandler(string modID, string modDirectory, ILog log)
        {
            _modID = modID;
            _root = Path.GetFullPath(modDirectory);
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _registry = new(_root, Array.Empty<ModAssetSpec>());
        }

        public ModAssetHandler(string modID, string modDirectory, IMonitor monitor)
            : this(modID, modDirectory, new SmapiLog(monitor)) {}

        public enum AssetPathType { GamePath, ModFolderPath }
        public enum FileExtension { Png, Tmx }

        public IReadOnlyList<string> GamePaths => _registry.GamePaths;
        public bool HasGamePath(string fullName) => _registry.TryGet(fullName, out _);

        public string GetAssetPath(string fullName, AssetPathType pathType)
        {
            if (!_registry.TryGetAvailable(fullName, out var asset) || asset is null)
                throw new FileNotFoundException($"Unregistered or unavailable mod asset: {fullName}");
            return pathType switch
            {
                AssetPathType.GamePath => asset.GamePath,
                AssetPathType.ModFolderPath => asset.RelativePath,
                _ => throw new ArgumentOutOfRangeException(nameof(pathType))
            };
        }

        public void AddAssets(List<AssetData> assetsToAdd) => _definitions.AddRange(assetsToAdd);

        public void SetUpAssets()
        {
            var specs = new List<ModAssetSpec>();
            foreach (var data in _definitions)
            {
                var prefix = data.GamePath ?? $"Mods/{_modID}";
                var extension = data.FileExt switch
                {
                    FileExtension.Png => "png",
                    FileExtension.Tmx => "tmx",
                    _ => throw new NotSupportedException($"Unsupported asset type: {data.FileExt}")
                };
                foreach (var asset in Enum.GetNames(data.EnumAssetType))
                {
                    // Preserve existing virtual spellings; the disk resolver retains actual casing.
                    specs.Add(new($"{prefix}/{asset}".ToLowerInvariant(),
                        $"assets/{data.EnumAssetFolder}/{asset}.{extension}"));
                }
            }
            // Build/validate the whole batch, then replace the previous registry atomically.
            _registry = new ModAssetRegistry(_root, specs);
        }

        public bool LoadModAssets(AssetRequestedEventArgs e)
        {
            var name = e.NameWithoutLocale.BaseName;
            if (!_registry.TryGetAvailable(name, out var asset) || asset is null)
            {
                if (HasGamePath(name))
                    LogScopedHelper.Log(_log, ScopedLogCatalog.ModNestCoreCategory.Content,
                        $"Registered asset is unavailable: '{name}'.", LogLevel.Warn);
                return false;
            }
            switch (asset.Extension)
            {
                case ".png": e.LoadFromModFile<Texture2D>(asset.RelativePath, AssetLoadPriority.Medium); return true;
                case ".tmx": e.LoadFromModFile<Map>(asset.RelativePath, AssetLoadPriority.Medium); return true;
                default: return false;
            }
        }
    }
}
