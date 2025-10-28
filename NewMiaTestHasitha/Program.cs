using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.FluentUI.AspNetCore.Components;
using NewMiaTestHasitha;
using NewMiaTestHasitha.Components;
using NewMiaTestHasitha.Interop.TeamsSDK;
using NewMiaTestHasitha.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Add Controllers with Views (required for MVC Controller actions that return views)
builder.Services.AddControllersWithViews();

var config = builder.Configuration.Get<ConfigOptions>();
builder.Services.AddTeamsFx(config.TeamsFx.Authentication);
builder.Services.AddScoped<MicrosoftTeams>();

// Add Redis Cache
var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ??
                           builder.Configuration["Redis:ConnectionString"] ??
                           "localhost:6379";
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnectionString;
    options.InstanceName = "NewMiaTestHasitha";
});

// Add Session Service
builder.Services.AddScoped<ISessionService, SessionService>();

// Add JavaScript Service
builder.Services.AddScoped<IJavaScriptService, JavaScriptService>();

// Add Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = MicrosoftAccountDefaults.AuthenticationScheme;
})
.AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
{
    options.LoginPath = "/auth/login";
    options.LogoutPath = "/auth/logout";
    options.AccessDeniedPath = "/auth/login";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(1);
    options.Cookie.SameSite = SameSiteMode.None;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
})
.AddMicrosoftAccount(MicrosoftAccountDefaults.AuthenticationScheme, options =>
{
    options.ClientId = builder.Configuration["MicrosoftAuth:ClientId"] ?? "";
    options.ClientSecret = builder.Configuration["MicrosoftAuth:ClientSecret"] ?? "";
    options.CallbackPath = builder.Configuration["MicrosoftAuth:CallbackPath"] ?? "/auth/callback";

    // Request additional scopes
    options.Scope.Add("https://graph.microsoft.com/User.Read");
    options.Scope.Add("https://graph.microsoft.com/openid");
    options.Scope.Add("https://graph.microsoft.com/profile");
    options.Scope.Add("https://graph.microsoft.com/email");

    // Save tokens for later use
    options.SaveTokens = true;

    // Configure token endpoints
    options.AuthorizationEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize";
    options.TokenEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/token";
    options.UserInformationEndpoint = "https://graph.microsoft.com/v1.0/me";
});

builder.Services.AddControllers();
builder.Services.AddHttpClient("WebClient", client => client.Timeout = TimeSpan.FromSeconds(600));
builder.Services.AddHttpContextAccessor();
builder.Services.AddAntiforgery(o => o.SuppressXFrameOptionsHeader = true);

builder.Services.AddSingleton<LibraryConfiguration>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseStaticFiles();

app.UseRouting();
app.UseAntiforgery();
app.UseAuthentication();
app.UseAuthorization();

// Add custom authentication middleware
app.UseMiddleware<NewMiaTestHasitha.Middleware.AuthenticationMiddleware>();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode(o => o.ContentSecurityFrameAncestorsPolicy = "'self' *");

app.MapControllers();

app.Run();