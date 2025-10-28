using NewMiaTestHasitha.Services;

namespace NewMiaTestHasitha.Middleware
{
    public class AuthenticationMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<AuthenticationMiddleware> _logger;

        public AuthenticationMiddleware(RequestDelegate next, ILogger<AuthenticationMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context, ISessionService sessionService)
        {
            // Skip authentication for certain paths
            var path = context.Request.Path.Value?.ToLower() ?? "";
            
            if (ShouldSkipAuthentication(path))
            {
                await _next(context);
                return;
            }

            // Check for session cookie
            var sessionId = context.Request.Cookies["SessionId"];
            
            if (!string.IsNullOrEmpty(sessionId))
            {
                try
                {
                    var userSession = await sessionService.GetSessionAsync(sessionId);
                    
                    if (userSession != null && !userSession.IsExpired)
                    {
                        // Add user information to HttpContext for use in Blazor components
                        context.Items["UserId"] = userSession.UserId;
                        context.Items["UserEmail"] = userSession.Email;
                        context.Items["UserName"] = userSession.Name;
                        context.Items["UserSession"] = userSession;
                        context.Items["IsAuthenticated"] = true;
                    }
                    else
                    {
                        // Session expired, remove cookie
                        context.Response.Cookies.Delete("SessionId");
                        context.Items["IsAuthenticated"] = false;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error validating session {SessionId}", sessionId);
                    context.Items["IsAuthenticated"] = false;
                }
            }
            else
            {
                context.Items["IsAuthenticated"] = false;
            }

            await _next(context);
        }

        private static bool ShouldSkipAuthentication(string path)
        {
            var skipPaths = new[]
            {
                "/auth/",
                "/css/",
                "/js/",
                "/images/",
                "/favicon.ico",
                "/auth-start.html",
                "/auth-end.html",
                "/_blazor/",
                "/_framework/",
                "/api/"
            };

            return skipPaths.Any(skipPath => path.StartsWith(skipPath));
        }
    }
}