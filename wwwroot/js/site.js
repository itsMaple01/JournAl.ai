// Test API connection on page load
window.addEventListener('DOMContentLoaded', async function () {
    console.log('🔍 Testing API connection...');
    try {
        const response = await fetch('/api/ai/test');
        const data = await response.json();
        console.log('✓ API Test Result:', data);
        if (!data.hasToken) {
            console.warn('⚠️ No API token configured - will use fallback responses');
        } else {
            console.log('✓ Groq API token configured:', data.tokenPreview);
        }
    } catch (error) {
        console.error('❌ Cannot connect to API:', error);
    }
});

// Helper function to escape HTML and prevent XSS
function escapeHtml(text) {
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}

console.log('✓ site.js loaded - NO sendPrompt function or Enter key listeners');