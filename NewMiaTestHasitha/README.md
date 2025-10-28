# Microsoft Teams Tab App with OAuth2 Authentication

This is a Microsoft Teams Tab App built with ASP.NET Core and Blazor Server that implements OAuth2 authentication using Microsoft Identity Platform and Redis for session management.

## Features

- **Microsoft OAuth2 Authentication**: Users can sign in with their Microsoft account
- **Teams Integration**: Works both inside Microsoft Teams and in a regular browser
- **Redis Session Management**: User sessions are stored in Redis for scalability
- **Popup Authentication Flow**: Seamless authentication experience within Teams
- **Responsive UI**: Clean, modern interface with Microsoft design guidelines

## Architecture

The application follows this authentication flow:

1. **Teams Tab App Opens** → Shows "Sign in with Microsoft" button
2. **User Clicks Sign In** → Opens Microsoft login popup (OAuth2 flow)
3. **User Authenticates** → Popup closes, returns authorization code
4. **Server Exchanges Code** → Gets access token and user info from Microsoft Graph
5. **Session Created** → User data saved to Redis with session ID
6. **User Redirected** → Tab.razor page loads showing authenticated content

## Prerequisites

- .NET 9.0 SDK
- Redis server (local or remote)
- Microsoft Azure App Registration
- Visual Studio or VS Code

## Setup Instructions

### 1. Redis Setup

Install and start Redis locally:

```bash
# Windows (using Chocolatey)
choco install redis-64
redis-server

# Or use Docker
docker run -d -p 6379:6379 redis:alpine
```

### 2. Azure App Registration

1. Go to [Azure Portal](https://portal.azure.com)
2. Navigate to Azure Active Directory → App registrations → New registration
3. Configure:
   - **Name**: `NewMiaTestHasitha`
   - **Supported account types**: Accounts in any organizational directory and personal Microsoft accounts
   - **Redirect URI**: `https://localhost:44302/auth/callback`
4. After creation, note down:
   - **Application (client) ID**
   - **Directory (tenant) ID**
5. Go to **Certificates & secrets** → New client secret → Copy the secret value

### 3. Configuration

Update `appsettings.Development.json`:

```json
{
  "MicrosoftAuth": {
    "ClientId": "your-client-id-here",
    "ClientSecret": "your-client-secret-here",
    "TenantId": "common",
    "CallbackPath": "/auth/callback",
    "SignedOutCallbackPath": "/auth/signout-callback"
  },
  "Redis": {
    "ConnectionString": "localhost:6379"
  },
  "TeamsFx": {
    "Authentication": {
      "ClientId": "your-client-id-here",
      "ClientSecret": "your-client-secret-here",
      "InitiateLoginEndpoint": "https://localhost:44302/auth-start.html",
      "OAuthAuthority": "https://login.microsoftonline.com/common"
    }
  }
}
```

### 4. Build and Run

```bash
# Restore packages
dotnet restore

# Build the application
dotnet build

# Run the application
dotnet run
```

The application will be available at `https://localhost:44302`

## Project Structure

### Key Components

- **`Models/UserSession.cs`** - User session data model
- **`Services/SessionService.cs`** - Redis session management
- **`Controllers/AuthController.cs`** - Authentication endpoints
- **`Middleware/AuthenticationMiddleware.cs`** - Session validation
- **`Components/Pages/Login.razor`** - Sign-in UI component
- **`Components/Pages/Tab.razor`** - Main tab page with auth check
- **`wwwroot/auth-start.html`** - Teams OAuth initiation
- **`wwwroot/auth-end.html`** - Teams OAuth callback

### Authentication Endpoints

- `GET /auth/login` - Initiate OAuth2 login
- `GET /auth/callback` - OAuth2 callback handler
- `POST /auth/logout` - User logout
- `GET /auth/status` - Check authentication status
- `GET /auth/user` - Get current user info
- `POST /auth/teams-login` - Teams popup authentication

### Redis Session Storage

Sessions are stored in Redis with:
- **Key Pattern**: `session:{sessionId}`
- **Expiration**: 1 hour (configurable)
- **Data**: User ID, email, name, tokens, timestamps

## Usage

### In Microsoft Teams

1. Install the app in Teams (requires Teams app manifest)
2. Open the tab - shows login button
3. Click "Sign in with Microsoft" - opens popup
4. Complete authentication - popup closes
5. Main content loads with user information

### In Regular Browser

1. Navigate to `https://localhost:44302`
2. Click "Sign in with Microsoft"
3. Redirected to Microsoft login page
4. After authentication, redirected back to tab page

## Development Notes

### Authentication Flow Details

1. **Client-Side**: JavaScript detects Teams environment and chooses appropriate auth flow
2. **Server-Side**: ASP.NET Core handles OAuth2 token exchange
3. **Session Management**: Redis stores encrypted session data
4. **Middleware**: Validates sessions on each request

### Security Features

- **PKCE**: Proof Key for Code Exchange for secure OAuth2
- **State Parameter**: CSRF protection
- **Secure Cookies**: HttpOnly, Secure, SameSite=None
- **Token Storage**: Access tokens stored server-side in Redis
- **Session Expiration**: Automatic cleanup of expired sessions

### Error Handling

- Network connectivity issues
- Redis connection problems
- OAuth2 authentication failures
- Token expiration scenarios
- Teams SDK initialization errors

## Troubleshooting

### Common Issues

1. **Redis Connection Failed**
   - Ensure Redis server is running
   - Check connection string in appsettings

2. **OAuth2 Errors**
   - Verify client ID and secret
   - Check redirect URI configuration
   - Ensure app registration permissions

3. **Teams Integration Issues**
   - Confirm Teams manifest configuration
   - Check popup blocker settings
   - Verify Teams SDK loading

4. **Session Problems**
   - Clear browser cookies
   - Restart Redis server
   - Check session expiration settings

### Logs

The application logs authentication events:
- Session creation/deletion
- Authentication successes/failures
- Redis connection status
- Teams SDK initialization

## License

This project is for demonstration purposes. Please ensure compliance with Microsoft's terms of service and your organization's policies when using Microsoft Graph APIs and Teams platform.