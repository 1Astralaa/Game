using System;
using System.Text.Json;
using Microsoft.JSInterop;

namespace DeepContract.Game.Core
{
    /// <summary>
    /// Loads and saves <see cref="Settings"/> in localStorage. Calls the browser's own
    /// localStorage API directly through Blazor's synchronous JS runtime, so no extra
    /// JavaScript file is needed. Failures (private browsing, storage full) fall back to
    /// defaults rather than breaking the game.
    /// </summary>
    public sealed class SettingsStore
    {
        private const string Key = "deepcontract.settings.v1";
        private readonly IJSInProcessRuntime _js;

        public SettingsStore(IJSRuntime js)
        {
            _js = (IJSInProcessRuntime)js;
        }

        public Settings Load()
        {
            try
            {
                string json = _js.Invoke<string>("localStorage.getItem", Key);
                if (!string.IsNullOrEmpty(json))
                    return JsonSerializer.Deserialize(json, SettingsJsonContext.Default.Settings) ?? new Settings();
            }
            catch (Exception e)
            {
                Console.WriteLine("Settings could not be loaded, using defaults: " + e.Message);
            }
            return new Settings();
        }

        public void Save(Settings settings)
        {
            try
            {
                _js.InvokeVoid("localStorage.setItem", Key, JsonSerializer.Serialize(settings, SettingsJsonContext.Default.Settings));
            }
            catch (Exception e)
            {
                Console.WriteLine("Settings could not be saved: " + e.Message);
            }
        }
    }
}
