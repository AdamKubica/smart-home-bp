using Microsoft.EntityFrameworkCore;
using esp32webapp.Data;
using esp32webapp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddSingleton<RuleEngine>();
builder.Services.AddSingleton<MqttListenerService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MqttListenerService>());

string dashboardUrl = builder.Configuration["DashboardUrl"] ?? "https://localhost:7017";
builder.Services.AddCors(options =>
{
    options.AddPolicy("Dashboard", policy =>
    {
        policy.WithOrigins(dashboardUrl)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("Dashboard");
app.MapControllers();
app.Run();