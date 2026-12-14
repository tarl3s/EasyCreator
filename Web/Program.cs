using EasyCreator.Web;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.TryAddSingleton<LazyAssemblyLoader>();
var host = builder.Build();
WebBoot.Start((IJSInProcessRuntime)host.Services.GetRequiredService<IJSRuntime>(), host.Services.GetRequiredService<LazyAssemblyLoader>());
await host.RunAsync();
