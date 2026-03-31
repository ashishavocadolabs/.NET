using System.Text;
using System.Text.Json;
using System.Web;

namespace PhotonChatbot.Api.Services
{
    public class ShippingService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<ShippingService> _logger;
        private readonly AuthService _authService;
        private readonly string _baseUrl;
        private readonly bool _debug;

        public ShippingService(HttpClient httpClient, ILogger<ShippingService> logger, IConfiguration config, AuthService authService)
        {
            _httpClient = httpClient;
            _logger = logger;
            _authService = authService;
            _baseUrl = config["ShippingApi:BaseUrl"] ?? "https://qaapi.shipphoton.com";
            _debug = config.GetValue("ShippingApi:Debug", true);
        }

        private void DebugLog(string title, object? data = null)
        {
            if (!_debug) return;
            _logger.LogInformation("========== {Title} ==========", title);
            if (data != null)
            {
                try { _logger.LogInformation("{Data}", JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true })); }
                catch { _logger.LogInformation("{Data}", data.ToString()); }
            }
            _logger.LogInformation("================================");
        }

        private async Task<(HttpResponseMessage? Response, Dictionary<string, object>? Error)> SafeRequestAsync(
            HttpMethod method, string url, object? payload = null,
            Dictionary<string, string>? queryParams = null)
        {
            try
            {
                var headers = await _authService.GetHeadersAsync();

                if (queryParams != null && queryParams.Count > 0)
                {
                    var uriBuilder = new UriBuilder(url);
                    var query = HttpUtility.ParseQueryString(uriBuilder.Query);
                    foreach (var kv in queryParams)
                        query[kv.Key] = kv.Value;
                    uriBuilder.Query = query.ToString();
                    url = uriBuilder.Uri.ToString();
                }

                DebugLog("API REQUEST", new { method = method.Method, url, payload, queryParams });

                var request = new HttpRequestMessage(method, url);
                foreach (var kv in headers)
                    request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);

                if (payload != null)
                    request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    DebugLog("TOKEN EXPIRED - REFRESHING");
                    _authService.ClearToken();
                    headers = await _authService.GetHeadersAsync();

                    request = new HttpRequestMessage(method, url);
                    foreach (var kv in headers)
                        request.Headers.TryAddWithoutValidation(kv.Key, kv.Value);
                    if (payload != null)
                        request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                    response = await _httpClient.SendAsync(request);
                }

                DebugLog("API RESPONSE STATUS", (int)response.StatusCode);
                try
                {
                    var body = await response.Content.ReadAsStringAsync();
                    DebugLog("API RESPONSE BODY", body);
                }
                catch { }

                return (response, null);
            }
            catch (Exception ex)
            {
                DebugLog("NETWORK ERROR", ex.Message);
                return (null, new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = ex.Message });
            }
        }

        public async Task<Dictionary<string, string>?> GetPincodeDetailsAsync(string pincode, string country = "IN")
        {
            var url = $"{_baseUrl}/api/Common/GetPincodeDetails";
            var qp = new Dictionary<string, string> { ["pincode"] = pincode, ["country"] = country };

            var (response, error) = await SafeRequestAsync(HttpMethod.Get, url, queryParams: qp);
            if (error != null || response == null || !response.IsSuccessStatusCode) return null;

            try
            {
                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var dataEl = doc.RootElement.GetProperty("data");

                JsonElement dataObj;
                if (dataEl.ValueKind == JsonValueKind.String)
                    dataObj = JsonDocument.Parse(dataEl.GetString()!).RootElement;
                else
                    dataObj = dataEl;

                var result = new Dictionary<string, string>
                {
                    ["city"] = dataObj.TryGetProperty("cityName", out var c) ? c.GetString() ?? "" : "",
                    ["state"] = dataObj.TryGetProperty("stateCode", out var s) ? s.GetString() ?? "" : "",
                    ["country"] = country
                };
                DebugLog("PINCODE DETAILS RESULT", result);
                return result;
            }
            catch (Exception ex)
            {
                DebugLog("PINCODE PARSE ERROR", ex.Message);
                return null;
            }
        }

        public async Task<Dictionary<string, object>> GetQuoteAsync(
            string fromPincode, string toPincode, double weight, double length, double width, double height,
            Dictionary<string, string>? fromAddress = null, Dictionary<string, string>? toAddress = null)
        {
            Dictionary<string, string>? fromDetails;
            if (fromAddress != null)
            {
                fromDetails = new Dictionary<string, string>
                {
                    ["city"] = fromAddress.GetValueOrDefault("city") ?? fromAddress.GetValueOrDefault("cityName") ?? "",
                    ["state"] = fromAddress.GetValueOrDefault("state") ?? fromAddress.GetValueOrDefault("stateCode") ?? "",
                    ["country"] = fromAddress.GetValueOrDefault("country") ?? "IN"
                };
            }
            else
            {
                fromDetails = await GetPincodeDetailsAsync(fromPincode);
            }

            Dictionary<string, string>? toDetails;
            if (toAddress != null)
            {
                toDetails = new Dictionary<string, string>
                {
                    ["city"] = toAddress.GetValueOrDefault("city") ?? toAddress.GetValueOrDefault("cityName") ?? "",
                    ["state"] = toAddress.GetValueOrDefault("state") ?? toAddress.GetValueOrDefault("stateCode") ?? "",
                    ["country"] = toAddress.GetValueOrDefault("country") ?? "IN"
                };
            }
            else
            {
                toDetails = await GetPincodeDetailsAsync(toPincode);
            }

            if (fromDetails == null || toDetails == null)
                return new Dictionary<string, object> { ["statusCode"] = 400, ["error"] = "Invalid pincode or not serviceable." };

            var url = $"{_baseUrl}/api/Shipping/GetQuote";
            var payload = new Dictionary<string, object>
            {
                ["shipFromPinCode"] = fromPincode,
                ["shipFromCity"] = fromDetails["city"],
                ["shipFromState"] = fromDetails["state"],
                ["shipFromCountry"] = fromDetails["country"],
                ["shipToPincode"] = toPincode,
                ["shipToCity"] = toDetails["city"],
                ["shipToState"] = toDetails["state"],
                ["shipToCountry"] = toDetails["country"],
                ["length"] = length.ToString(),
                ["width"] = width.ToString(),
                ["height"] = height.ToString(),
                ["lengthUom"] = "CM",
                ["weight"] = weight.ToString(),
                ["weightUom"] = "KG"
            };

            var (response, error) = await SafeRequestAsync(HttpMethod.Post, url, payload);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Request failed")) };

            var jsonStr = await response.Content.ReadAsStringAsync();
            var quoteData = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonStr) ?? new Dictionary<string, object>();
            quoteData["from_details"] = fromDetails;
            quoteData["to_details"] = toDetails;
            return quoteData;
        }

        public async Task<List<Dictionary<string, object>>> GetAllWarehousesAsync()
        {
            var url = $"{_baseUrl}/api/Common/AddressList";
            var qp = new Dictionary<string, string> { ["AddressType"] = "ShipFrom" };

            var (response, error) = await SafeRequestAsync(HttpMethod.Get, url, queryParams: qp);
            if (error != null || response == null || !response.IsSuccessStatusCode) return new List<Dictionary<string, object>>();

            var json = await response.Content.ReadAsStringAsync();
            DebugLog("RAW WAREHOUSE RESPONSE", json);
            using var doc = JsonDocument.Parse(json);

            var data = doc.RootElement.TryGetProperty("data", out var d) ? d : default;
            if (data.ValueKind != JsonValueKind.Array) return new List<Dictionary<string, object>>();

            var active = new List<Dictionary<string, object>>();
            foreach (var item in data.EnumerateArray())
            {
                var isActive = item.TryGetProperty("isActive", out var ia) && ia.GetBoolean();
                var addrType = item.TryGetProperty("addressType", out var at) ? at.GetString()?.ToLower() : "";
                if (isActive && addrType.ToLower().Contains("ship"))
                    active.Add(JsonElementToDict(item));
            }

            DebugLog("ALL ACTIVE WAREHOUSES", active);
            return active;
        }

        public async Task<List<Dictionary<string, object>>> GetAllShiptoAddressesAsync()
        {
            var url = $"{_baseUrl}/api/Common/AddressList";
            var qp = new Dictionary<string, string> { ["AddressType"] = "ShipTo" };

            var (response, error) = await SafeRequestAsync(HttpMethod.Get, url, queryParams: qp);
            if (error != null || response == null || !response.IsSuccessStatusCode) return new List<Dictionary<string, object>>();

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var data = doc.RootElement.TryGetProperty("data", out var d) ? d : default;
            if (data.ValueKind != JsonValueKind.Array) return new List<Dictionary<string, object>>();

            var userId = await _authService.GetLoggedUserIdAsync();
            var active = new List<Dictionary<string, object>>();
            foreach (var item in data.EnumerateArray())
            {
                var isActive = item.TryGetProperty("isActive", out var ia) && ia.GetBoolean();
                var addrType = item.TryGetProperty("addressType", out var at) ? at.GetString()?.ToLower() : "";
                var createdBy = item.TryGetProperty("createdBy", out var cb) ? cb.GetInt32() : 0;
                if (isActive && addrType == "shipto" && createdBy == userId)
                    active.Add(JsonElementToDict(item));
            }

            DebugLog("USER SHIPTO ADDRESSES", active);
            return active;
        }

        public async Task<Dictionary<string, object>> SaveNewShiptoAddressAsync(Dictionary<string, object?> state)
        {
            var url = $"{_baseUrl}/api/Common/SaveAddress";
            var userId = await _authService.GetLoggedUserIdAsync();

            var payload = new Dictionary<string, object?>
            {
                ["addressId"] = 0,
                ["addressType"] = "ShipTo",
                ["addressName"] = state.GetValueOrDefault("new_name"),
                ["name"] = state.GetValueOrDefault("new_name"),
                ["address1"] = state.GetValueOrDefault("new_address1"),
                ["address2"] = state.GetValueOrDefault("new_address2") ?? "",
                ["address3"] = "",
                ["postalCode"] = state.GetValueOrDefault("new_postalCode"),
                ["city"] = state.GetValueOrDefault("new_city"),
                ["state"] = state.GetValueOrDefault("new_state"),
                ["country"] = "IN",
                ["phone"] = state.GetValueOrDefault("new_phone"),
                ["emailId"] = state.GetValueOrDefault("new_email"),
                ["priority"] = false,
                ["createdBy"] = userId,
                ["isActive"] = true,
                ["oneTimeLocation"] = false
            };

            DebugLog("SAVE ADDRESS PAYLOAD", payload);
            var (response, error) = await SafeRequestAsync(HttpMethod.Post, url, payload);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Failed")) };

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
        }

        public async Task<Dictionary<string, object>?> GetDefaultWarehouseAsync()
        {
            var warehouses = await GetAllWarehousesAsync();
            if (warehouses.Count == 0) return null;

            foreach (var w in warehouses)
            {
                if ((w.TryGetValue("priority", out var p) && p is JsonElement pe && pe.ValueKind == JsonValueKind.True) ||
                    (w.TryGetValue("isDefault", out var d) && d is JsonElement de && de.ValueKind == JsonValueKind.True))
                    return w;
            }
            return warehouses[0];
        }

        public async Task<Dictionary<string, object>> CreateShipmentAsync(Dictionary<string, object?> state)
        {
            var warehouse = state.GetValueOrDefault("warehouse") as Dictionary<string, object>;
            var shipto = state.GetValueOrDefault("shipto") as Dictionary<string, object>;

            if (warehouse == null) return new Dictionary<string, object> { ["statusCode"] = 400, ["error"] = "Warehouse not selected." };
            if (shipto == null) return new Dictionary<string, object> { ["statusCode"] = 400, ["error"] = "Ship To address not selected." };

            var whPostal = GetDictString(warehouse, "postalCode");
            var stPostal = GetDictString(shipto, "postalCode");
            if (whPostal == stPostal)
                return new Dictionary<string, object> { ["statusCode"] = 400, ["error"] = "Ship From and Ship To pincode cannot be same." };

            int quantity, noOfBoxes;
            double invoiceAmount, weight, length, width, height;
            try
            {
                quantity = Convert.ToInt32(state.GetValueOrDefault("quantity"));
                invoiceAmount = Convert.ToDouble(state.GetValueOrDefault("invoice_amount"));
                weight = Convert.ToDouble(state.GetValueOrDefault("weight"));
                length = Convert.ToDouble(state.GetValueOrDefault("length"));
                width = Convert.ToDouble(state.GetValueOrDefault("width"));
                height = Convert.ToDouble(state.GetValueOrDefault("height"));
                noOfBoxes = Convert.ToInt32(state.GetValueOrDefault("noOfBoxes") ?? 1);
            }
            catch
            {
                return new Dictionary<string, object> { ["statusCode"] = 400, ["error"] = "Invalid numeric values." };
            }

            var url = $"{_baseUrl}/api/Shipping/QuickShip";
            var payload = new Dictionary<string, object?>
            {
                ["product"] = state.GetValueOrDefault("product"),
                ["carrierId"] = state.GetValueOrDefault("carrierId"),
                ["serviceId"] = state.GetValueOrDefault("serviceId"),
                ["c_id"] = state.GetValueOrDefault("c_id"),
                ["s_id"] = state.GetValueOrDefault("s_id"),
                ["carrierType"] = state.GetValueOrDefault("carrierType"),
                ["quantity"] = quantity,
                ["invoiceAmount"] = invoiceAmount,
                ["shipAmount"] = invoiceAmount,
                ["shipFromAddressName"] = GetDictString(warehouse, "addressName"),
                ["organization"] = GetDictString(warehouse, "name"),
                ["shipFromPincode"] = whPostal,
                ["shipToName"] = GetDictString(shipto, "name"),
                ["shipToPhone"] = GetDictString(shipto, "phone"),
                ["shipToEmail"] = GetDictString(shipto, "emailId"),
                ["shipToAddress"] = GetDictString(shipto, "address1"),
                ["shipToPincode"] = stPostal,
                ["shipToCity"] = GetDictString(shipto, "city"),
                ["shipToState"] = GetDictString(shipto, "state"),
                ["shipToCountry"] = GetDictString(shipto, "country"),
                ["noOfBoxes"] = noOfBoxes,
                ["weight"] = weight,
                ["length"] = length,
                ["width"] = width,
                ["height"] = height,
                ["weightUom"] = "KG",
                ["lengthUom"] = "CM"
            };

            DebugLog("QUICKSHIP PAYLOAD", payload);
            var (response, error) = await SafeRequestAsync(HttpMethod.Post, url, payload);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Failed")) };

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
        }

        public async Task<Dictionary<string, object>> GetTrackingAsync(string trackingNumber)
        {
            var url = $"{_baseUrl}/api/Business/ShipmentTracking";
            var payload = new { trackingNumber, sourceType = "", date = "", carrierId = "" };

            var (response, error) = await SafeRequestAsync(HttpMethod.Post, url, payload);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Failed")) };

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
        }

        public async Task<Dictionary<string, object>> GetRecentShipmentsAsync(string date)
        {
            var url = $"{_baseUrl}/api/Business/ShipmentTracking";
            var payload = new { date, carrierId = "", trackingNumber = "" };

            var (response, error) = await SafeRequestAsync(HttpMethod.Post, url, payload);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Failed")) };

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
        }

        public async Task<Dictionary<string, object>> PrintLabelAsync(string trackingNumber, string? boxNo = null, string? date = null)
        {
            var url = $"{_baseUrl}/api/Business/PrintLabel";
            var qp = new Dictionary<string, string> { ["TrackingNo"] = trackingNumber };
            if (!string.IsNullOrEmpty(boxNo)) qp["BoxNo"] = boxNo;
            if (!string.IsNullOrEmpty(date)) qp["date"] = date;

            var (response, error) = await SafeRequestAsync(HttpMethod.Get, url, queryParams: qp);
            if (error != null) return new Dictionary<string, object> { ["statusCode"] = 500, ["error"] = error["error"] };
            if (response == null || !response.IsSuccessStatusCode)
                return new Dictionary<string, object> { ["statusCode"] = (int)(response?.StatusCode ?? System.Net.HttpStatusCode.InternalServerError), ["error"] = await (response?.Content.ReadAsStringAsync() ?? Task.FromResult("Failed")) };

            var json = await response.Content.ReadAsStringAsync();
            return JsonSerializer.Deserialize<Dictionary<string, object>>(json) ?? new Dictionary<string, object>();
        }

        private static string GetDictString(Dictionary<string, object>? dict, string key)
        {
            if (dict == null) return "";
            if (!dict.TryGetValue(key, out var val)) return "";
            if (val is JsonElement je) return je.GetString() ?? je.ToString();
            return val?.ToString() ?? "";
        }

        private static Dictionary<string, object> JsonElementToDict(JsonElement element)
        {
            var dict = new Dictionary<string, object>();
            foreach (var prop in element.EnumerateObject())
            {
                dict[prop.Name] = prop.Value.Clone();
            }
            return dict;
        }
    }
}