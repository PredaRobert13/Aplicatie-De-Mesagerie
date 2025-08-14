using MessagingApp.Data;
using MessagingApp.SignalR;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// SQL Server (LocalDB sau SQLEXPRESS) din appsettings.json: "DefaultConnection"
builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddControllers();
builder.Services.AddSignalR();

// rulează pe HTTP (fără redirect către https)
builder.WebHost.UseUrls("http://localhost:5263");

var app = builder.Build();

// NU redirecționa la HTTPS în dev
// app.UseHttpsRedirection();

app.MapGet("/ping", () => "pong"); // sanity-check
app.MapGet("/dbcheck", async (AppDbContext db) =>
    await db.Database.CanConnectAsync() ? Results.Ok("db-ok") : Results.Problem("db-fail"));

app.MapHub<SignalRHub>("/SignalRHub");
app.MapControllers();
app.Run();
