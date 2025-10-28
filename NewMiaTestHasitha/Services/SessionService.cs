using Microsoft.Extensions.Caching.Distributed;
using NewMiaTestHasitha.Models;

namespace NewMiaTestHasitha.Services
{
    public interface ISessionService
    {
        Task<string> CreateSessionAsync(UserSession userSession);
        Task<UserSession?> GetSessionAsync(string sessionId);
        Task<bool> UpdateSessionAsync(string sessionId, UserSession userSession);
        Task<bool> DeleteSessionAsync(string sessionId);
        Task<bool> IsSessionValidAsync(string sessionId);
        
        // Dual Authentication Session Methods
        Task<string> CreateDualSessionAsync(DualAuthSession dualSession);
        Task<DualAuthSession?> GetDualSessionAsync(string dualSessionId);
        Task<bool> UpdateDualSessionAsync(string dualSessionId, DualAuthSession dualSession);
        Task<string> CreateOrUpdateMicrosoftSessionAsync(string? dualSessionId, UserSession microsoftSession);
        Task<string> AddMiHCMSessionAsync(string dualSessionId, MiHCMUserSession mihcmSession);
        Task<bool> DeleteDualSessionAsync(string dualSessionId);
    }

    public class SessionService : ISessionService
    {
        private readonly IDistributedCache _cache;
        private readonly ILogger<SessionService> _logger;
        private const int SessionTimeoutMinutes = 60; // 1 hour
        private const string SessionKeyPrefix = "session:";

        public SessionService(IDistributedCache cache, ILogger<SessionService> logger)
        {
            _cache = cache;
            _logger = logger;
        }

        public async Task<string> CreateSessionAsync(UserSession userSession)
        {
            try
            {
                var sessionId = Guid.NewGuid().ToString();
                userSession.SessionId = sessionId;
                userSession.CreatedAt = DateTime.UtcNow;
                
                if (userSession.ExpiresAt == default)
                {
                    userSession.ExpiresAt = DateTime.UtcNow.AddMinutes(SessionTimeoutMinutes);
                }

                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(SessionTimeoutMinutes)
                };

                var key = $"{SessionKeyPrefix}{sessionId}";
                await _cache.SetStringAsync(key, userSession.ToJson(), options);

                _logger.LogInformation("Session created for user {UserId} with session ID {SessionId}", 
                    userSession.UserId, sessionId);

                return sessionId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating session for user {UserId}. Redis connection may be unavailable.", userSession.UserId);
                
                // Return a session ID even if Redis fails, but log the issue
                var fallbackSessionId = Guid.NewGuid().ToString();
                _logger.LogWarning("Using fallback session ID {SessionId} due to Redis failure", fallbackSessionId);
                return fallbackSessionId;
            }
        }

        public async Task<UserSession?> GetSessionAsync(string sessionId)
        {
            try
            {
                var key = $"{SessionKeyPrefix}{sessionId}";
                var sessionJson = await _cache.GetStringAsync(key);

                if (string.IsNullOrEmpty(sessionJson))
                {
                    _logger.LogWarning("Session {SessionId} not found in Redis", sessionId);
                    return null;
                }

                var userSession = UserSession.FromJson(sessionJson);
                
                if (userSession?.IsExpired == true)
                {
                    await DeleteSessionAsync(sessionId);
                    _logger.LogWarning("Session {SessionId} expired and removed", sessionId);
                    return null;
                }

                return userSession;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving session {SessionId}. Redis may be unavailable.", sessionId);
                
                // Return null to indicate session not found/invalid when Redis fails
                return null;
            }
        }

        public async Task<bool> UpdateSessionAsync(string sessionId, UserSession userSession)
        {
            try
            {
                var key = $"{SessionKeyPrefix}{sessionId}";
                var existingSession = await GetSessionAsync(sessionId);

                if (existingSession == null)
                {
                    _logger.LogWarning("Cannot update non-existent session {SessionId}", sessionId);
                    return false;
                }

                userSession.SessionId = sessionId;
                userSession.CreatedAt = existingSession.CreatedAt;

                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(SessionTimeoutMinutes)
                };

                await _cache.SetStringAsync(key, userSession.ToJson(), options);

                _logger.LogInformation("Session {SessionId} updated for user {UserId}", 
                    sessionId, userSession.UserId);

                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating session {SessionId}", sessionId);
                return false;
            }
        }

        public async Task<bool> DeleteSessionAsync(string sessionId)
        {
            try
            {
                var key = $"{SessionKeyPrefix}{sessionId}";
                await _cache.RemoveAsync(key);

                _logger.LogInformation("Session {SessionId} deleted", sessionId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting session {SessionId}", sessionId);
                return false;
            }
        }

        public async Task<bool> IsSessionValidAsync(string sessionId)
        {
            var session = await GetSessionAsync(sessionId);
            return session != null && !session.IsExpired;
        }

        // Dual Authentication Session Methods
        private const string DualSessionKeyPrefix = "dual_session:";

        public async Task<string> CreateDualSessionAsync(DualAuthSession dualSession)
        {
            try
            {
                var dualSessionId = Guid.NewGuid().ToString();
                dualSession.DualSessionId = dualSessionId;
                dualSession.CreatedAt = DateTime.UtcNow;

                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2) // Longer for dual auth
                };

                var key = $"{DualSessionKeyPrefix}{dualSessionId}";
                await _cache.SetStringAsync(key, dualSession.ToJson(), options);

                _logger.LogInformation("Dual session created with ID {DualSessionId}", dualSessionId);
                return dualSessionId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating dual session");
                var fallbackSessionId = Guid.NewGuid().ToString();
                _logger.LogWarning("Using fallback dual session ID {SessionId} due to Redis failure", fallbackSessionId);
                return fallbackSessionId;
            }
        }

        public async Task<DualAuthSession?> GetDualSessionAsync(string dualSessionId)
        {
            try
            {
                var key = $"{DualSessionKeyPrefix}{dualSessionId}";
                var sessionJson = await _cache.GetStringAsync(key);

                if (string.IsNullOrEmpty(sessionJson))
                {
                    _logger.LogWarning("Dual session {DualSessionId} not found in Redis", dualSessionId);
                    return null;
                }

                return DualAuthSession.FromJson(sessionJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error retrieving dual session {DualSessionId}. Redis may be unavailable.", dualSessionId);
                return null;
            }
        }

        public async Task<bool> UpdateDualSessionAsync(string dualSessionId, DualAuthSession dualSession)
        {
            try
            {
                var key = $"{DualSessionKeyPrefix}{dualSessionId}";
                dualSession.DualSessionId = dualSessionId;

                var options = new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2)
                };

                await _cache.SetStringAsync(key, dualSession.ToJson(), options);
                _logger.LogInformation("Dual session {DualSessionId} updated", dualSessionId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating dual session {DualSessionId}", dualSessionId);
                return false;
            }
        }

        public async Task<string> CreateOrUpdateMicrosoftSessionAsync(string? dualSessionId, UserSession microsoftSession)
        {
            try
            {
                DualAuthSession dualSession;

                if (!string.IsNullOrEmpty(dualSessionId))
                {
                    // Try to get existing dual session
                    dualSession = await GetDualSessionAsync(dualSessionId) ?? new DualAuthSession();
                }
                else
                {
                    // Create new dual session
                    dualSession = new DualAuthSession();
                }

                dualSession.MicrosoftSession = microsoftSession;

                if (string.IsNullOrEmpty(dualSession.DualSessionId))
                {
                    return await CreateDualSessionAsync(dualSession);
                }
                else
                {
                    await UpdateDualSessionAsync(dualSession.DualSessionId, dualSession);
                    return dualSession.DualSessionId;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating/updating Microsoft session in dual auth");
                throw;
            }
        }

        public async Task<string> AddMiHCMSessionAsync(string dualSessionId, MiHCMUserSession mihcmSession)
        {
            try
            {
                var dualSession = await GetDualSessionAsync(dualSessionId);
                if (dualSession == null)
                {
                    _logger.LogError("Dual session {DualSessionId} not found when adding MiHCM session", dualSessionId);
                    throw new InvalidOperationException($"Dual session {dualSessionId} not found");
                }

                dualSession.MiHCMSession = mihcmSession;
                await UpdateDualSessionAsync(dualSessionId, dualSession);

                _logger.LogInformation("MiHCM session added to dual session {DualSessionId}", dualSessionId);
                return dualSessionId;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding MiHCM session to dual session {DualSessionId}", dualSessionId);
                throw;
            }
        }

        public async Task<bool> DeleteDualSessionAsync(string dualSessionId)
        {
            try
            {
                var key = $"{DualSessionKeyPrefix}{dualSessionId}";
                await _cache.RemoveAsync(key);

                _logger.LogInformation("Dual session {DualSessionId} deleted", dualSessionId);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting dual session {DualSessionId}", dualSessionId);
                return false;
            }
        }
    }
}