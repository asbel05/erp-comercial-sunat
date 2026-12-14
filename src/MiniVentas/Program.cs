using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using MiniVentas.Data;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models;
using MiniVentas.Security;
using MiniVentas.Services;
using System.Globalization;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

var culturaPeru = new CultureInfo("es-PE")
{
    NumberFormat =
    {
        NumberDecimalSeparator = ".",
        CurrencyDecimalSeparator = ".",
        NumberGroupSeparator = ",",
        CurrencyGroupSeparator = ","
    }
};

CultureInfo.DefaultThreadCurrentCulture = culturaPeru;
CultureInfo.DefaultThreadCurrentUICulture = culturaPeru;

builder.Services.AddControllersWithViews();

builder.Services.AddAntiforgery(opciones =>
{
    opciones.Cookie.Name = "MiniVentas.Csrf";
    opciones.Cookie.HttpOnly = true;
    opciones.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    opciones.Cookie.SameSite = SameSiteMode.Strict;
});

builder.Services.AddRateLimiter(opciones =>
{
    opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    opciones.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Demasiados intentos de inicio de sesión. Espera un minuto antes de volver a intentarlo.",
            cancellationToken);
    };

    opciones.AddPolicy("LoginRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "desconocido",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 8,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddSingleton<ConexionBD>();
builder.Services.AddScoped<UsuarioDao>();
builder.Services.AddScoped<ProductoDao>();
builder.Services.AddScoped<ClienteDao>();
builder.Services.AddScoped<TiendaDao>();
builder.Services.AddScoped<VentaDao>();
builder.Services.AddScoped<ComprobanteDao>();
builder.Services.AddScoped<InventarioDao>();
builder.Services.AddScoped<IComprobanteSunatRepository, ComprobanteSunatRepository>();
builder.Services.AddScoped<ComprobanteSunatService>();
builder.Services.AddSingleton<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<ValidacionCookie>();
builder.Services.Configure<SunatOptions>(builder.Configuration.GetSection(SunatOptions.SectionName));
builder.Services.AddSingleton<UblInvoiceXmlBuilder>();
builder.Services.AddSingleton<SunatXmlSigner>();
builder.Services.AddHttpClient<ISunatClient, SunatBetaSoapClient>()
    .AddStandardResilienceHandler(opciones =>
    {
        opciones.Retry.MaxRetryAttempts = 2;
        opciones.AttemptTimeout.Timeout = TimeSpan.FromSeconds(15);
        opciones.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(30);
        opciones.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(45);
    });

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.LoginPath = "/Acceso/IniciarSesion";
        opciones.AccessDeniedPath = "/Acceso/Denegado";
        opciones.ExpireTimeSpan = TimeSpan.FromHours(8);
        opciones.SlidingExpiration = true;
        opciones.Cookie.Name = "MiniVentas.Auth";
        opciones.Cookie.HttpOnly = true;
        opciones.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        opciones.Cookie.SameSite = SameSiteMode.Lax;
        opciones.EventsType = typeof(ValidacionCookie);
    });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var dao = scope.ServiceProvider.GetRequiredService<UsuarioDao>();
    var tiendaDao = scope.ServiceProvider.GetRequiredService<TiendaDao>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>();
    await dao.AsegurarUsuarioAdmin(hasher, tiendaDao);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(culturaPeru),
    SupportedCultures = [culturaPeru],
    SupportedUICultures = [culturaPeru]
});

app.UseHttpsRedirection();
app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
