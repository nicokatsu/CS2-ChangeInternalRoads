using System;
using System.Diagnostics;
using ChangeInternalRoads.Services;
using ChangeInternalRoads.Systems;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.SceneFlow;

namespace ChangeInternalRoads
{
    public class Mod : IMod
    {
        public const string ModId = nameof(ChangeInternalRoads);

        public static readonly ILog log = LogManager.GetLogger(ModId).SetShowsErrorsInUI(false);

        private InternalRoadLocalization localization;

        public void OnLoad(UpdateSystem updateSystem)
        {
            LogInfo($"{nameof(OnLoad)} assemblyVersion={typeof(Mod).Assembly.GetName().Version}");

            string assetPath = GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset)
                ? asset.path
                : typeof(Mod).Assembly.Location;
            LogDebugInfo($"Current mod asset at {assetPath}");

            localization = new InternalRoadLocalization(GameManager.instance.localizationManager);
            localization.Load(assetPath);
            updateSystem.UpdateAt<InternalRoadNativeToolPatchSystem>(SystemUpdatePhase.ToolUpdate);
            updateSystem.UpdateBefore<InternalRoadPreviewSystem, Game.Tools.GenerateObjectsSystem>(SystemUpdatePhase.Modification1);
            LogInfo("[NativeTool.Preview] Registered owner preview filter before GenerateObjectsSystem in Modification1.");
            updateSystem.UpdateAt<InternalRoadOptionsUISystem>(SystemUpdatePhase.UIUpdate);
        }

        public void OnDispose()
        {
            localization?.Dispose();
            LogDebugInfo(nameof(OnDispose));
        }

        internal static void LogInfo(string message)
        {
            log.Info(message);
        }

        internal static void LogException(Exception exception, string message)
        {
            log.Info(exception, $"[ERROR] {message}");
        }

        [Conditional("DEBUG")]
        internal static void LogDebugInfo(string message)
        {
            log.Info(message);
        }

        [Conditional("DEBUG")]
        internal static void LogDebugException(Exception exception, string message)
        {
            log.Info(exception, $"[ERROR] {message}");
        }
    }
}
