using Microsoft.AspNetCore.Mvc;
using NewMiaTestHasitha.Models;
using NewMiaTestHasitha.Services;
using System.Text.Json;

namespace NewMiaTestHasitha.Controllers
{
    [ApiController] // No [Route] attribute - uses action-level routing
    public class OpenIdConnectController : Controller
    {
        private readonly ILogger<OpenIdConnectController> _logger;
        private readonly ISessionService _sessionService;

        public OpenIdConnectController(ILogger<OpenIdConnectController> logger, ISessionService sessionService)
        {
            _logger = logger;
            _sessionService = sessionService;
        }


        [HttpGet("signin-oidc")]
        public async Task<IActionResult> MiHCMSignInCallback([FromQuery] string code, [FromQuery] string state, [FromQuery] string? error, [FromQuery] string? error_description)
        {
            try
            {
                _logger.LogInformation("MiHCM signin-oidc callback received. Code: {Code}, State: {State}, Error: {Error}",
                    code?.Substring(0, Math.Min(10, code?.Length ?? 0)) + "...", state, error);

                // Handle OAuth errors
                if (!string.IsNullOrEmpty(error))
                {
                    _logger.LogError("MiHCM OAuth error: {Error} - {Description}", error, error_description);
                    return RedirectToAction("MiHCMLoginFailed");
                }

                if (string.IsNullOrEmpty(code))
                {
                    _logger.LogError("MiHCM callback: Authorization code is missing");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                if (string.IsNullOrEmpty(state))
                {
                    _logger.LogError("MiHCM callback: State parameter is missing");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                // Use state as dualSessionId
                var dualSessionId = state;

                // Check if dual session exists
                var existingSession = await _sessionService.GetDualSessionAsync(dualSessionId);
                if (existingSession == null)
                {
                    _logger.LogError("MiHCM callback: Dual session {DualSessionId} not found", dualSessionId);
                    return RedirectToAction("MiHCMLoginFailed");
                }

                _logger.LogInformation("Found existing dual session. Microsoft auth: {HasMicrosoft}",
                    existingSession.MicrosoftSession != null);

                // Exchange authorization code for tokens (without code_verifier for now)
                _logger.LogInformation("Starting token exchange for MiHCM");
                var tokenResponse = await ExchangeMiHCMCodeForTokens(code);

                if (tokenResponse == null)
                {
                    _logger.LogError("MiHCM token exchange failed");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                _logger.LogInformation("Token exchange successful. Creating MiHCM session");

                // Create MiHCM session
                var miHCMSession = new MiHCMUserSession
                {
                    UserId = tokenResponse.UserId,
                    Name = tokenResponse.Name,
                    Role = tokenResponse.Role,
                    AccessToken = tokenResponse.AccessToken,
                    RefreshToken = tokenResponse.RefreshToken,
                    ExpiresAt = DateTime.UtcNow.AddHours(1)
                };

                // Add MiHCM session to dual session
                _logger.LogInformation("Adding MiHCM session to dual session {DualSessionId}", dualSessionId);
                var sessionId = await _sessionService.AddMiHCMSessionAsync(dualSessionId, miHCMSession);

                if (string.IsNullOrEmpty(sessionId))
                {
                    _logger.LogError("Failed to add MiHCM session to dual session");
                    return RedirectToAction("MiHCMLoginFailed");
                }

                _logger.LogInformation("MiHCM authentication completed successfully. Session: {SessionId}", sessionId);

                // Return success page that closes the popup (for Teams)
                return View("~/Views/Auth/MiHCMLoginSuccess.cshtml", new { DualSessionId = dualSessionId });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error during MiHCM signin-oidc callback: {Message}", ex.Message);
                return RedirectToAction("MiHCMLoginFailed");
            }
        }


        private async Task<MiHCMTokenResponse?> ExchangeMiHCMCodeForTokens(string code)
        {
            try
            {
                var authority = "https://qalogin.mihcm.com";
                var clientId = "mia_2_0-test-hasitha";
                var clientSecret = "secret";
                var redirectUri = $"{Request.Scheme}://{Request.Host}/signin-oidc";

                _logger.LogInformation("MiHCM Simple Token Exchange - Authority: {Authority}, ClientId: {ClientId}", authority, clientId);

                var tokenRequest = new List<KeyValuePair<string, string>>
                {
                    new("grant_type", "authorization_code"),
                    new("client_id", clientId),
                    new("client_secret", clientSecret),
                    new("code", code),
                    new("redirect_uri", redirectUri)
                };

                var httpClient = new HttpClient();
                var response = await httpClient.PostAsync($"{authority}/connect/token", new FormUrlEncodedContent(tokenRequest));
                var responseContent = await response.Content.ReadAsStringAsync();

                _logger.LogInformation("Token response status: {StatusCode}", response.StatusCode);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogError("Token exchange failed. Status: {Status}, Response: {Response}", response.StatusCode, responseContent);
                    return null;
                }

                var tokenResponse = JsonSerializer.Deserialize<JsonElement>(responseContent);
                var accessToken = tokenResponse.GetProperty("access_token").GetString();

                if (string.IsNullOrEmpty(accessToken))
                {
                    _logger.LogError("Access token is null or empty in response");
                    return null;
                }

                // Get user info
                httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                var userInfoResponse = await httpClient.GetAsync($"{authority}/connect/userinfo");
                var userInfoContent = await userInfoResponse.Content.ReadAsStringAsync();

                if (!userInfoResponse.IsSuccessStatusCode)
                {
                    _logger.LogError("UserInfo request failed. Status: {Status}, Response: {Response}", userInfoResponse.StatusCode, userInfoContent);
                    return null;
                }

                var userInfo = JsonSerializer.Deserialize<JsonElement>(userInfoContent);

                return new MiHCMTokenResponse
                {
                    AccessToken = accessToken,
                    UserId = userInfo.TryGetProperty("sub", out var sub) ? sub.GetString() ?? "" : "",
                    Email = userInfo.TryGetProperty("email", out var email) ? email.GetString() ?? "" : "",
                    Name = userInfo.TryGetProperty("name", out var name) ? name.GetString() ?? "" :
                           userInfo.TryGetProperty("preferred_username", out var username) ? username.GetString() ?? "" : "",
                    ExpiresIn = tokenResponse.TryGetProperty("expires_in", out var expires) ? expires.GetInt32() : 3600
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception during simple token exchange: {Message}", ex.Message);
                return null;
            }
        }
    }

    public class MiHCMTokenResponse
    {
        public string AccessToken { get; set; } = "";
        public string UserId { get; set; } = "";
        public string Email { get; set; } = "";
        public string Name { get; set; } = "";
        public string Role { get; set; } = "User"; // Default role
        public int ExpiresIn { get; set; }
        public string RefreshToken { get; set; } = "";
    }
}