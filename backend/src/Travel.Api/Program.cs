using Microsoft.EntityFrameworkCore;
using Travel.Infrastructure.Persistence;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<TravelDbContext>(o => { o.UseSqlServer(builder.Configuration.GetConnectionString("Travel")); o.UseOpenIddict(); });
var app = builder.Build();
app.Run();
public partial class Program { }
