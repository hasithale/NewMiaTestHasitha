using Microsoft.JSInterop;

namespace NewMiaTestHasitha.Services
{
    public interface IJavaScriptService
    {
        Task<bool> CheckIfInTeamsAsync();
        Task<bool> CheckAuthenticationStatusAsync();
        Task InitializeTeamsAuthAsync(string clientId);
        Task InitializeMiHCMAuthAsync(string dualSessionId);
    }

    public class JavaScriptService : IJavaScriptService
    {
        private readonly IJSRuntime _jsRuntime;
        private readonly ILogger<JavaScriptService> _logger;

        public JavaScriptService(IJSRuntime jsRuntime, ILogger<JavaScriptService> logger)
        {
            _jsRuntime = jsRuntime;
            _logger = logger;
        }

        public async Task<bool> CheckIfInTeamsAsync()
        {
            try
            {
                return await _jsRuntime.InvokeAsync<bool>("checkIfInTeams");
            }
            catch (JSException jsEx)
            {
                _logger.LogWarning("JavaScript error in CheckIfInTeams: {Error}", jsEx.Message);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking if running in Teams");
                return false;
            }
        }

        public async Task<bool> CheckAuthenticationStatusAsync()
        {
            try
            {
                return await _jsRuntime.InvokeAsync<bool>("checkAuthenticationStatus");
            }
            catch (JSException jsEx)
            {
                _logger.LogWarning("JavaScript error in CheckAuthenticationStatus: {Error}", jsEx.Message);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking authentication status via JavaScript");
                return false;
            }
        }

        public async Task InitializeTeamsAuthAsync(string clientId)
        {
            try
            {
                await _jsRuntime.InvokeVoidAsync("initializeTeamsAuth", clientId);
            }
            catch (JSException jsEx)
            {
                _logger.LogWarning("JavaScript error in InitializeTeamsAuth: {Error}", jsEx.Message);
                throw new InvalidOperationException("Failed to initialize Teams authentication", jsEx);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing Teams authentication");
                throw;
            }
        }

        public async Task InitializeMiHCMAuthAsync(string dualSessionId)
        {
            try
            {
                await _jsRuntime.InvokeVoidAsync("initializeMiHCMAuth", dualSessionId);
            }
            catch (JSException jsEx)
            {
                _logger.LogWarning("JavaScript error in InitializeMiHCMAuth: {Error}", jsEx.Message);
                throw new InvalidOperationException("Failed to initialize MiHCM authentication", jsEx);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error initializing MiHCM authentication");
                throw;
            }
        }
    }
}