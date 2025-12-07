using BookingSystem.Api.Data;
using BookingSystem.Api.Idempotency;
using BookingSystem.Api.Outbox;
using BookingSystem.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
});

builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<IdempotencyService>();

builder.Services.AddSingleton<IEventPublisher, ConsolePublisher>();
builder.Services.AddHostedService<OutboxDispatcher>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapControllers();

app.Run();
