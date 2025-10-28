using System.Text.Json;

namespace NewMiaTestHasitha.Models
{
    public class UserSession
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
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
        
        public static UserSession? FromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<UserSession>(json);
            }
            catch
            {
                return null;
            }
        }
    }
}