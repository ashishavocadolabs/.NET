using System.Text;
using System.Text.Json;

namespace PhotonChatbot.Api.Services
{
    public class AuthService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<AuthService> _logger;
        private readonly string _baseUrl;
        private readonly string _username;
        private readonly string _password;

        private string? _token;
        private int? _userId;
        private string? _name;

        public AuthService(HttpClient httpClient, ILogger<AuthService> logger, IConfiguration config)
        {
            _httpClient = httpClient;
            _logger = logger;
            _baseUrl = config["ShippingApi:BaseUrl"] ?? "https://qaapi.shipphoton.com";
            _username = config["Auth:EmailId"] ?? "";
            _password = config["Auth:Password"] ?? "";
        }

        private Dictionary<string, object> DecodeJwt(string token)
        {
            try
            {
                var parts = token.Split('.');
                if (parts.Length < 2) return new Dictionary<string, object>();
                var payload = parts[1];
                payload += new string('=', (4 - payload.Length % 4) % 4);
                var bytes = Convert.FromBase64String(payload.Replace('-', '+').Replace('_', '/'));
                var json = Encoding.UTF8.GetString(bytes);
                return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
            }
            catch
            {
                return new Dictionary<string, object>();
            }
        }

        public async Task<string> LoginAsync()
        {
            var url = $"{_baseUrl}/api/Auth/GetToken";

            var payload = new
            {
                userId = _username,
                password = _password,
                deviceType = 0,
                deviceId = "chatbot",
                os = "windows"
            };

            var request = new HttpRequestMessage(HttpMethod.Post, url);

            request.Content = new StringContent(
                JsonSerializer.Serialize(payload),
                Encoding.UTF8,
                "application/json"
            );

            // 🔥 ADD THESE HEADERS (this fixes 405)
            request.Headers.Add("Accept", "application/json");

            var response = await _httpClient.SendAsync(request);

            var responseBody = await response.Content.ReadAsStringAsync();

            _logger.LogInformation("STATUS: {Status}", response.StatusCode);
            _logger.LogInformation("RESPONSE: {Response}", responseBody);

            response.EnsureSuccessStatusCode();

            using var doc = JsonDocument.Parse(responseBody);
            var token = doc.RootElement.GetProperty("data").GetProperty("token").GetString()!;

            _token = token;

            var decoded = DecodeJwt(token);

            _name = GetClaimValue(decoded, "UserName", "name", "unique_name", "fullName", "Name");

            var userIdStr = GetClaimValue(decoded, "userId", "userid", "sub", "nameid", "UserId");
            if (int.TryParse(userIdStr, out var uid))
                _userId = uid;

            return token;
        }

        private string? GetClaimValue(Dictionary<string, object> decoded, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (decoded.TryGetValue(key, out var val) && val != null)
                {
                    var s = val.ToString();
                    if (!string.IsNullOrEmpty(s)) return s;
                }
            }
            return null;
        }

        public async Task<Dictionary<string, string>> GetHeadersAsync()
        {
            if (string.IsNullOrEmpty(_token))
                await LoginAsync();

            return new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {_token}",
                ["Content-Type"] = "application/json"
            };
        }

        public async Task<int?> GetLoggedUserIdAsync()
        {
            if (_userId == null)
                await LoginAsync();
            return _userId;
        }

        public async Task<string> GetLoggedUserNameAsync()
        {
            if (string.IsNullOrEmpty(_token))
                await LoginAsync();
            return _name ?? "User";
        }

        public void ClearToken()
        {
            _token = null;
        }

        private async Task<string?> FetchUserDetailsAsync(int userId)
        {
            try
            {
                if (string.IsNullOrEmpty(_token)) return null;

                var url = $"{_baseUrl}/api/Admin/GetUsersById?UserId={userId}";
                var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {_token}");
                request.Headers.TryAddWithoutValidation("Content-Type", "application/json");

                var response = await _httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode) return null;

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                _logger.LogInformation("USER DETAILS API RESPONSE: {Json}", json);

                if (doc.RootElement.TryGetProperty("data", out var data))
                {
                    if (data.TryGetProperty("fullName", out var fn))
                        return fn.GetString();
                }
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError("FETCH USER ERROR: {Error}", ex.Message);
                return null;
            }
        }
    }
}