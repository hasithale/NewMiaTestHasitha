using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.MicrosoftAccount;
using Microsoft.AspNetCore.Mvc;
using NewMiaTestHasitha.Models;
using NewMiaTestHasitha.Services;
using System.Security.Claims;
using System.Text.Json;

namespace NewMiaTestHasitha.Controllers
{
    public class TeamsLoginRequest
    {
        public string Code { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string RedirectUri { get; set; } = string.Empty;
        public string CodeVerifier { get; set; } = string.Empty;
    }

    public class MiHCMCallbackRequest
    {
        public string Code { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string DualSessionId { get; set; } = string.Empty;
        public string CodeVerifier { get; set; } = string.Empty;
        public string RedirectUri { get; set; } = string.Empty;
    }

    public class MiHCMTokenResult
    {
        public string UserId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
    }

    [Route("auth")]
    public class AuthController : Controller
    {
        private readonly ISessionService _sessionService;
        private readonly ILogger<AuthController> _logger;
        private readonly IConfiguration _configuration;

        public AuthController(
            ISessionService sessionService,
            ILogger<AuthController> logger,
            IConfiguration configuration)
        {
            _sessionService = sessionService;
            _logger = logger;
            _configuration = configuration;
        }

        [HttpGet("login")]
        public IActionResult Login(string? returnUrl = null)
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action("Callback", "Auth", new { returnUrl }),
                Items = { { "scheme", MicrosoftAccountDefaults.AuthenticationScheme } }
            };

            return Challenge(properties, MicrosoftAccountDefaults.AuthenticationScheme);
        }

        [HttpGet("callback")]
        public async Task<IActionResult> Callback(string? returnUrl = null)
        {
            try
            {
                var authenticateResult = await HttpContext.AuthenticateAsync(MicrosoftAccountDefaults.AuthenticationScheme);

                if (!authenticateResult.Succeeded)
                {
                    _logger.LogError("Authentication failed: {Error}", authenticateResult.Failure?.Message);
                    return RedirectToAction("LoginFailed");
                }

                var claims = authenticateResult.Principal?.Claims;
                if (claims == null)
                {
                    _logger.LogError("No claims found in authentication result");
                    return RedirectToAction("LoginFailed");
                }

                // Extract user information from claims
                var userId = claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value ?? "";
                var email = claims.FirstOrDefault(c => c.Type == ClaimTypes.Email)?.Value ?? "";
                var name = claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value ?? "";

                // Get access token
                var accessToken = await HttpContext.GetTokenAsync("access_token") ?? "";
                var refreshToken = await HttpContext.GetTokenAsync("refresh_token") ?? "";

                // Create user session
                var userSession = new UserSession
                {
                    UserId = userId,
                    Email = email,
                    Name = name,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    ExpiresAt = DateTime.UtcNow.AddHours(1) // Microsoft tokens typically expire in 1 hour
                };

                // Save session to Redis
                var sessionId = await _sessionService.CreateSessionAsync(userSession);

                // Set session cookie
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.None,
                    Expires = DateTimeOffset.UtcNow.AddHours(1)
                };

                Response.Cookies.Append("SessionId", sessionId, cookieOptions);

                _logger.LogInformation("User {Email} successfully authenticated with session {SessionId}", email, sessionId);

                // Redirect to the tab page or return URL
                var redirectUrl = !string.IsNullOrEmpty(returnUrl) ? returnUrl : "/tab";
                return Redirect(redirectUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing authentication callback");
                return RedirectToAction("LoginFailed");
            }
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            try
            {
                var sessionId = Request.Cookies["SessionId"];

                if (!string.IsNullOrEmpty(sessionId))
                {
                    await _sessionService.DeleteSessionAsync(sessionId);
                    Response.Cookies.Delete("SessionId");
                }

                await HttpContext.SignOutAsync();

                _logger.LogInformation("User logged out, session {SessionId} deleted", sessionId);

                return Ok(new { success = true, message = "Logged out successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during logout");
                return StatusCode(500, new { success = false, message = "Logout failed" });
            }
        }

        [HttpGet("status")]
        public async Task<IActionResult> GetAuthStatus()
        {
            try
            {
                var sessionId = Request.Cookies["SessionId"];

                if (string.IsNullOrEmpty(sessionId))
                {
                    return Ok(new { authenticated = false });
                }

                var userSession = await _sessionService.GetSessionAsync(sessionId);

                if (userSession == null)
                {
                    Response.Cookies.Delete("SessionId");
                    return Ok(new { authenticated = false });
                }

                return Ok(new
                {
                    authenticated = true,
                    user = new
                    {
                        userId = userSession.UserId,
                        email = userSession.Email,
                        name = userSession.Name
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking authentication status");
                return Ok(new { authenticated = false });
            }
        }

        [HttpGet("user")]
        public async Task<IActionResult> GetCurrentUser()
        {
            try
            {
                var sessionId = Request.Cookies["SessionId"];

                if (string.IsNullOrEmpty(sessionId))
                {
                    return Unauthorized(new { error = "Not authenticated" });
                }

                var userSession = await _sessionService.GetSessionAsync(sessionId);

                if (userSession == null)
                {
                    Response.Cookies.Delete("SessionId");
                    return Unauthorized(new { error = "Session expired" });
                }

                return Ok(new
                {
                    userId = userSession.UserId,
                    email = userSession.Email,
                    name = userSession.Name,
                    sessionCreated = userSession.CreatedAt,
                    sessionExpires = userSession.ExpiresAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting current user");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpGet("login-failed")]
        public IActionResult LoginFailed()
        {
            return View();
        }

        [HttpGet("config-debug")]
        public IActionResult GetConfigDebug()
        {
            try
            {
                var config = new
                {
                    ClientId = _configuration["MicrosoftAuth:ClientId"],
                    TenantId = _configuration["MicrosoftAuth:TenantId"],
                    HasClientSecret = !string.IsNullOrEmpty(_configuration["MicrosoftAuth:ClientSecret"]),
                    CallbackPath = _configuration["MicrosoftAuth:CallbackPath"],
                    MiHCMAuthority = _configuration["MiHCMAuth:Authority"],
                    MiHCMClientId = _configuration["MiHCMAuth:ClientId"],
                    RedisConnectionString = !string.IsNullOrEmpty(_configuration["Redis:ConnectionString"]) ? "Configured" : "Not configured",
                    Environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                };

                return Ok(config);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting configuration debug info");
                return StatusCode(500, new { error = "Failed to get config" });
            }
        }

        // MiHCM Authentication Endpoints
        [HttpGet("mihcm-login")]
        public IActionResult MiHCMLogin(string? returnUrl = null, string? dualSessionId = null)
        {
            var properties = new AuthenticationProperties
            {
                RedirectUri = Url.Action("MiHCMCallback", "Auth", new { returnUrl, dualSessionId }),
                Items = { { "scheme", "MiHCM" } }
            };

            // Store dual session ID in properties for callback
            if (!string.IsNullOrEmpty(dualSessionId))
            {
                properties.Items["dual_session_id"] = dualSessionId;
            }

            return Challenge(properties, "MiHCM");
        }

        [HttpPost("mihcm-callback")]
        public async Task<IActionResult> MiHCMCallback([FromBody] MiHCMCallbackRequest request)
        {
            try
            {
                _logger.LogInformation("POST MiHCM callback received");

                if (request == null)
                {
                    _logger.LogError("POST MiHCM callback: Request is null");
                    return BadRequest(new { error = "Request is null" });
                }

                _logger.LogInformation("POST MiHCM callback - Code: {HasCode}, State: {State}, DualSessionId: {DualSessionId}, CodeVerifier: {HasCodeVerifier}",
                    !string.IsNullOrEmpty(request.Code),
                    request.State,
                    request.DualSessionId,
                    !string.IsNullOrEmpty(request.CodeVerifier));

                if (string.IsNullOrEmpty(request.Code))
                {
                    _logger.LogError("POST MiHCM callback: Authorization code is missing");
                    return BadRequest(new { error = "Authorization code is required" });
                }

                if (string.IsNullOrEmpty(request.DualSessionId))
                {
                    return BadRequest(new { error = "Dual session ID is required" });
                }

                // Verify dual session exists
                var dualSession = await _sessionService.GetDualSessionAsync(request.DualSessionId);
                if (dualSession?.MicrosoftSession == null)
                {
                    return BadRequest(new { error = "Invalid or expired dual session" });
                }

                // Exchange authorization code for tokens
                var tokenResult = await ExchangeMiHCMCodeForTokens(request);
                if (tokenResult == null)
                {
                    return BadRequest(new { error = "Failed to exchange authorization code for tokens" });
                }

                // Create MiHCM user session
                var mihcmSession = new MiHCMUserSession
                {
                    UserId = tokenResult.UserId,
                    Name = tokenResult.Name,
                    Role = tokenResult.Role,
                    AccessToken = tokenResult.AccessToken,
                    RefreshToken = tokenResult.RefreshToken,
                    ExpiresAt = DateTime.UtcNow.AddHours(1)
                };

                // Add MiHCM session to dual session
                var updatedDualSessionId = await _sessionService.AddMiHCMSessionAsync(request.DualSessionId, mihcmSession);

                if (!string.IsNullOrEmpty(updatedDualSessionId))
                {
                    _logger.LogInformation("MiHCM authentication completed successfully for dual session: {DualSessionId}", request.DualSessionId);

                    return Ok(new
                    {
                        success = true,
                        dualSessionId = request.DualSessionId,
                        user = new
                        {
                            userId = mihcmSession.UserId,
                            name = mihcmSession.Name,
                            role = mihcmSession.Role
                        }
                    });
                }
                else
                {
                    return BadRequest(new { error = "Failed to update dual session with MiHCM authentication" });
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing MiHCM callback");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpGet("mihcm-callback")]
        public async Task<IActionResult> MiHCMCallbackGet(string? returnUrl = null, string? dualSessionId = null)
        {
            try
            {
                _logger.LogInformation("GET MiHCM callback received - ReturnUrl: {ReturnUrl}, DualSessionId: {DualSessionId}", returnUrl, dualSessionId);

                var authenticateResult = await HttpContext.AuthenticateAsync("MiHCM");

                _logger.LogInformation("MiHCM authentication result - Succeeded: {Succeeded}, Scheme: {Scheme}",
                    authenticateResult.Succeeded,
                    authenticateResult.Ticket?.AuthenticationScheme);

                if (!authenticateResult.Succeeded)
                {
                    _logger.LogError("GET MiHCM authentication failed: {Error}", authenticateResult.Failure?.Message);
                    _logger.LogError("GET MiHCM authentication failure details: {Exception}", authenticateResult.Failure);
                    return RedirectToAction("MiHCMLoginFailed");
                }

                var claims = authenticateResult.Principal?.Claims;
                if (claims == null)
                {
                    _logger.LogError("No claims found in MiHCM authentication result");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                // Extract user information from claims
                var userId = claims.FirstOrDefault(c => c.Type == "sub")?.Value ??
                            claims.FirstOrDefault(c => c.Type == ClaimTypes.NameIdentifier)?.Value ?? "";
                var name = claims.FirstOrDefault(c => c.Type == "name")?.Value ??
                          claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)?.Value ?? "";
                var role = claims.FirstOrDefault(c => c.Type == "role")?.Value ??
                          claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value ?? "";

                // Get access token
                var accessToken = await HttpContext.GetTokenAsync("MiHCM", "access_token") ?? "";
                var refreshToken = await HttpContext.GetTokenAsync("MiHCM", "refresh_token") ?? "";

                // Create MiHCM user session
                var mihcmSession = new MiHCMUserSession
                {
                    UserId = userId,
                    Name = name,
                    Role = role,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    ExpiresAt = DateTime.UtcNow.AddHours(1) // Default expiration
                };

                // Get dual session ID from properties or cookie
                var storedDualSessionId = dualSessionId ??
                                        authenticateResult.Properties?.Items["dual_session_id"] ??
                                        Request.Cookies["DualSessionId"];

                if (string.IsNullOrEmpty(storedDualSessionId))
                {
                    _logger.LogError("No dual session ID found for MiHCM authentication");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                // Add MiHCM session to dual session
                await _sessionService.AddMiHCMSessionAsync(storedDualSessionId, mihcmSession);

                // Update dual session cookie
                var cookieOptions = new CookieOptions
                {
                    HttpOnly = true,
                    Secure = true,
                    SameSite = SameSiteMode.None,
                    Expires = DateTimeOffset.UtcNow.AddHours(2)
                };

                Response.Cookies.Append("DualSessionId", storedDualSessionId, cookieOptions);

                _logger.LogInformation("User {Name} successfully authenticated with MiHCM in dual session {DualSessionId}",
                    name, storedDualSessionId);

                // Redirect to the tab page or return URL
                var redirectUrl = !string.IsNullOrEmpty(returnUrl) ? returnUrl : "/tab";
                return Redirect(redirectUrl);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing MiHCM authentication callback");
                return RedirectToAction("MiHCMLoginFailed");
            }
        }

        [HttpGet("mihcm-login-failed")]
        public IActionResult MiHCMLoginFailed()
        {
            return View();
        }

        [HttpGet("dual-auth-status")]
        public async Task<IActionResult> GetDualAuthStatus()
        {
            try
            {
                var dualSessionId = Request.Cookies["DualSessionId"];

                if (string.IsNullOrEmpty(dualSessionId))
                {
                    return Ok(new
                    {
                        hasMicrosoftAuth = false,
                        hasMiHCMAuth = false,
                        isFullyAuthenticated = false
                    });
                }

                var dualSession = await _sessionService.GetDualSessionAsync(dualSessionId);

                if (dualSession == null)
                {
                    Response.Cookies.Delete("DualSessionId");
                    return Ok(new
                    {
                        hasMicrosoftAuth = false,
                        hasMiHCMAuth = false,
                        isFullyAuthenticated = false
                    });
                }

                return Ok(new
                {
                    hasMicrosoftAuth = dualSession.HasMicrosoftAuth,
                    hasMiHCMAuth = dualSession.HasMiHCMAuth,
                    isFullyAuthenticated = dualSession.IsFullyAuthenticated,
                    microsoftUser = dualSession.HasMicrosoftAuth ? new
                    {
                        userId = dualSession.MicrosoftSession?.UserId,
                        email = dualSession.MicrosoftSession?.Email,
                        name = dualSession.MicrosoftSession?.Name
                    } : null,
                    mihcmUser = dualSession.HasMiHCMAuth ? new
                    {
                        userId = dualSession.MiHCMSession?.UserId,
                        name = dualSession.MiHCMSession?.Name,
                        role = dualSession.MiHCMSession?.Role
                    } : null
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking dual authentication status");
                return Ok(new
                {
                    hasMicrosoftAuth = false,
                    hasMiHCMAuth = false,
                    isFullyAuthenticated = false
                });
            }
        }

        // Teams OAuth2 endpoints for popup flow
        [HttpPost("teams-login")]
        public async Task<IActionResult> TeamsLogin([FromBody] TeamsLoginRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request?.Code))
                {
                    return BadRequest(new { error = "Authorization code is required" });
                }

                // Exchange code for tokens using Microsoft Graph
                var clientId = _configuration["MicrosoftAuth:ClientId"];
                var clientSecret = _configuration["MicrosoftAuth:ClientSecret"];
                var tenantId = _configuration["MicrosoftAuth:TenantId"] ?? "common";

                var tokenRequest = new Dictionary<string, string>
                {
                    ["client_id"] = clientId ?? "",
                    ["client_secret"] = clientSecret ?? "",
                    ["code"] = request.Code,
                    ["grant_type"] = "authorization_code",
                    ["redirect_uri"] = request.RedirectUri,
                    ["scope"] = "https://graph.microsoft.com/User.Read openid profile email",
                    ["code_verifier"] = request.CodeVerifier
                };

                _logger.LogInformation("Attempting token exchange for client {ClientId} with tenant {TenantId}",
                    clientId, tenantId);

                using var httpClient = new HttpClient();
                var tokenEndpoint = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token";
                var tokenResponse = await httpClient.PostAsync(tokenEndpoint, new FormUrlEncodedContent(tokenRequest));

                if (!tokenResponse.IsSuccessStatusCode)
                {
                    var errorContent = await tokenResponse.Content.ReadAsStringAsync();
                    _logger.LogError("Token exchange failed. Status: {StatusCode}, Response: {Error}",
                        tokenResponse.StatusCode, errorContent);

                    // Log the request details for debugging
                    _logger.LogError("Token request details - ClientId: {ClientId}, RedirectUri: {RedirectUri}, CodeLength: {CodeLength}",
                        clientId, request.RedirectUri, request.Code?.Length ?? 0);

                    return BadRequest(new { error = "Token exchange failed", details = errorContent });
                }

                var tokenJson = await tokenResponse.Content.ReadAsStringAsync();
                var tokenData = JsonSerializer.Deserialize<Dictionary<string, object>>(tokenJson);

                var accessToken = tokenData?["access_token"]?.ToString() ?? "";
                var refreshToken = tokenData?.ContainsKey("refresh_token") == true ? tokenData["refresh_token"]?.ToString() ?? "" : "";

                // Get user info from Microsoft Graph
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                var userResponse = await httpClient.GetAsync("https://graph.microsoft.com/v1.0/me");

                if (!userResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to get user info from Microsoft Graph");
                    return BadRequest(new { error = "Failed to get user info" });
                }

                var userJson = await userResponse.Content.ReadAsStringAsync();
                var userData = JsonSerializer.Deserialize<Dictionary<string, object>>(userJson);

                var userId = userData?["id"]?.ToString() ?? "";
                var email = userData?["mail"]?.ToString() ?? userData?["userPrincipalName"]?.ToString() ?? "";
                var name = userData?["displayName"]?.ToString() ?? "";

                // Create user session
                var userSession = new UserSession
                {
                    UserId = userId,
                    Email = email,
                    Name = name,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken,
                    ExpiresAt = DateTime.UtcNow.AddHours(1)
                };

                // Save Microsoft session to dual auth session
                var dualSessionId = await _sessionService.CreateOrUpdateMicrosoftSessionAsync(null, userSession);

                // Return session info for the popup
                return Ok(new
                {
                    success = true,
                    dualSessionId = dualSessionId,
                    user = new
                    {
                        userId = userId,
                        email = email,
                        name = name
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing Teams OAuth login");
                return StatusCode(500, new { error = "Internal server error" });
            }
        }

        [HttpGet("dual-status")]
        public async Task<IActionResult> CheckDualStatus()
        {
            try
            {
                // Get dual session ID from cookie
                if (!Request.Cookies.TryGetValue("DualSessionId", out var dualSessionId) ||
                    string.IsNullOrEmpty(dualSessionId))
                {
                    return Ok(new { isDualAuthenticated = false, error = "No dual session found" });
                }

                var dualSession = await _sessionService.GetDualSessionAsync(dualSessionId);
                if (dualSession == null)
                {
                    return Ok(new { isDualAuthenticated = false, error = "Dual session not found or expired" });
                }

                var hasMicrosoft = dualSession.MicrosoftSession != null && !dualSession.MicrosoftSession.IsExpired;
                var hasMiHCM = dualSession.MiHCMSession != null && !dualSession.MiHCMSession.IsExpired;
                var isDualAuthenticated = hasMicrosoft && hasMiHCM;

                return Ok(new
                {
                    isDualAuthenticated = isDualAuthenticated,
                    hasMicrosoftAuth = hasMicrosoft,
                    hasMiHCMAuth = hasMiHCM,
                    dualSessionId = dualSessionId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking dual authentication status");
                return Ok(new { isDualAuthenticated = false, error = "Internal server error" });
            }
        }

        private async Task<MiHCMTokenResult> ExchangeMiHCMCodeForTokens(MiHCMCallbackRequest request)
        {
            try
            {
                var authority = _configuration["MiHCMAuth:Authority"] ?? "https://qalogin.mihcm.com";
                var clientId = _configuration["MiHCMAuth:ClientId"] ?? "mia_2_0-test-hasitha";
                var clientSecret = _configuration["MiHCMAuth:ClientSecret"] ?? "secret";

                _logger.LogInformation("MiHCM Token Exchange - Authority: {Authority}, ClientId: {ClientId}, HasSecret: {HasSecret}",
                    authority, clientId, !string.IsNullOrEmpty(clientSecret));

                var tokenRequest = new Dictionary<string, string>
                {
                    ["client_id"] = clientId,
                    ["client_secret"] = clientSecret,
                    ["code"] = request.Code,
                    ["grant_type"] = "authorization_code",
                    ["redirect_uri"] = request.RedirectUri
                };

                // Add PKCE code_verifier if provided
                if (!string.IsNullOrEmpty(request.CodeVerifier))
                {
                    tokenRequest["code_verifier"] = request.CodeVerifier;
                }

                using var httpClient = new HttpClient();
                var tokenEndpoint = $"{authority.TrimEnd('/')}/connect/token";

                _logger.LogInformation("MiHCM Token request to: {TokenEndpoint}", tokenEndpoint);
                _logger.LogInformation("Token request parameters: {Parameters}",
                    string.Join(", ", tokenRequest.Where(x => x.Key != "client_secret" && x.Key != "code").Select(x => $"{x.Key}={x.Value}")));

                var tokenResponse = await httpClient.PostAsync(tokenEndpoint, new FormUrlEncodedContent(tokenRequest));

                var errorContent = await tokenResponse.Content.ReadAsStringAsync();
                _logger.LogInformation("MiHCM token response - Status: {StatusCode}, Content: {Content}",
                    tokenResponse.StatusCode, errorContent.Substring(0, Math.Min(500, errorContent.Length)));

                if (!tokenResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("MiHCM token exchange failed. Status: {StatusCode}, Response: {Error}",
                        tokenResponse.StatusCode, errorContent);
                    return null;
                }

                var tokenJson = errorContent; // We already read it above
                var tokenData = JsonSerializer.Deserialize<Dictionary<string, object>>(tokenJson);

                var accessToken = tokenData?["access_token"]?.ToString() ?? "";
                var refreshToken = tokenData?.ContainsKey("refresh_token") == true ? tokenData["refresh_token"]?.ToString() ?? "" : "";

                _logger.LogInformation("MiHCM tokens received - HasAccessToken: {HasAccessToken}, HasRefreshToken: {HasRefreshToken}",
                    !string.IsNullOrEmpty(accessToken), !string.IsNullOrEmpty(refreshToken));

                // Get user info from MiHCM using the access token
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                var userInfoEndpoint = $"{authority.TrimEnd('/')}/connect/userinfo";

                _logger.LogInformation("Requesting user info from: {UserInfoEndpoint}", userInfoEndpoint);
                var userResponse = await httpClient.GetAsync(userInfoEndpoint);

                var userContent = await userResponse.Content.ReadAsStringAsync();
                _logger.LogInformation("UserInfo response - Status: {StatusCode}, Content: {Content}",
                    userResponse.StatusCode, userContent.Substring(0, Math.Min(300, userContent.Length)));

                if (!userResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("Failed to get user info from MiHCM - Status: {StatusCode}, Response: {Response}",
                        userResponse.StatusCode, userContent);
                    return null;
                }

                var userJson = userContent; // We already read it above
                var userData = JsonSerializer.Deserialize<Dictionary<string, object>>(userJson);

                var userId = userData?["sub"]?.ToString() ?? "";
                var name = userData?["name"]?.ToString() ?? userData?["given_name"]?.ToString() ?? "";
                var role = userData?["role"]?.ToString() ?? "";

                _logger.LogInformation("MiHCM user info extracted - UserId: {UserId}, Name: {Name}, Role: {Role}",
                    userId, name, role);

                return new MiHCMTokenResult
                {
                    UserId = userId,
                    Name = name,
                    Role = role,
                    AccessToken = accessToken,
                    RefreshToken = refreshToken
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exchanging MiHCM code for tokens");
                return null;
            }
        }
    }
}