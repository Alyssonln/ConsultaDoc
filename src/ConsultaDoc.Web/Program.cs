using ConsultaDoc.Web;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// O endereço da API é público e fica em wwwroot/appsettings*.json.
var apiBaseUrl = builder.Configuration["ApiBaseUrl"]
    ?? throw new InvalidOperationException("ApiBaseUrl não foi configurado em wwwroot/appsettings.json.");
builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(apiBaseUrl),
    Timeout = TimeSpan.FromSeconds(120), // o upload é a chamada mais longa
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMudServices(mud =>
    mud.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomLeft);
builder.Services.AddConsultaDocState();

await builder.Build().RunAsync();
