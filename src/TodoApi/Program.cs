using TodoApi.Endpoints;
using TodoApi.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddTodoServices();

var app = builder.Build();

app.MapTodoEndpoints();

app.Run();
