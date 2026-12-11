using StudentIndex.UI;
using StudentIndex.UI.Components;

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5080");
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddSingleton(new AppState(Path.Combine(builder.Environment.ContentRootPath, "students.json"), Path.Combine(AppContext.BaseDirectory, "seed_data.json")));

var app = builder.Build();
app.MapStaticAssets();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();
