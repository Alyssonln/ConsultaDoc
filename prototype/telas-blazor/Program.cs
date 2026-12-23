// PROTÓTIPO DESCARTÁVEL — ticket "Telas da interface: base, pergunta e citação com PDF"
// https://github.com/Alyssonln/ConsultaDoc/issues/14 — nunca mesclar na main.
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ConsultaDoc.Web.Prototipo;
using ConsultaDoc.Web.Prototipo.Prototipo;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddMudServices(c => c.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomLeft);
builder.Services.AddSingleton<AppState>();

await builder.Build().RunAsync();
