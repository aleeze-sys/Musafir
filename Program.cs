using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using musafir.Data;
using musafir.Middleware;
using musafir.Repositories;
using musafir.Repositories.Interfaces;
using musafir.Models;
using musafir.Services;

namespace musafir
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Add services to the container.
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));
            builder.Services.AddDatabaseDeveloperPageExceptionFilter();
            builder.Services.AddMemoryCache();
            builder.Services.AddHttpClient();
            builder.Services.AddHttpClient<RoadRoutingService>();
            builder.Services.AddHttpClient("overpass", client => { client.Timeout = TimeSpan.FromSeconds(30); client.DefaultRequestHeaders.UserAgent.ParseAdd("MusafirPakistanTripPlanner/1.0"); });
            builder.Services.AddScoped<TravelDataService>();
            builder.Services.AddScoped<DestinationImageService>();
            builder.Services.AddSingleton<musafir.Services.Transport.TransportNetwork>();
            builder.Services.AddSingleton(sp => new musafir.Services.Transport.RouteFinder(sp.GetRequiredService<musafir.Services.Transport.TransportNetwork>().Data));
            builder.Services.AddDistributedMemoryCache();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
            });

            builder.Services.AddDefaultIdentity<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
                .AddEntityFrameworkStores<ApplicationDbContext>();
            builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
            builder.Services.AddScoped<ICityRepository, CityRepository>();
            builder.Services.AddScoped<IFareRepository, FareRepository>();
            builder.Services.AddScoped<IPlaceRepository, PlaceRepository>();
            // Expose the same concrete repositories through the generic contract as well.
            builder.Services.AddScoped<IRepository<City>>(services => services.GetRequiredService<ICityRepository>());
            builder.Services.AddScoped<IRepository<Place>>(services => services.GetRequiredService<IPlaceRepository>());
            builder.Services.AddScoped<IRepository<FareQuote>>(services => services.GetRequiredService<IFareRepository>());
            builder.Services.AddScoped<ITripRepository, TripRepository>();
            builder.Services.AddScoped<DatabaseInitializer>();
            builder.Services.AddControllersWithViews();
            builder.Services.AddRazorPages();

            var app = builder.Build();

            // Create the Identity schema first, then create and seed the Dapper tables.
            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await db.Database.MigrateAsync();
                var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
                await initializer.EnsureCreatedAsync();
            }

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            // Custom middleware: runs first so every response (even errors and redirects) carries the security headers.
            app.UseSecurityHeaders();

            app.UseHttpsRedirection();
            app.UseStaticFiles();

            // Custom middleware: after static files so only real page/API requests are timed and logged.
            app.UseRequestTiming();

            app.UseRouting();
            app.UseSession();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}");
            app.MapRazorPages();

            app.Run();
        }
    }
}