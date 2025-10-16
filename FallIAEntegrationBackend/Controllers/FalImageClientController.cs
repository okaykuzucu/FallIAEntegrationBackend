using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Linq;

namespace YourNamespace.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class FalImageClientController : ControllerBase
    {
        private const string FAL_API_KEY = "3f8f8040-29da-401f-a86a-f634d81ca343:710a85d659217ff2214f3d7e234d551e";
        private const string FAL_API_URL = "https://fal.run/fal-ai/nano-banana/edit";
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<FalImageClientController> _logger;

        public FalImageClientController(
            IHttpClientFactory httpClientFactory,
            ILogger<FalImageClientController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpPost("edit")]
        public async Task<IActionResult> EditImages([FromForm] NanoBananaEditRequest request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Prompt))
                {
                    return BadRequest(new { success = false, error = "Prompt alanı zorunludur" });
                }

                var images = new List<string>();

                if (request.Image != null)
                {
                    var base64Image = await ConvertFileToBase64Async(request.Image);
                    if (base64Image != null) images.Add(base64Image);
                }

                if (request.Images != null && request.Images.Any())
                {
                    foreach (var file in request.Images)
                    {
                        var base64Image = await ConvertFileToBase64Async(file);
                        if (base64Image != null) images.Add(base64Image);
                    }
                }

                if (!images.Any())
                {
                    return BadRequest(new { success = false, error = "En az bir görsel gereklidir (dosya)" });
                }

                var results = new List<FalApiResult>();

                for (int i = 0; i < images.Count; i++)
                {
                    var result = await SendToFalAIAsync(images[i], request.Prompt, request.NumOutputs ?? 1);
                    result.InputIndex = i;
                    results.Add(result);
                }

                return Ok(new
                {
                    success = true,
                    total_images = images.Count,
                    prompt = request.Prompt,
                    num_outputs = request.NumOutputs ?? 1,
                    results = results
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Nano Banana görsel düzenleme hatası");
                return StatusCode(500, new { success = false, error = ex.Message });
            }
        }

        private async Task<string?> ConvertFileToBase64Async(IFormFile file)
        {
            try
            {
                if (file == null || file.Length == 0)
                    return null;

                var allowedTypes = new[] { "image/jpeg", "image/png", "image/gif", "image/webp" };
                if (!allowedTypes.Contains(file.ContentType.ToLower()))
                {
                    _logger.LogWarning($"Desteklenmeyen dosya tipi: {file.ContentType}");
                    return null;
                }

                using var memoryStream = new MemoryStream();
                await file.CopyToAsync(memoryStream);
                var imageBytes = memoryStream.ToArray();
                var base64 = Convert.ToBase64String(imageBytes);
                return $"data:{file.ContentType};base64,{base64}";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dosya base64 dönüşüm hatası");
                return null;
            }
        }

        private async Task<FalApiResult> SendToFalAIAsync(string base64Image, string prompt, int numOutputs)
        {
            try
            {
                var client = _httpClientFactory.CreateClient();

                var payload = new
                {
                    prompt = prompt,
                    image_urls = new[] { base64Image },
                    num_images = Math.Clamp(numOutputs, 1, 4),
                    output_format = "png"
                };

                var jsonContent = JsonSerializer.Serialize(payload);
                var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

                var requestMessage = new HttpRequestMessage(HttpMethod.Post, FAL_API_URL)
                {
                    Content = content
                };
                requestMessage.Headers.Add("Authorization", $"Key {FAL_API_KEY}");

                var response = await client.SendAsync(requestMessage);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    return new FalApiResult { Success = false, Error = "FAL.AI API hatası", HttpCode = (int)response.StatusCode, Response = responseContent };
                }

                var data = JsonSerializer.Deserialize<FalApiResponse>(responseContent);

                return new FalApiResult { Success = true, Data = data };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "FAL.AI API isteği hatası");
                return new FalApiResult { Success = false, Error = $"İstek hatası: {ex.Message}" };
            }
        }

        public class NanoBananaEditRequest
        {
            public string Prompt { get; set; } = string.Empty;
            public IFormFile? Image { get; set; }
            public List<IFormFile>? Images { get; set; }
            public int? NumOutputs { get; set; } = 1;
        }

        public class FalApiResult
        {
            [JsonPropertyName("success")]
            public bool Success { get; set; }
            [JsonPropertyName("data")]
            public FalApiResponse? Data { get; set; }
            [JsonPropertyName("error")]
            public string? Error { get; set; }
            [JsonPropertyName("http_code")]
            public int? HttpCode { get; set; }
            [JsonPropertyName("response")]
            public string? Response { get; set; }
            [JsonPropertyName("input_index")]
            public int InputIndex { get; set; }
        }

        public class FalApiResponse
        {
            [JsonPropertyName("images")]
            public List<FalImageResult>? Images { get; set; }
        }

        public class FalImageResult
        {
            [JsonPropertyName("url")]
            public string? Url { get; set; }
            [JsonPropertyName("width")]
            public int Width { get; set; }
            [JsonPropertyName("height")]
            public int Height { get; set; }
        }
    }
}