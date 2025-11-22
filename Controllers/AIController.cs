using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace JournAl.ai.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AIController : ControllerBase
    {
        private readonly ILogger<AIController> _logger;
        private readonly IConfiguration _config;

        public AIController(ILogger<AIController> logger, IConfiguration config)
        {
            _logger = logger;
            _config = config;
        }

        // UPDATED: Test endpoint to verify Groq API token
        [HttpGet("test")]
        public IActionResult TestConfiguration()
        {
            var groqToken = _config["Groq:ApiKey"];
            var hfToken = _config["HuggingFace:ApiToken"];

            _logger.LogInformation($"Test endpoint called. Groq token exists: {!string.IsNullOrWhiteSpace(groqToken)}, HF token exists: {!string.IsNullOrWhiteSpace(hfToken)}");

            // Check Groq first (primary API)
            if (!string.IsNullOrWhiteSpace(groqToken))
            {
                return Ok(new
                {
                    hasToken = true,
                    tokenPreview = $"gsk_{groqToken.Substring(4, Math.Min(6, groqToken.Length - 4))}...",
                    timestamp = DateTime.UtcNow,
                    message = "Groq API token configured ✓",
                    apiType = "groq"
                });
            }
            // Fallback to Hugging Face
            else if (!string.IsNullOrWhiteSpace(hfToken))
            {
                return Ok(new
                {
                    hasToken = true,
                    tokenPreview = $"{hfToken.Substring(0, Math.Min(10, hfToken.Length))}...",
                    timestamp = DateTime.UtcNow,
                    message = "Hugging Face API token configured ✓",
                    apiType = "huggingface"
                });
            }
            // No tokens found
            else
            {
                return Ok(new
                {
                    hasToken = false,
                    tokenPreview = "none",
                    timestamp = DateTime.UtcNow,
                    message = "No API token found ✗",
                    apiType = "none"
                });
            }
        }

        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] ChatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request?.Prompt))
            {
                _logger.LogWarning("Prompt is empty.");
                return BadRequest(new { error = "Prompt is empty." });
            }

            var hfToken = _config["HuggingFace:ApiToken"];

            // Try Hugging Face first if token exists
            if (!string.IsNullOrWhiteSpace(hfToken))
            {
                _logger.LogInformation($"🔍 Attempting Hugging Face API with prompt: '{request.Prompt}'");
                var aiResponse = await TryHuggingFaceModels(request.Prompt, hfToken);
                if (aiResponse != null)
                {
                    _logger.LogInformation("✓ Successfully got response from Hugging Face");
                    return Ok(new { reply = aiResponse, source = "huggingface" });
                }
                else
                {
                    _logger.LogWarning("✗ All Hugging Face models failed, using fallback");
                }
            }
            else
            {
                _logger.LogWarning("⚠️ No Hugging Face API token found in configuration");
            }

            // Fallback to simple rule-based responses
            _logger.LogInformation("Using fallback responses");
            var fallbackResponse = GetFallbackResponse(request.Prompt);
            return Ok(new { reply = fallbackResponse, source = "fallback" });
        }

        private async Task<string?> TryHuggingFaceModels(string prompt, string token)
        {
            var models = new[]
            {
                "Dbot61/JanDre"  // Your custom trained model
            };

            foreach (var model in models)
            {
                try
                {
                    _logger.LogInformation($"🤖 Trying model: {model}");
                    var modelUrl = $"https://api-inference.huggingface.co/models/{model}";

                    using var client = new HttpClient();
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    client.Timeout = TimeSpan.FromSeconds(60); // CHANGED: Increased from 30 to 60 seconds

                    var payload = JsonConvert.SerializeObject(new
                    {
                        inputs = prompt,
                        options = new
                        {
                            wait_for_model = true,
                            use_cache = false
                        }
                    });

                    _logger.LogInformation($"📤 Sending payload: {payload}");

                    var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    var response = await client.PostAsync(modelUrl, content);
                    var responseContent = await response.Content.ReadAsStringAsync();

                    _logger.LogInformation($"📥 Response status: {response.StatusCode}");
                    _logger.LogInformation($"📄 Response content: {responseContent}");

                    if (response.IsSuccessStatusCode)
                    {
                        var jsonArray = JArray.Parse(responseContent);
                        if (jsonArray.Count > 0)
                        {
                            var firstItem = jsonArray[0];
                            string? generatedText = firstItem["generated_text"]?.ToString()
                                ?? firstItem["translation_text"]?.ToString()
                                ?? firstItem["summary_text"]?.ToString();

                            if (!string.IsNullOrEmpty(generatedText))
                            {
                                var reply = generatedText.Replace(prompt, "").Trim();
                                if (string.IsNullOrEmpty(reply))
                                {
                                    reply = generatedText;
                                }
                                _logger.LogInformation($"✓ Success with model: {model}");
                                _logger.LogInformation($"💬 Generated reply: {reply}");
                                return reply;
                            }
                            else
                            {
                                _logger.LogWarning($"⚠️ No generated text found in response");
                            }
                        }
                        else
                        {
                            _logger.LogWarning($"⚠️ Empty response array");
                        }
                    }
                    else
                    {
                        _logger.LogError($"❌ API returned error status: {response.StatusCode}");
                        _logger.LogError($"❌ Error details: {responseContent}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError($"❌ Error with model {model}: {ex.Message}");
                    _logger.LogError($"Stack trace: {ex.StackTrace}");
                    continue;
                }
            }

            _logger.LogWarning("All models exhausted, returning null");
            return null;
        }

        private string GetFallbackResponse(string prompt)
        {
            return "This is a hard coded response";
        }
    }

    public class ChatRequest
    {
        public string? Prompt { get; set; }
    }
}