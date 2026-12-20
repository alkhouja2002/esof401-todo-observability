using TodoApi.Endpoints;
using TodoApi.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTodoServices();
builder.Services.AddObservability(builder.Configuration);

var app = builder.Build();

app.UseObservability();

app.MapTodoEndpoints();
app.MapObservabilityEndpoints();

app.Run();
