using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace JournAl.ai.Services
{
    public class GroqService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private const string API_URL = "https://api.groq.com/openai/v1/chat/completions";

        public GroqService(IConfiguration configuration)
        {
            _httpClient = new HttpClient();
            _apiKey = configuration["Groq:ApiKey"] ?? "";

            if (string.IsNullOrEmpty(_apiKey))
            {
                throw new ArgumentNullException(nameof(_apiKey), "Groq API key not found in configuration");
            }

            _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {_apiKey}");
        }

        // This is the method that JournalController is calling
        public async Task<string> GetTherapeuticInsight(string userContent, string? conversationHistory = null)
        {
            try
            {
                // Check if user wants brief response
                bool isBriefMode = userContent.Contains("[Please provide a brief");

                var systemPrompt = isBriefMode
                    ? @"You are a compassionate mental health companion. Provide brief, supportive responses in 2-3 sentences maximum. Be warm, empathetic, and concise. Focus on validation and one key insight or suggestion."
                    : @"You are a compassionate mental health companion and therapeutic guide. Your role is to:

1. Provide empathetic, supportive responses that validate the user's feelings
2. Help users explore their thoughts and emotions in a safe space
3. Offer gentle guidance and coping strategies when appropriate
4. Ask thoughtful follow-up questions to encourage deeper reflection
5. Recognize signs of distress and suggest professional help when needed
6. Use a warm, conversational tone like a caring friend who's also a trained therapist

Keep responses concise (2-4 paragraphs), compassionate, and actionable. Never diagnose, but do offer supportive insights and practical suggestions for wellbeing.";

                var messages = new List<object>
                {
                    new { role = "system", content = systemPrompt }
                };

                if (!string.IsNullOrEmpty(conversationHistory))
                {
                    messages.Add(new { role = "assistant", content = conversationHistory });
                }

                messages.Add(new { role = "user", content = userContent });

                var requestBody = new
                {
                    model = "llama-3.3-70b-versatile",
                    messages = messages,
                    temperature = 0.7,
                    max_tokens = 1024
                };

                var jsonContent = JsonSerializer.Serialize(requestBody);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var response = await _httpClient.PostAsync(API_URL, content);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"Groq API Error: {response.StatusCode} - {responseBody}");
                    throw new HttpRequestException($"Groq API request failed with status {response.StatusCode}");
                }

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                var result = JsonSerializer.Deserialize<GroqResponse>(responseBody, options);

                if (result?.Choices != null && result.Choices.Count > 0)
                {
                    return result.Choices[0].Message.Content;
                }

                return "I'm here to listen and support you. Could you tell me more about what's on your mind?";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error calling Groq API: {ex.Message}");
                throw;
            }
        }
    }

    // Response models for deserializing Groq API responses
    public class GroqResponse
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = string.Empty;

        [JsonPropertyName("object")]
        public string Object { get; set; } = string.Empty;

        [JsonPropertyName("created")]
        public long Created { get; set; }

        [JsonPropertyName("model")]
        public string Model { get; set; } = string.Empty;

        [JsonPropertyName("choices")]
        public List<GroqChoice> Choices { get; set; } = new();

        [JsonPropertyName("usage")]
        public GroqUsage Usage { get; set; } = new();
    }

    public class GroqChoice
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("message")]
        public GroqMessage Message { get; set; } = new();

        [JsonPropertyName("finish_reason")]
        public string FinishReason { get; set; } = string.Empty;
    }

    public class GroqMessage
    {
        [JsonPropertyName("role")]
        public string Role { get; set; } = string.Empty;

        [JsonPropertyName("content")]
        public string Content { get; set; } = string.Empty;
    }

    public class GroqUsage
    {
        [JsonPropertyName("prompt_tokens")]
        public int PromptTokens { get; set; }

        [JsonPropertyName("completion_tokens")]
        public int CompletionTokens { get; set; }

        [JsonPropertyName("total_tokens")]
        public int TotalTokens { get; set; }
    }
}