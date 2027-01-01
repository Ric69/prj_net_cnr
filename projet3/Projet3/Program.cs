using Microsoft.EntityFrameworkCore;
using Projet3.Data;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();

// ---------------------------------------------------------------------------
// Base de données : PostgreSQL (schéma dbo, colonnes en minuscules)
// ---------------------------------------------------------------------------
builder.Services.AddDbContext<CentreonHermesDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("PgSqlServer"),
        npgsql =>
        {
            npgsql.EnableRetryOnFailure();
            npgsql.CommandTimeout(60);
        }));

// --- Ancienne configuration SQL Server (conservée pour mémoire) ---
// builder.Services.AddDbContext<CentreonHermesDbContext>(options =>
//     options.UseSqlServer(
//         builder.Configuration.GetConnectionString("EditeurSQLServer"),
//         sql => sql.EnableRetryOnFailure()));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.PropertyNamingPolicy = null);

builder.Services.AddCors(o => o.AddPolicy("ApiCors", p => p
    .AllowAnyOrigin()
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseCors("ApiCors");

app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();

app.Run();
