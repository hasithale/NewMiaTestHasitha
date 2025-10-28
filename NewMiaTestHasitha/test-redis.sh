#!/bin/bash

# Test Redis connection script for Microsoft Teams Tab App

echo "Testing Redis connection..."

# Check if Redis is running locally
if command -v redis-cli &> /dev/null; then
    echo "Redis CLI found. Testing connection to localhost:6379..."
    
    # Test Redis connection
    if redis-cli ping | grep -q "PONG"; then
        echo "✅ Redis is running and accessible on localhost:6379"
        
        # Test basic Redis operations
        redis-cli set test_key "Hello from Teams Tab App"
        VALUE=$(redis-cli get test_key)
        echo "📝 Test write/read: $VALUE"
        
        # Clean up
        redis-cli del test_key
        echo "🧹 Cleanup completed"
        
        echo ""
        echo "🎉 Redis setup is complete and working!"
        echo "You can now run the application with: dotnet run"
    else
        echo "❌ Redis server is not running on localhost:6379"
        echo ""
        echo "To start Redis:"
        echo "1. Install Redis (if not installed):"
        echo "   - Windows: choco install redis-64"
        echo "   - macOS: brew install redis"
        echo "   - Linux: sudo apt-get install redis-server"
        echo ""
        echo "2. Start Redis server:"
        echo "   - redis-server"
        echo "   - Or use Docker: docker run -d -p 6379:6379 redis:alpine"
    fi
else
    echo "❌ Redis CLI not found"
    echo ""
    echo "Please install Redis:"
    echo "1. Windows: choco install redis-64"
    echo "2. macOS: brew install redis"
    echo "3. Linux: sudo apt-get install redis-server"
    echo "4. Docker: docker run -d -p 6379:6379 redis:alpine"
fi