using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using DeepContract.Game.Core;

namespace DeepContract
{
    internal static class Program
    {
        private static async Task Main(string[] args)
        {
            var builder = WebAssemblyHostBuilder.CreateDefault(args);
            builder.RootComponents.Add<App>("#app");
            builder.RootComponents.Add<HeadOutlet>("head::after");

            // The single bridge between the game simulation and the Blazor UI overlay.
            builder.Services.AddSingleton<GameStateService>();

            await builder.Build().RunAsync();
        }
    }
}
