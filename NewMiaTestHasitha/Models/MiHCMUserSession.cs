using System.Text.Json;

namespace NewMiaTestHasitha.Models
{
    public class MiHCMUserSession
    {
        public string UserId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
        public string SessionId { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        
        public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
        
        public string ToJson()
        {
            return JsonSerializer.Serialize(this);
        }
        
        public static MiHCMUserSession? FromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<MiHCMUserSession>(json);
            }
            catch
            {
                return null;
            }
        }
    }

    public class DualAuthSession
    {
        public UserSession? MicrosoftSession { get; set; }
        public MiHCMUserSession? MiHCMSession { get; set; }
        public string DualSessionId { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        
        public bool HasMicrosoftAuth => MicrosoftSession != null && !MicrosoftSession.IsExpired;
        public bool HasMiHCMAuth => MiHCMSession != null && !MiHCMSession.IsExpired;
        public bool IsFullyAuthenticated => HasMicrosoftAuth && HasMiHCMAuth;
        
        public string ToJson()
        {
            return JsonSerializer.Serialize(this);
        }
        
        public static DualAuthSession? FromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<DualAuthSession>(json);
            }
            catch
            {
                return null;
            }
        }
    }
}