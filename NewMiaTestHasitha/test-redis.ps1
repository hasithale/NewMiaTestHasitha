# Test Redis connection script for Microsoft Teams Tab App (PowerShell)

Write-Host "Testing Redis connection..." -ForegroundColor Yellow

# Check if Redis CLI is available
$redisCliPath = Get-Command redis-cli -ErrorAction SilentlyContinue

if ($redisCliPath) {
    Write-Host "Redis CLI found. Testing connection to localhost:6379..." -ForegroundColor Green
    
    try {
        # Test Redis connection
        $pingResult = & redis-cli ping 2>&1
        
        if ($pingResult -eq "PONG") {
            Write-Host "✅ Redis is running and accessible on localhost:6379" -ForegroundColor Green
            
            # Test basic Redis operations
            & redis-cli set test_key "Hello from Teams Tab App" | Out-Null
            $value = & redis-cli get test_key
            Write-Host "📝 Test write/read: $value" -ForegroundColor Cyan
            
            # Clean up
            & redis-cli del test_key | Out-Null
            Write-Host "🧹 Cleanup completed" -ForegroundColor Green
            
            Write-Host ""
            Write-Host "🎉 Redis setup is complete and working!" -ForegroundColor Green
            Write-Host "You can now run the application with: dotnet run" -ForegroundColor White
        } else {
            Write-Host "❌ Redis server is not responding properly" -ForegroundColor Red
            Write-Host "Response: $pingResult" -ForegroundColor Yellow
        }
    } catch {
        Write-Host "❌ Failed to connect to Redis: $($_.Exception.Message)" -ForegroundColor Red
        ShowRedisSetupInstructions
    }
} else {
    Write-Host "❌ Redis CLI not found" -ForegroundColor Red
    ShowRedisSetupInstructions
}

function ShowRedisSetupInstructions {
    Write-Host ""
    Write-Host "To install and start Redis on Windows:" -ForegroundColor Yellow
    Write-Host "1. Using Chocolatey:" -ForegroundColor White
    Write-Host "   choco install redis-64" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "2. Using Docker:" -ForegroundColor White
    Write-Host "   docker run -d -p 6379:6379 redis:alpine" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "3. Download from GitHub:" -ForegroundColor White
    Write-Host "   https://github.com/microsoftarchive/redis/releases" -ForegroundColor Cyan
    Write-Host ""
    Write-Host "After installation, start Redis server:" -ForegroundColor Yellow
    Write-Host "   redis-server" -ForegroundColor Cyan
}