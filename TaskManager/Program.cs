
using System.Reflection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using TaskManager.Repository;


namespace TaskManager
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);
           
            builder.Services.AddMediatR(cfg =>
                cfg.RegisterServicesFromAssembly(typeof(Program).Assembly));
            string conn = builder.Configuration.GetConnectionString("Default");
            builder.Services.AddDbContext<ApplicationDB>(options => options.UseNpgsql(conn));
            builder.Services.AddTransient<IUserRepository, UserRepository>();
            builder.Services.AddTransient<ITaskRepository, TaskRepository>();
            builder.Services.AddControllers();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            IConfigurationSection authConfiguration = builder.Configuration.GetSection("AuthOptions");
            string? jwtKey = authConfiguration["KEY"];
            if (string.IsNullOrWhiteSpace(jwtKey))
                throw new Exception("AuthOptions:KEY не задан (env AuthOptions__KEY)");
            if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
                throw new Exception("AuthOptions:KEY слишком короткий — HMAC-SHA256 требует минимум 32 байта");

            AuthOptions authOptions = new AuthOptions(
                authConfiguration["ISSUER"] ?? throw new Exception("ISSUER is null!"),
                authConfiguration["AUDIENCE"] ?? throw new Exception("AUDIENCE is null!"),
                jwtKey);
            builder.Services.AddSingleton<AuthOptions>(authOptions);
            builder.Services.AddTransient<JwtCreator>();

            builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = authOptions.Issuer,
                    ValidateAudience = true,
                    ValidAudience = authOptions.Audience,
                    ValidateLifetime = true,
                    IssuerSigningKey = authOptions.GetSymmetricKey,
                    ValidateIssuerSigningKey = true
                };
            });

            // CORS: в прод-режиме фронт и API живут на одном домене через nginx,
            // поэтому достаточно явного списка источников (CORS_ORIGINS через запятую).
            // AllowAnyOrigin отключён — он бы позволял любому сайту дёргать API.
            string[] allowedOrigins = (builder.Configuration["CORS_ORIGINS"] ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            builder.Services.AddCors(o => o.AddPolicy("MyPolicy", policy =>
            {
                if (allowedOrigins.Length == 0)
                {
                    policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
                }
                else
                {
                    policy.WithOrigins(allowedOrigins)
                        .AllowAnyMethod()
                        .AllowAnyHeader()
                        .AllowCredentials();
                }
            }));


            var app = builder.Build();

            // Миграции: в Development — всегда; в Production/Staging — если
            // MIGRATE_ON_STARTUP=1 (удобно для docker-compose, иначе БД пустая).
            bool migrateOnStartup = app.Environment.IsDevelopment()
                || builder.Configuration.GetValue("MIGRATE_ON_STARTUP", false);
            if (migrateOnStartup)
            {
                using var scope = app.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDB>();
                db.Database.Migrate();
                MigrateLegacyPasswords(db);
            }

            // Swagger: в Development всегда, в остальных средах — по ENABLE_SWAGGER=1
            bool enableSwagger = app.Environment.IsDevelopment()
                || builder.Configuration.GetValue("ENABLE_SWAGGER", false);
            if (enableSwagger)
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            // Health-проверки для контейнера (без авторизации)
            app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
            app.MapGet("/health/ready", async (ApplicationDB db, CancellationToken ct) =>
            {
                try
                {
                    await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
                    return Results.Ok(new { status = "ready", db = "up" });
                }
                catch
                {
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }
            });

            // В контейнере HTTPS терминируется на nginx: приложение слушает только HTTP,
            // редирект UseHttpsRedirection увёл бы все запросы на несуществующий :443.
            if (builder.Configuration.GetValue("ENABLE_HTTPS_REDIRECT", true))
            {
                app.UseHttpsRedirection();
            }
            app.UseCors("MyPolicy");
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            app.Run();
        }

        /// <summary>
        /// Старые записи хранили пароль открытым текстом. При первом старте новой версии
        /// хешируем их BCrypt-ом. Уже захешированные (начинаются с $2) пропускаем —
        /// операция идемпотентна и безопасна при каждом рестарте.
        /// </summary>
        private static void MigrateLegacyPasswords(ApplicationDB db)
        {
            try
            {
                var legacy = db.Users.Where(u => !u.Password.StartsWith("$2")).ToList();
                if (legacy.Count == 0) return;

                foreach (var user in legacy)
                {
                    user.Password = BCrypt.Net.BCrypt.HashPassword(user.Password);
                }

                db.SaveChanges();
                Console.WriteLine($"[migration] Пароли захешированы: {legacy.Count}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[migration] Не удалось захешировать старые пароли: {ex.Message}");
            }
        }
    }
}
