using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.JSInterop;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// Reads and writes small JSON documents in the browser's localStorage (settings,
    /// the run save, best runs) through Blazor's synchronous JS runtime. Failures
    /// (private browsing, storage full) fall back to defaults rather than breaking the game.
    /// </summary>
    public sealed class LocalStore
    {
        public const string SettingsKey = "deepcontract.settings.v1";
        public const string RunKey = "deepcontract.run.v1";
        public const string BestRunsKey = "deepcontract.bestruns.v1";

        private readonly IJSInProcessRuntime _js;

        public LocalStore(IJSRuntime js)
        {
            _js = (IJSInProcessRuntime)js;
        }

        public T Load<T>(string key, JsonTypeInfo<T> info) where T : class
        {
            try
            {
                string json = _js.Invoke<string>("localStorage.getItem", key);
                if (!string.IsNullOrEmpty(json)) return JsonSerializer.Deserialize(json, info);
            }
            catch (Exception e)
            {
                Console.WriteLine($"Could not load {key}: {e.Message}");
            }
            return null;
        }

        public void Save<T>(string key, T value, JsonTypeInfo<T> info)
        {
            try
            {
                _js.InvokeVoid("localStorage.setItem", key, JsonSerializer.Serialize(value, info));
            }
            catch (Exception e)
            {
                Console.WriteLine($"Could not save {key}: {e.Message}");
            }
        }

        public void Delete(string key)
        {
            try { _js.InvokeVoid("localStorage.removeItem", key); }
            catch (Exception e) { Console.WriteLine($"Could not delete {key}: {e.Message}"); }
        }

        public Settings LoadSettings() => Load(SettingsKey, PersistJsonContext.Default.Settings) ?? new Settings();
        public void SaveSettings(Settings s) => Save(SettingsKey, s, PersistJsonContext.Default.Settings);

        public RunSave LoadRun() => Load(RunKey, PersistJsonContext.Default.RunSave);
        public void SaveRun(RunSave r) => Save(RunKey, r, PersistJsonContext.Default.RunSave);
        public void DeleteRun() => Delete(RunKey);

        public List<RunRecord> LoadBestRuns() => Load(BestRunsKey, PersistJsonContext.Default.ListRunRecord) ?? new List<RunRecord>();
        public void SaveBestRuns(List<RunRecord> runs) => Save(BestRunsKey, runs, PersistJsonContext.Default.ListRunRecord);
    }
}
