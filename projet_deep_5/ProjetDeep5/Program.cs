using Microsoft.EntityFrameworkCore;
using ProjetDeep5.Data;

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

// Compression gzip/brotli : la réponse /all passe de 7,9 Mo à ~600 Ko
builder.Services.AddResponseCompression(o => o.EnableForHttps = true);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.PropertyNamingPolicy = null);

builder.Services.AddCors(o => o.AddPolicy("ApiCors", p => p
    .AllowAnyOrigin()
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

app.UseResponseCompression();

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
