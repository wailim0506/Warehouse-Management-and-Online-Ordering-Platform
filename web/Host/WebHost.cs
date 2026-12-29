using System.Security.Cryptography;
using LMCIS.controller;
using LMCIS.controller.Utilities;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.RateLimiting;

internal static class WarehouseHost
{
    private sealed record Session(string User, string Account, string Permission, string Credential);
    private sealed record Login(string Uid, string Password);

    public static void Run()
    {
        var port = int.Parse(Environment.GetEnvironmentVariable("PORT") ?? "4178");
        var origin = $"http://127.0.0.1:{port}";
        var catalog = Path.GetFullPath(Environment.GetEnvironmentVariable("WAREHOUSE_CATALOG") ?? "../catalog");
        var connection = Configuration.GetDataBaseConnectionStringsList().Single();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options => {
            options.Listen(System.Net.IPAddress.Loopback, port);
            options.Limits.MaxRequestBodySize = 8192;
        });
        builder.Services.AddRateLimiter(options => {
            options.RejectionStatusCode = 429;
            options.AddFixedWindowLimiter("login", limit => {
                limit.PermitLimit = 20;
                limit.Window = TimeSpan.FromMinutes(1);
            });
        });
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 256 });
        var cookie = $"warehouse_{port}";
        var app = builder.Build();
        app.Use(async (ctx, next) => {
            ctx.Response.Headers.CacheControl = "no-store";
            ctx.Response.Headers.XContentTypeOptions = "nosniff";
            ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
            var req = ctx.Request;
            if (req.Host.Value != $"127.0.0.1:{port}" ||
                (req.Method == "POST" && (req.Headers.Origin != origin || !req.HasJsonContentType())))
            {
                ctx.Response.StatusCode = 403;
                return;
            }
            try { await next(); }
            catch (Exception error) when (!ctx.Response.HasStarted) {
                Console.Error.WriteLine("Request failed: " + error.GetType().Name + " " + (error.GetBaseException() as MySql.Data.MySqlClient.MySqlException)?.Number);
                ctx.Response.StatusCode = error is BadHttpRequestException ? 400 : 503;
                await ctx.Response.WriteAsJsonAsync(new { error = "Request failed. Refresh and try again." });
            }
        });
        var files = new PhysicalFileProvider(Path.GetFullPath("dist"));
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        app.UseRouting();
        app.UseRateLimiter();
        void Forget(HttpContext ctx) {
            if (ctx.Request.Cookies[cookie] is string old) cache.Remove(old);
            ctx.Response.Cookies.Delete(cookie);
        }
        if (Environment.GetEnvironmentVariable("WAREHOUSE_DEMO_RUN") is { Length: 32 } run &&
            new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(connection).Database == "warehouse_demo")
            app.MapGet("/demo-run", () => Results.Text(run));
        app.MapPost("/login", (Login input, HttpContext ctx) => {
            Forget(ctx);
            using var db = new Database(connection);
            var account = new AccountController(db);
            var ui = new UIController(account, db);
            if (!account.Login(input.Uid, input.Password, ui)) return Results.Unauthorized();
            var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var ttl = TimeSpan.FromMinutes(30);
            cache.Set(key, new Session(account.GetUid(), account.AccountId, ui.PermissionCode, account.SessionCredential),
                new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = ttl });
            ctx.Response.Cookies.Append(cookie, key, new CookieOptions {
                HttpOnly = true, SameSite = SameSiteMode.Strict, MaxAge = ttl, Path = "/"
            });
            return Results.Ok();
        }).RequireRateLimiting("login");
        app.MapPost("/logout", (HttpContext ctx) => { Forget(ctx); return Results.Ok(); });
        IResult Authenticated(HttpContext ctx, Func<Workspace, IResult> action)
        {
            if (ctx.Request.Cookies[cookie] is not string key || !cache.TryGetValue<Session>(key, out var session))
                return Results.Unauthorized();
            using var db = new Database(connection);
            var account = new AccountController(db);
            var ui = new UIController(account, db);
            if (!account.Resume(session.User, session.Credential, session.Account, session.Permission, ui)) {
                Forget(ctx);
                return Results.Unauthorized();
            }
            return action(new Workspace(db, account, ui, catalog));
        }
        app.MapGet("/api", (HttpContext ctx) => Authenticated(ctx, w => Results.Ok(w.Read())));
        app.MapGet("/products/{sku}.png", (HttpContext ctx, string sku) =>
            Authenticated(ctx, w => w.Photo(sku)));
        app.MapPost("/staff", (HttpContext ctx, StaffCommand command) =>
            Authenticated(ctx, w => w.Staff(command)));
        app.MapPost("/operations", (HttpContext ctx, Change change) =>
            Authenticated(ctx, w => w.Apply(change)));
        Console.WriteLine("Warehouse at " + origin);
        app.Run();
    }
}
