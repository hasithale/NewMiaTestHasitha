// Authentication helper functions for Microsoft Teams Tab App

window.AuthHelpers = {
    // Check if running inside Microsoft Teams
    isInTeams: function() {
        return typeof microsoftTeams !== 'undefined';
    },

    // Check authentication status via API
    checkAuthenticationStatus: async function() {
        try {
            const response = await fetch('/auth/status', {
                method: 'GET',
                credentials: 'include'
            });
            
            if (response.ok) {
                const data = await response.json();
                return data.authenticated || false;
            }
            
            return false;
        } catch (error) {
            console.error('Error checking authentication status:', error);
            return false;
        }
    },

    // Get current user information
    getCurrentUser: async function() {
        try {
            const response = await fetch('/auth/user', {
                method: 'GET',
                credentials: 'include'
            });
            
            if (response.ok) {
                return await response.json();
            }
            
            return null;
        } catch (error) {
            console.error('Error getting current user:', error);
            return null;
        }
    },

    // Logout user
    logout: async function() {
        try {
            const response = await fetch('/auth/logout', {
                method: 'POST',
                credentials: 'include'
            });
            
            if (response.ok) {
                // Reload the page to show login screen
                window.location.reload();
                return true;
            }
            
            return false;
        } catch (error) {
            console.error('Error during logout:', error);
            return false;
        }
    },

    // Initialize Teams authentication
    initializeTeamsAuth: async function() {
        if (!this.isInTeams()) {
            throw new Error('Not running in Microsoft Teams');
        }

        try {
            await microsoftTeams.app.initialize();
            return true;
        } catch (error) {
            console.error('Error initializing Teams SDK:', error);
            throw error;
        }
    }
};

// Global function for Blazor components
window.checkAuthenticationStatus = window.AuthHelpers.checkAuthenticationStatus;

// Global error handler for JavaScript interop
window.addEventListener('error', function(event) {
    console.error('Global JavaScript error:', event.error);
});

window.addEventListener('unhandledrejection', function(event) {
    console.error('Unhandled promise rejection:', event.reason);
});