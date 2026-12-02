using Api;
using Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Mqtt;
using Readings;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<DbConnectionFactory>();
builder.Services.AddScoped<IReadingRepository, ReadingRepository>();
builder.Services.AddScoped<IReadingService, ReadingService>();

builder.Services.AddMqtt(builder.Configuration);

builder.Services.AddDbContext<AuthDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("database"))
);

builder.Services.AddAuthorization();
builder.Services.AddIdentityApiEndpoints<IdentityUser>().AddEntityFrameworkStores<AuthDbContext>();

builder.Services.AddControllers();
builder.Services.AddRazorPages();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi();

builder.Services.AddHttpsRedirection(options =>
{
    options.HttpsPort = 443;
});
builder.Services.ConfigureApplicationCookie(options => options.LoginPath = "/login");

builder.Services.AddSingleton<Api.Alerts.EmailSender>();
builder.Services.AddHostedService<Api.Alerts.AlertWorker>();

builder.Services.AddSingleton<Api.Live.ReadingHub>();
builder.Services.AddSingleton<Entities.IReadingNotifier>(sp =>
    sp.GetRequiredService<Api.Live.ReadingHub>()
);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.MapIdentityApi<IdentityUser>();

app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(30) });
app.MapGet(
    "/ws/readings",
    (HttpContext context, Api.Live.ReadingHub hub) => hub.handleSocket(context)
);

app.MapControllers();
app.MapRazorPages();

app.Run();
