using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using Colossal.Localization;

namespace ChangeInternalRoads.Services
{
    internal sealed class InternalRoadLocalization : IDisposable
    {
        private readonly LocalizationManager manager;
        private readonly Dictionary<string, MemorySource> sources = new();

        internal InternalRoadLocalization(LocalizationManager manager)
        {
            this.manager = manager;
        }

        internal void Load(string assetPath)
        {
            if (manager == null)
            {
                Mod.LogInfo("[Localization] Localization manager unavailable. Using UI fallback.");
                return;
            }

            string[] files;
            try
            {
                string directory = Path.Combine(Path.GetDirectoryName(assetPath), "Locales");
                files = Directory.GetFiles(directory, "*.json");
            }
            catch (Exception ex)
            {
                Mod.LogException(ex, $"[Localization] Cannot find locale files for asset={assetPath}. Using UI fallback.");
                return;
            }

            foreach (string file in files)
            {
                string localeId = Path.GetFileNameWithoutExtension(file);
                try
                {
                    var entries = ReadEntries(file);
                    var source = new MemorySource(entries);
                    manager.AddSource(localeId, source);
                    sources.Add(localeId, source);
                    Mod.LogDebugInfo($"[Localization] Added locale={localeId} supported={manager.SupportsLocale(localeId)} entries={entries.Count} file={file}");
                }
                catch (Exception ex)
                {
                    Mod.LogException(ex, $"[Localization] Skipped locale={localeId} file={file}.");
                }
            }

            Mod.LogInfo($"[Localization] Loaded sources={sources.Count}/{files.Length} active={manager.activeLocaleId} fallback={manager.fallbackLocaleId} asset={assetPath}");
        }

        private static Dictionary<string, string> ReadEntries(string file)
        {
            var serializer = new DataContractJsonSerializer(typeof(Dictionary<string, string>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            // ReadAllText strips the optional BOM written by some Windows editors.
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(File.ReadAllText(file)));
            var entries = (Dictionary<string, string>)serializer.ReadObject(stream);
            if (entries == null || entries.Count == 0)
            {
                throw new InvalidDataException("The locale file has no entries.");
            }

            foreach (var entry in entries)
            {
                if (!entry.Key.StartsWith(Mod.ModId + ".", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(entry.Value))
                {
                    throw new InvalidDataException($"Invalid localization key or empty translation: {entry.Key}");
                }
            }

            return entries;
        }

        public void Dispose()
        {
            foreach (var pair in sources)
            {
                try
                {
                    manager.RemoveSource(pair.Key, pair.Value);
                }
                catch (Exception ex)
                {
                    Mod.LogException(ex, $"[Localization] Failed to remove locale={pair.Key}.");
                }
            }

            Mod.LogDebugInfo($"[Localization] Disposing sources={sources.Count}.");
            sources.Clear();
        }
    }
}
