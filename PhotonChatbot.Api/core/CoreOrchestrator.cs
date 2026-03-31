using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PhotonChatbot.Api.Retrieval;
using PhotonChatbot.Api.Services;

namespace PhotonChatbot.Api.Core
{
    public class CoreOrchestrator
    {
        private readonly ShippingService _shippingService;
        private readonly AuthService _authService;
        private readonly IConfiguration _config;
        private readonly ILogger<CoreOrchestrator> _logger;
        private readonly HttpClient _httpClient;

        public CoreOrchestrator(ShippingService shippingService, AuthService authService,
            IConfiguration config, ILogger<CoreOrchestrator> logger, HttpClient httpClient)
        {
            _shippingService = shippingService;
            _authService = authService;
            _config = config;
            _logger = logger;
            _httpClient = httpClient;
        }

        #region Conversation State

        public class ConversationState
        {
            public string? FlowMode { get; set; }
            public string? FromPincode { get; set; }
            public string? ToPincode { get; set; }
            public double? Weight { get; set; }
            public double? Length { get; set; }
            public double? Width { get; set; }
            public double? Height { get; set; }
            public List<Dictionary<string, object>> AvailableWarehouses { get; set; } = new();
            public Dictionary<string, object>? Warehouse { get; set; }
            public List<Dictionary<string, object>> AvailableShipto { get; set; } = new();
            public Dictionary<string, object>? Shipto { get; set; }
            public string? Product { get; set; }
            public int? Quantity { get; set; }
            public double? InvoiceAmount { get; set; }
            public int? NoOfBoxes { get; set; }
            public List<Dictionary<string, object>> AvailableServices { get; set; } = new();
            public string? CarrierId { get; set; }
            public string? ServiceId { get; set; }
            public string? CarrierCode { get; set; }
            public string? ServiceCode { get; set; }
            public string? CarrierType { get; set; }
            public string? CId { get; set; }
            public string? SId { get; set; }
            public bool AwaitingConfirmation { get; set; }
            public bool NewAddressMode { get; set; }
            public string? NewName { get; set; }
            public string? NewPhone { get; set; }
            public string? NewEmail { get; set; }
            public string? NewAddress1 { get; set; }
            public string? NewAddress2 { get; set; }
            public string? NewPostalCode { get; set; }
            public string? NewCity { get; set; }
            public string? NewState { get; set; }
            public string Language { get; set; } = "english";
            public List<Dictionary<string, object>> RecentShipments { get; set; } = new();
            public Dictionary<string, object>? SelectedPastShipment { get; set; }
            public bool ModifyMode { get; set; }
            public bool SmartFlow { get; set; }
            public List<double> WeightSuggestions { get; set; } = new();
            public Dictionary<string, List<double>> DimensionSuggestions { get; set; } = new();
            public List<int> BoxSuggestions { get; set; } = new();
            public Dictionary<string, object>? AiSuggestion { get; set; }
            public Dictionary<string, string>? AddressAi { get; set; }
        }

        public static ConversationState State { get; private set; } = new();

        public static void ResetState()
        {
            State = new ConversationState();
        }

        #endregion

        #region SVG Icons

        public const string LOCATION_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><path d='M12 21s7-5.5 7-11a7 7 0 1 0-14 0c0 5.5 7 11 7 11z'/><circle cx='12' cy='10' r='2.5'/></svg>";
        public const string WEIGHT_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><path d='M6 9h12l-1 10H7L6 9z'/><path d='M9 9a3 3 0 0 1 6 0'/></svg>";
        public const string DIM_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><path d='M3 7h18M3 17h18'/><path d='M6 7v10M18 7v10'/></svg>";
        public const string BOX_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><path d='M3 7l9-4 9 4-9 4-9-4z'/><path d='M3 7v10l9 4 9-4V7'/></svg>";
        public const string MONEY_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><circle cx='12' cy='12' r='9'/><path d='M9 12h6'/><path d='M12 9v6'/></svg>";
        public const string CALENDAR_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><rect x='3' y='5' width='18' height='16' rx='2'/><path d='M16 3v4M8 3v4M3 11h18'/></svg>";
        public const string TRUCK_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><rect x='1' y='3' width='15' height='13'/><polygon points='16,8 20,8 23,11 23,16 16,16'/><circle cx='5.5' cy='18.5' r='2.5'/><circle cx='18.5' cy='18.5' r='2.5'/></svg>";
        public const string WAREHOUSE_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:6px'><path d='M3 9l9-6 9 6'/><path d='M4 10v10h16V10'/><path d='M9 21V12h6v9'/></svg>";
        public const string HOME_ICON = "<svg viewBox='0 0 24 24' width='20' height='20' style='vertical-align:middle;margin-right:6px'><path d='M3 10l9-7 9 7'/><path d='M5 10v10h14V10'/></svg>";
        public const string PLUS_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:6px'><path d='M12 5v14M5 12h14'/></svg>";
        public const string CHART_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' style='vertical-align:middle;margin-right:5px'><path d='M4 19V5'/><path d='M10 19V9'/><path d='M16 19V13'/><path d='M22 19H2'/></svg>";
        public const string SPARKLE_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' fill='none' stroke='currentColor' stroke-width='2' style='vertical-align:middle;margin-right:5px'><path d='M12 2l2.4 7.2L22 12l-7.6 2.8L12 22l-2.4-7.2L2 12l7.6-2.8z'/></svg>";
        public const string WARNING_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' fill='none' stroke='currentColor' stroke-width='2' style='vertical-align:middle;margin-right:5px'><path d='M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z'/><line x1='12' y1='9' x2='12' y2='13'/><line x1='12' y1='17' x2='12.01' y2='17'/></svg>";
        public const string EDIT_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' fill='none' stroke='currentColor' stroke-width='2' style='vertical-align:middle;margin-right:5px'><path d='M11 4H4a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7'/><path d='M18.5 2.5a2.121 2.121 0 0 1 3 3L12 15l-4 1 1-4 9.5-9.5z'/></svg>";
        public const string CANCEL_ICON = "<svg viewBox='0 0 24 24' width='16' height='16' fill='none' stroke='currentColor' stroke-width='2' style='vertical-align:middle;margin-right:5px'><circle cx='12' cy='12' r='10'/><line x1='15' y1='9' x2='9' y2='15'/><line x1='9' y1='9' x2='15' y2='15'/></svg>";

        #endregion

        #region Helpers

        public static bool IsValidPincode(string? pin) =>
            Regex.IsMatch(pin ?? "", @"^\d{6}$");

        public static double? SafeFloat(object? value)
        {
            if (value == null) return null;
            if (double.TryParse(value.ToString()?.Trim(), out var result)) return result;
            return null;
        }

        public static void ExtractQuoteFields(string message)
        {
            var msg = message.ToLower().Trim();
            var pincodes = Regex.Matches(msg, @"\b\d{6}\b");
            foreach (Match pin in pincodes)
            {
                if (string.IsNullOrEmpty(State.FromPincode)) State.FromPincode = pin.Value;
                else if (string.IsNullOrEmpty(State.ToPincode)) State.ToPincode = pin.Value;
            }

            var weightPatterns = new[] { @"(\d+(?:\.\d+)?)\s*kg", @"weight\s*(\d+(?:\.\d+)?)" };
            foreach (var pattern in weightPatterns)
            {
                var match = Regex.Match(msg, pattern);
                if (match.Success && double.TryParse(match.Groups[1].Value, out var w))
                {
                    State.Weight = w;
                    break;
                }
            }

            if (State.FlowMode == "quote" && !State.Weight.HasValue)
            {
                var singleNumber = Regex.Match(msg, @"^\d+(?:\.\d+)?$");
                if (singleNumber.Success)
                {
                    var value = double.Parse(singleNumber.Value);
                    if (!Regex.IsMatch(msg, @"^\d{6}$") && value <= 1000)
                    {
                        State.Weight = value;
                        return;
                    }
                }
            }

            var dimPatterns = new[] { @"(\d+)[x×*](\d+)[x×*](\d+)", @"(\d+)\s+(\d+)\s+(\d+)" };
            foreach (var pattern in dimPatterns)
            {
                var match = Regex.Match(msg, pattern);
                if (match.Success)
                {
                    if (double.TryParse(match.Groups[1].Value, out var l)) State.Length = l;
                    if (double.TryParse(match.Groups[2].Value, out var w)) State.Width = w;
                    if (double.TryParse(match.Groups[3].Value, out var h)) State.Height = h;
                    break;
                }
            }
        }

        public static string? DetectIntent(string message)
        {
            var msg = message.ToLower().Trim();
            var infoPrefixes = new[] { "how", "what", "why", "explain", "tell me about", "describe", "show me how", "can you explain", "what is", "what are", "how to", "how does", "how do", "where", "when", "who" };
            var infoKeywords = new[] { "working", "work", "process", "flow", "feature", "module", "overview", "about", "mean", "meaning", "difference", "generate", "pending", "without label", "not generated", "history", "report", "dashboard", "spot", "analytics", "example", "another example", "other example", "more example" };

            var isQuestion = infoPrefixes.Any(p => msg.StartsWith(p));
            var hasInfoWord = infoKeywords.Any(w => msg.Contains(w));
            var examplePhrases = new[] { "give me example", "give me other example", "give me another example", "show me example", "another example", "other example", "more example", "different example", "one more example" };
            if (examplePhrases.Any(p => msg.Contains(p))) return null;
            if (isQuestion && hasInfoWord) return null;

            var trackPhrases = new[] { "track my", "track shipment", "track package", "track parcel", "track order", "track it", "tracking status", "where is my", "check status" };
            if (trackPhrases.Any(p => msg.Contains(p))) return "tracking";

            var quotePhrases = new[] { "get quote", "get a quote", "shipping quote", "check rate", "get rate", "shipping rate", "what will it cost to ship", "how much to ship", "price for shipping", "shipping cost", "quote from", "rate from" };
            if (quotePhrases.Any(p => msg.Contains(p))) return "quote";
            if (new[] { "quote", "rate", "price", "cost" }.Contains(msg)) return "quote";

            var shipPhrases = new[] { "create shipment", "create a shipment", "new shipment", "ship a box", "ship from", "ship to", "send package", "send parcel", "send a package", "book shipment", "book a shipment", "ship it", "start shipping" };
            if (shipPhrases.Any(p => msg.Contains(p))) return "shipping";
            if (new[] { "ship", "shipment", "create shipment", "send", "parcel", "courier", "deliver" }.Contains(msg)) return "shipping";

            var labelPhrases = new[] { "print label", "get label", "download label", "shipping label", "print my label", "label download" };
            if (labelPhrases.Any(p => msg.Contains(p))) return "print_label";
            if (new[] { "label", "print label" }.Contains(msg)) return "print_label";

            if (msg == "help") return "help";
            return null;
        }

        private static string GetStr(Dictionary<string, object>? dict, string key, string fallback = "")
        {
            if (dict == null) return fallback;
            if (!dict.TryGetValue(key, out var val)) return fallback;
            if (val is JsonElement je)
            {
                if (je.ValueKind == JsonValueKind.String) return je.GetString() ?? fallback;
                return je.ToString();
            }
            return val?.ToString() ?? fallback;
        }

        private static double GetNum(Dictionary<string, object>? dict, string key, double fallback = 0)
        {
            var s = GetStr(dict, key);
            if (double.TryParse(s, out var v)) return v;
            return fallback;
        }

        private static int GetInt(Dictionary<string, object>? dict, string key, int fallback = 0)
        {
            var s = GetStr(dict, key);
            if (int.TryParse(s, out var v)) return v;
            return fallback;
        }

        private static Dictionary<string, object>? SelectBestCourier(List<Dictionary<string, object>> services)
        {
            if (services.Count == 0) return null;
            return services.OrderBy(s =>
            {
                double price = 999999;
                double.TryParse(GetStr(s, "totalCharges"), out price);
                return price;
            }).ThenBy(s =>
            {
                int days = 999;
                int.TryParse(GetStr(s, "businessDaysInTransit"), out days);
                return days;
            }).First();
        }

        #endregion

        #region Main Handler

        public async Task<Dictionary<string, object>> HandleChatAsync(string userMessage)
        {
            try
            {
                userMessage = userMessage.Trim();
                var msg = userMessage.ToLower();
                var intent = DetectIntent(msg);
                var userName = await _authService.GetLoggedUserNameAsync();

                // LLM Parser for unknown intents
                if (intent == null)
                {
                    var extracted = await LlmExtractShippingDetailsAsync(userMessage);
                    if (extracted != null)
                    {
                        if (extracted.ContainsKey("from_pincode") && extracted["from_pincode"] != null)
                            State.FromPincode = extracted["from_pincode"]?.ToString();
                        if (extracted.ContainsKey("to_pincode") && extracted["to_pincode"] != null)
                            State.ToPincode = extracted["to_pincode"]?.ToString();
                        if (extracted.ContainsKey("weight") && double.TryParse(extracted["weight"]?.ToString(), out var ew))
                            State.Weight = ew;
                        if (extracted.ContainsKey("length") && double.TryParse(extracted["length"]?.ToString(), out var el))
                            State.Length = el;
                        if (extracted.ContainsKey("width") && double.TryParse(extracted["width"]?.ToString(), out var ewi))
                            State.Width = ewi;
                        if (extracted.ContainsKey("height") && double.TryParse(extracted["height"]?.ToString(), out var eh))
                            State.Height = eh;

                        if (!string.IsNullOrEmpty(State.FromPincode) && !string.IsNullOrEmpty(State.ToPincode))
                            State.FlowMode = "quote";
                    }
                }

                // CANCEL
                if (new[] { "cancel", "reset", "start over" }.Contains(msg))
                {
                    ResetState();
                    return R("Conversation reset successfully.");
                }

                // GREETING
                if (new[] { "hi", "hello", "hey", "hii" }.Contains(msg))
                {
                    ResetState();
                    return new Dictionary<string, object>
                    {
                        ["response"] = $"Hi {userName}\nWhat would you like to do today?",
                        ["options"] = new List<Dictionary<string, string>>
                        {
                            new() { ["label"] = "Create Shipment", ["value"] = "create shipment" },
                            new() { ["label"] = "Get Quote", ["value"] = "quote" },
                            new() { ["label"] = "Track Shipment", ["value"] = "tracking" },
                            new() { ["label"] = "Print Label", ["value"] = "print label" }
                        }
                    };
                }

                // TRACKING FLOW
                if (intent == "tracking")
                {
                    ResetState();
                    State.FlowMode = "tracking";
                    return R("<b>Sure! Please provide your tracking number.</b>");
                }

                // LABEL DOWNLOAD
                if (userMessage.StartsWith("label_"))
                {
                    var trackingNo = userMessage.Replace("label_", "");
                    return R(BuildLabelDownloadHtml(trackingNo));
                }

                if (State.FlowMode == "print_label" && Regex.IsMatch(userMessage.Trim(), @"^\d{10,20}$"))
                    return R(BuildLabelDownloadHtml(userMessage.Trim()));

                // Direct tracking number
                if (Regex.IsMatch(userMessage.Trim(), @"^\d{10,20}$"))
                {
                    if (State.FlowMode != "tracking") State.FlowMode = "tracking";
                    var result = await _shippingService.GetTrackingAsync(userMessage.Trim());
                    ResetState();
                    return FormatTracking(result);
                }

                if (State.FlowMode == "tracking")
                {
                    var trackingNo = userMessage.Trim();
                    if (trackingNo.ToLower() == "tracking" || string.IsNullOrEmpty(trackingNo))
                        return R("<b>Please enter your tracking number.</b>");
                    if (!Regex.IsMatch(trackingNo, @"^\d{10,20}$"))
                        return R("<b>Invalid tracking number format. Please enter a valid tracking number (10-20 digits).</b>");
                    var result = await _shippingService.GetTrackingAsync(trackingNo);
                    ResetState();
                    return FormatTracking(result);
                }

                // PRINT LABEL
                if (intent == "print_label")
                {
                    ResetState();
                    State.FlowMode = "print_label";
                    var shipments = new List<Dictionary<string, object>>();
                    for (int i = 0; i < 7; i++)
                    {
                        var checkDate = DateTime.Now.AddDays(-i).ToString("yyyy-MM-dd");
                        var recent = await _shippingService.GetRecentShipmentsAsync(checkDate);
                        if (GetInt(recent, "statusCode") == 200)
                        {
                            var data = GetJsonArray(recent, "data");
                            shipments.AddRange(data);
                        }
                    }

                    var options = new List<Dictionary<string, string>>();
                    foreach (var s in shipments.Take(5))
                    {
                        var tracking = GetStr(s, "trackingNo") ?? GetStr(s, "trackingNumber");
                        if (!string.IsNullOrEmpty(tracking))
                            options.Add(new() { ["label"] = tracking, ["value"] = tracking });
                    }
                    return new Dictionary<string, object> { ["response"] = "<b>Select shipment to print label:</b>", ["options"] = options };
                }

                if (State.FlowMode == "print_label" && Regex.IsMatch(userMessage, @"^\d+$"))
                    return R(BuildLabelDownloadHtml(userMessage));

                // HELP
                if (intent == "help")
                    return R($"Absolutely {userName}!\n\nI can help you with:\n• Shipping Quotes (rates & pricing)\n• Creating Shipments\n• Shipment Tracking\n\nWhich one do you need help with?");

                // QUOTE FLOW
                if (intent == "quote")
                {
                    ResetState();
                    State.FlowMode = "quote";
                    return R("Sure! I can help you with shipping rates.<br><br><b>Please provide:</b><br><b>From</b> Pincode<br><b>To</b> Pincode<br><b>Weight</b> (kg)<br><b>Dimensions</b> (L W H)");
                }

                if (State.FlowMode == "quote" && State.AvailableServices.Count == 0)
                {
                    ExtractQuoteFields(userMessage);
                    var requiredFields = new Dictionary<string, string>
                    {
                        ["FromPincode"] = "From Pincode", ["ToPincode"] = "To Pincode",
                        ["Weight"] = "Weight (kg)", ["Length"] = "Length (cm)",
                        ["Width"] = "Width (cm)", ["Height"] = "Height (cm)"
                    };
                    var missing = new List<string>();
                    if (string.IsNullOrEmpty(State.FromPincode)) missing.Add("From Pincode");
                    if (string.IsNullOrEmpty(State.ToPincode)) missing.Add("To Pincode");
                    if (!State.Weight.HasValue) missing.Add("Weight (kg)");
                    if (!State.Length.HasValue) missing.Add("Length (cm)");
                    if (!State.Width.HasValue) missing.Add("Width (cm)");
                    if (!State.Height.HasValue) missing.Add("Height (cm)");

                    if (missing.Count > 0)
                        return R("<b>Please provide:</b>\n" + string.Join("\n", missing));

                    var result = await _shippingService.GetQuoteAsync(
                        State.FromPincode!, State.ToPincode!,
                        State.Weight!.Value, State.Length!.Value, State.Width!.Value, State.Height!.Value);

                    var response = FormatQuote(result);
                    State.FlowMode = null;

                    if (response.ContainsKey("options") && response["options"] is List<Dictionary<string, string>> opts)
                    {
                        opts.Add(new() { ["label"] = "Yes, Create Shipment", ["value"] = "start_shipping" });
                        opts.Add(new() { ["label"] = "No", ["value"] = "cancel_shipping" });
                    }
                    return response;
                }

                // START SHIPPING FROM QUOTE
                if (userMessage == "start_shipping")
                {
                    State.FlowMode = "shipping";
                    var warehouses = await _shippingService.GetAllWarehousesAsync();
                    if (warehouses.Count == 0) return R("No warehouse found.");
                    State.AvailableWarehouses = warehouses;
                    return BuildWarehouseSelection(warehouses);
                }

                // SHIPPING FLOW
                if (intent == "shipping" && State.FlowMode == null)
                {
                    ResetState();
                    State.FlowMode = "shipping";

                    var allShipments = new List<Dictionary<string, object>>();
                    for (int i = 0; i < 7; i++)
                    {
                        var checkDate = DateTime.Now.AddDays(-i).ToString("yyyy-MM-dd");
                        var recent = await _shippingService.GetRecentShipmentsAsync(checkDate);
                        if (GetInt(recent, "statusCode") == 200)
                            allShipments.AddRange(GetJsonArray(recent, "data"));
                    }

                    if (allShipments.Count > 0)
                    {
                        var analysis = AnalyzeRecentShipments(allShipments);
                        if (analysis != null)
                        {
                            State.WeightSuggestions = ((List<(double Val, int Cnt)>)analysis["weight"]).Select(x => x.Val).ToList();
                            State.DimensionSuggestions = new Dictionary<string, List<double>>
                            {
                                ["length"] = ((List<(double Val, int Cnt)>)analysis["length"]).Select(x => x.Val).ToList(),
                                ["width"] = ((List<(double Val, int Cnt)>)analysis["width"]).Select(x => x.Val).ToList(),
                                ["height"] = ((List<(double Val, int Cnt)>)analysis["height"]).Select(x => x.Val).ToList()
                            };
                            State.BoxSuggestions = ((List<(int Val, int Cnt)>)analysis["boxes"]).Select(x => x.Val).ToList();
                            State.AiSuggestion = analysis;

                            var fromCity = analysis["from_city"]?.ToString() ?? "";
                            var toCity = analysis["to_city"]?.ToString() ?? "";
                            var topWeight = State.WeightSuggestions.FirstOrDefault();
                            var topL = State.DimensionSuggestions.GetValueOrDefault("length")?.FirstOrDefault() ?? 0;
                            var topW = State.DimensionSuggestions.GetValueOrDefault("width")?.FirstOrDefault() ?? 0;
                            var topH = State.DimensionSuggestions.GetValueOrDefault("height")?.FirstOrDefault() ?? 0;

                            return new Dictionary<string, object>
                            {
                                ["response"] = $"{CHART_ICON} <b>Shipment Insights</b> (Last 30 Days)<br><br>" +
                                    $"<b>Most used route:</b> {fromCity} → {toCity}<br>" +
                                    $"<b>Most common weight:</b> {topWeight} kg<br>" +
                                    $"<b>Most common dimensions:</b> {topL}x{topW}x{topH}<br><br>" +
                                    "What would you like to do?",
                                ["options"] = new List<Dictionary<string, string>>
                                {
                                    new() { ["label"] = $"{TRUCK_ICON} Ship Using Most Frequent Details", ["value"] = "smart_ship" },
                                    new() { ["label"] = $"{WAREHOUSE_ICON} Select Warehouse Manually", ["value"] = "fresh" }
                                }
                            };
                        }

                        State.RecentShipments = allShipments.Take(5).ToList();
                        var options = new List<Dictionary<string, string>>();
                        for (int i = 0; i < State.RecentShipments.Count; i++)
                        {
                            var s = State.RecentShipments[i];
                            var label = $"{GetStr(s, "carrierId")} - {GetStr(s, "carrierType")}\n{GetStr(s, "cityFrom")} → {GetStr(s, "shipToCityName")} | {GetStr(s, "weight")}kg | {GetStr(s, "length")}x{GetStr(s, "width")}x{GetStr(s, "height")}";
                            options.Add(new() { ["label"] = label, ["value"] = $"past_{i + 1}" });
                        }
                        options.Add(new() { ["label"] = $"{PLUS_ICON} Start Fresh Shipment", ["value"] = "fresh" });
                        return new Dictionary<string, object> { ["response"] = "I found your recent shipments. Select one to continue:", ["options"] = options };
                    }

                    var wh = await _shippingService.GetAllWarehousesAsync();
                    if (wh.Count == 0) return R("No warehouse found.");
                    State.AvailableWarehouses = wh;
                    return BuildWarehouseSelection(wh);
                }

                // PAST SHIPMENT SELECTION
                if (State.FlowMode == "shipping" && userMessage.StartsWith("past_"))
                {
                    var index = int.Parse(userMessage.Split('_')[1]) - 1;
                    if (index < 0 || index >= State.RecentShipments.Count)
                        return R("Invalid selection.");
                    State.SelectedPastShipment = State.RecentShipments[index];
                    return new Dictionary<string, object>
                    {
                        ["response"] = "What would you like to do?",
                        ["options"] = new List<Dictionary<string, string>>
                        {
                            new() { ["label"] = $"{TRUCK_ICON} Ship Same Details", ["value"] = "ship_same" },
                            new() { ["label"] = $"{EDIT_ICON} Modify Details & Create New Shipment", ["value"] = "modify_past" },
                            new() { ["label"] = $"{CANCEL_ICON} Cancel", ["value"] = "cancel" }
                        }
                    };
                }

                // FRESH SHIPMENT
                if (userMessage == "fresh")
                {
                    var warehouses = await _shippingService.GetAllWarehousesAsync();
                    if (warehouses.Count == 0) return R("No warehouse found.");
                    State.AvailableWarehouses = warehouses;
                    return BuildWarehouseSelection(warehouses);
                }

                // SMART SHIP
                if (userMessage == "smart_ship")
                {
                    State.SmartFlow = true;
                    var analysis = State.AiSuggestion;
                    if (analysis == null) return R("No AI suggestion available.");

                    State.Product = null; State.Quantity = null; State.InvoiceAmount = null;
                    State.NoOfBoxes = null; State.CarrierId = null; State.ServiceId = null;
                    State.CarrierCode = null; State.ServiceCode = null; State.AwaitingConfirmation = false;

                    var ws = ((List<(double Val, int Cnt)>)analysis["weight"]);
                    State.Weight = ws.FirstOrDefault().Val;
                    var ls = ((List<(double Val, int Cnt)>)analysis["length"]);
                    State.Length = ls.FirstOrDefault().Val;
                    var wis = ((List<(double Val, int Cnt)>)analysis["width"]);
                    State.Width = wis.FirstOrDefault().Val;
                    var hs = ((List<(double Val, int Cnt)>)analysis["height"]);
                    State.Height = hs.FirstOrDefault().Val;

                    var warehouses = await _shippingService.GetAllWarehousesAsync();
                    State.AvailableWarehouses = warehouses;
                    State.Warehouse = null;
                    var fromCity = analysis["from_city"]?.ToString()?.ToLower() ?? "";
                    foreach (var w in warehouses)
                    {
                        if (GetStr(w, "city").ToLower() == fromCity) { State.Warehouse = w; break; }
                    }

                    var shiptoList = await _shippingService.GetAllShiptoAddressesAsync();
                    State.AvailableShipto = shiptoList;
                    State.Shipto = null;
                    var toCity = analysis["to_city"]?.ToString()?.ToLower() ?? "";
                    foreach (var s in shiptoList)
                    {
                        if (GetStr(s, "city").ToLower() == toCity) { State.Shipto = s; break; }
                    }

                    if (State.Warehouse == null || State.Shipto == null)
                        return BuildWarehouseSelection(warehouses, $"{WARNING_ICON} <b>Unable to auto-match addresses.</b><br>Please select a warehouse manually:");

                    return R($"<b>{SPARKLE_ICON} Suggested shipment details loaded</b><br><br>{LOCATION_ICON} <b>From:</b> {analysis["from_city"]}<br>{LOCATION_ICON} <b>To:</b> {analysis["to_city"]}<br>{WEIGHT_ICON} <b>Weight:</b> {State.Weight} kg<br>{DIM_ICON} <b>Dimensions:</b> {State.Length} x {State.Width} x {State.Height} cm<br><br><b>Enter Product Name:</b>");
                }

                // SHIP SAME
                if (userMessage == "ship_same")
                {
                    var past = State.SelectedPastShipment;
                    if (past == null) return R("No shipment selected.");

                    State.Weight = GetNum(past, "weight");
                    State.Length = GetNum(past, "length");
                    State.Width = GetNum(past, "width");
                    State.Height = GetNum(past, "height");
                    State.Product = "General Goods"; State.Quantity = 1;
                    State.InvoiceAmount = 1000;
                    State.NoOfBoxes = GetInt(past, "noOfPackages", 1);

                    var warehouses = await _shippingService.GetAllWarehousesAsync();
                    State.AvailableWarehouses = warehouses;
                    foreach (var w in warehouses)
                        if (GetStr(w, "city") == GetStr(past, "cityFrom")) { State.Warehouse = w; break; }

                    var shiptoList = await _shippingService.GetAllShiptoAddressesAsync();
                    State.AvailableShipto = shiptoList;
                    foreach (var s in shiptoList)
                        if (GetStr(s, "city") == GetStr(past, "shipToCityName")) { State.Shipto = s; break; }

                    if (State.Warehouse == null || State.Shipto == null)
                        return BuildWarehouseSelection(warehouses, "Please select warehouse to continue:");

                    var result = await _shippingService.GetQuoteAsync(
                        GetStr(State.Warehouse, "postalCode"), GetStr(State.Shipto, "postalCode"),
                        State.Weight!.Value, State.Length!.Value, State.Width!.Value, State.Height!.Value,
                        ToStringDict(State.Warehouse), ToStringDict(State.Shipto));

                    State.AvailableServices = GetServicesFromQuote(result);
                    return FormatQuote(result);
                }

                // MODIFY PAST
                if (msg == "modify_past")
                {
                    var past = State.SelectedPastShipment;
                    if (past == null) return R("No shipment selected. Please choose a shipment first.");
                    State.ModifyMode = true;
                    State.Weight = GetNum(past, "weight");
                    State.Length = GetNum(past, "length");
                    State.Width = GetNum(past, "width");
                    State.Height = GetNum(past, "height");
                    State.NoOfBoxes = GetInt(past, "noOfPackages", 1);
                    State.Product = "General Goods"; State.Quantity = 1; State.InvoiceAmount = 0;

                    var warehouses = await _shippingService.GetAllWarehousesAsync();
                    State.AvailableWarehouses = warehouses;
                    State.Warehouse = null;
                    foreach (var w in warehouses)
                        if (GetStr(w, "city").Trim().ToLower() == GetStr(past, "cityFrom").Trim().ToLower()) { State.Warehouse = w; break; }

                    var shiptoList = await _shippingService.GetAllShiptoAddressesAsync();
                    State.AvailableShipto = shiptoList;
                    State.Shipto = null;
                    foreach (var s in shiptoList)
                        if (GetStr(s, "city").Trim().ToLower() == GetStr(past, "shipToCityName").Trim().ToLower()) { State.Shipto = s; break; }

                    if (State.Warehouse == null || State.Shipto == null)
                        return R("Unable to auto-match warehouse or ShipTo. Please select manually.");

                    return new Dictionary<string, object>
                    {
                        ["type"] = "edit_form",
                        ["title"] = "Modify Shipment Details",
                        ["submit_action"] = "submit_modify_form",
                        ["fields"] = new List<Dictionary<string, object>>
                        {
                            new() { ["name"] = "product", ["label"] = "Product", ["type"] = "text", ["value"] = State.Product! },
                            new() { ["name"] = "quantity", ["label"] = "Quantity", ["type"] = "number", ["value"] = State.Quantity! },
                            new() { ["name"] = "invoice_amount", ["label"] = "Invoice Amount", ["type"] = "number", ["value"] = State.InvoiceAmount! },
                            new() { ["name"] = "noOfBoxes", ["label"] = "No of Boxes", ["type"] = "number", ["value"] = State.NoOfBoxes! },
                            new() { ["name"] = "weight", ["label"] = "Weight (kg)", ["type"] = "number", ["value"] = State.Weight! },
                            new() { ["name"] = "length", ["label"] = "Length (cm)", ["type"] = "number", ["value"] = State.Length! },
                            new() { ["name"] = "width", ["label"] = "Width (cm)", ["type"] = "number", ["value"] = State.Width! },
                            new() { ["name"] = "height", ["label"] = "Height (cm)", ["type"] = "number", ["value"] = State.Height! }
                        }
                    };
                }

                // SUBMIT MODIFY FORM
                if (userMessage.StartsWith("submit_modify_form:"))
                {
                    var jsonData = userMessage.Replace("submit_modify_form:", "");
                    var updated = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonData);
                    if (updated != null)
                    {
                        if (updated.TryGetValue("product", out var p)) State.Product = p?.ToString();
                        if (updated.TryGetValue("quantity", out var q) && int.TryParse(q?.ToString(), out var qi)) State.Quantity = qi;
                        if (updated.TryGetValue("invoice_amount", out var ia) && double.TryParse(ia?.ToString(), out var iad)) State.InvoiceAmount = iad;
                        if (updated.TryGetValue("noOfBoxes", out var nb) && int.TryParse(nb?.ToString(), out var nbi)) State.NoOfBoxes = nbi;
                        if (updated.TryGetValue("weight", out var w) && double.TryParse(w?.ToString(), out var wd)) State.Weight = wd;
                        if (updated.TryGetValue("length", out var l) && double.TryParse(l?.ToString(), out var ld)) State.Length = ld;
                        if (updated.TryGetValue("width", out var wi) && double.TryParse(wi?.ToString(), out var wid)) State.Width = wid;
                        if (updated.TryGetValue("height", out var h) && double.TryParse(h?.ToString(), out var hd)) State.Height = hd;
                    }

                    var result = await _shippingService.GetQuoteAsync(
                        GetStr(State.Warehouse, "postalCode"), GetStr(State.Shipto, "postalCode"),
                        State.Weight!.Value, State.Length!.Value, State.Width!.Value, State.Height!.Value,
                        ToStringDict(State.Warehouse), ToStringDict(State.Shipto));

                    State.AvailableServices = GetServicesFromQuote(result);
                    var bestService = SelectBestCourier(State.AvailableServices);
                    if (bestService != null)
                    {
                        SetCarrierFromService(bestService);
                        State.AwaitingConfirmation = true;
                        return new Dictionary<string, object>
                        {
                            ["response"] = $"AI selected best carrier automatically:\n\nCarrier: {GetStr(bestService, "carrierCode")} - {GetStr(bestService, "serviceDescription")}\nPrice: ₹ {GetStr(bestService, "totalCharges")}\nArrival: {GetStr(bestService, "arrivalDate")}\n\nConfirm shipment?",
                            ["options"] = new List<Dictionary<string, string>>
                            {
                                new() { ["label"] = "Yes, Create Shipment", ["value"] = "yes" },
                                new() { ["label"] = "Choose Manually", ["value"] = "manual_service" }
                            }
                        };
                    }
                    return FormatQuote(result);
                }

                // WAREHOUSE SELECTION
                if (State.FlowMode == "shipping" && State.Warehouse == null && int.TryParse(userMessage, out var whIdx))
                {
                    whIdx--;
                    if (whIdx < 0 || whIdx >= State.AvailableWarehouses.Count) return R("Invalid warehouse selection.");
                    State.Warehouse = State.AvailableWarehouses[whIdx];

                    var shipto = await _shippingService.GetAllShiptoAddressesAsync();
                    if (shipto.Count == 0) return R("No ShipTo addresses found.");
                    State.AvailableShipto = shipto;

                    var options = new List<Dictionary<string, string>>();
                    for (int i = 0; i < shipto.Count; i++)
                    {
                        var s = shipto[i];
                        options.Add(new() { ["label"] = $"{GetStr(s, "addressName")} - {GetStr(s, "city")} ({GetStr(s, "postalCode")})", ["value"] = (i + 1).ToString() });
                    }
                    options.Add(new() { ["label"] = $"{PLUS_ICON} Add New Address", ["value"] = "add_new" });
                    return new Dictionary<string, object> { ["response"] = $"<b>{HOME_ICON} Select ShipTo Address:</b>", ["options"] = options };
                }

                // NEW ADDRESS FLOW
                if (State.NewAddressMode)
                {
                    if (string.IsNullOrEmpty(State.NewName)) { State.NewName = userMessage; return R("<b>Enter Phone:</b>"); }
                    if (string.IsNullOrEmpty(State.NewPhone))
                    {
                        var phone = Regex.Replace(userMessage, @"\D", "");
                        if (phone.Length != 10) return R("Phone must be 10 digits.");
                        State.NewPhone = phone; return R("<b>Enter Email:</b>");
                    }
                    if (string.IsNullOrEmpty(State.NewEmail)) { State.NewEmail = userMessage; return R("<b>Enter Address Line 1:</b>"); }
                    if (string.IsNullOrEmpty(State.NewAddress1)) { State.NewAddress1 = userMessage; return R("<b>Enter Postal Code:</b>"); }
                    if (string.IsNullOrEmpty(State.NewPostalCode))
                    {
                        var postal = Regex.Replace(userMessage, @"\D", "");
                        if (!IsValidPincode(postal)) return R("<b>Postal code must be 6 digits.</b>");
                        var pinData = await _shippingService.GetPincodeDetailsAsync(postal);
                        if (pinData == null) return R("<b>Invalid pincode.</b>");
                        State.NewPostalCode = postal;
                        State.NewCity = pinData["city"];
                        State.NewState = pinData["state"];
                        var saveState = new Dictionary<string, object?>
                        {
                            ["new_name"] = State.NewName, ["new_phone"] = State.NewPhone,
                            ["new_email"] = State.NewEmail, ["new_address1"] = State.NewAddress1,
                            ["new_address2"] = State.NewAddress2, ["new_postalCode"] = State.NewPostalCode,
                            ["new_city"] = State.NewCity, ["new_state"] = State.NewState
                        };
                        var saveResult = await _shippingService.SaveNewShiptoAddressAsync(saveState);
                        if (GetInt(saveResult, "statusCode") != 200) return R("<b>Failed to save address.</b>");
                        State.NewAddressMode = false;
                        var addresses = await _shippingService.GetAllShiptoAddressesAsync();
                        State.Shipto = addresses.LastOrDefault();
                        return R("<b>Address saved. Enter Product Name:</b>");
                    }
                }

                // SHIPTO SELECTION
                if (State.Warehouse != null && State.Shipto == null)
                {
                    if (userMessage == "add_new") { State.NewAddressMode = true; return R("<b>Enter Name:</b>"); }
                    if (int.TryParse(userMessage, out var stIdx))
                    {
                        stIdx--;
                        if (stIdx < 0 || stIdx >= State.AvailableShipto.Count) return R("Invalid ShipTo selection.");
                        State.Shipto = State.AvailableShipto[stIdx];
                        return R("<b>Enter Product Name:</b>");
                    }
                }

                // PRODUCT DETAILS
                if (State.Shipto != null && string.IsNullOrEmpty(State.Product))
                {
                    State.Product = userMessage;
                    return R("<b>Enter Quantity:</b>");
                }
                if (!string.IsNullOrEmpty(State.Product) && !State.Quantity.HasValue)
                {
                    var qty = Regex.Replace(userMessage, @"\D", "");
                    if (string.IsNullOrEmpty(qty)) return R("<b>Quantity must be numeric.</b>");
                    State.Quantity = int.Parse(qty);
                    return R("<b>Enter Invoice Amount:</b>");
                }
                if (State.Quantity.HasValue && !State.InvoiceAmount.HasValue)
                {
                    var amount = SafeFloat(userMessage);
                    if (amount == null) return R("<b>Invoice amount must be numeric.</b>");
                    State.InvoiceAmount = amount;
                    var options = State.BoxSuggestions.Select(b => new Dictionary<string, string> { ["label"] = $"{b} Boxes", ["value"] = b.ToString() }).ToList();
                    return new Dictionary<string, object> { ["response"] = "<b>Enter Number of Boxes:</b>", ["options"] = options };
                }
                if (State.InvoiceAmount.HasValue && !State.NoOfBoxes.HasValue)
                {
                    var boxes = Regex.Replace(userMessage, @"\D", "");
                    if (string.IsNullOrEmpty(boxes)) return R("<b>Number of boxes must be numeric.</b>");
                    State.NoOfBoxes = int.Parse(boxes);

                    if (State.SmartFlow)
                    {
                        var result = await _shippingService.GetQuoteAsync(
                            GetStr(State.Warehouse, "postalCode"), GetStr(State.Shipto, "postalCode"),
                            State.Weight!.Value, State.Length!.Value, State.Width!.Value, State.Height!.Value,
                            ToStringDict(State.Warehouse), ToStringDict(State.Shipto));
                        State.AvailableServices = GetServicesFromQuote(result);
                        return FormatQuote(result);
                    }

                    var dimOpts = new List<Dictionary<string, string>>();
                    var dl = State.DimensionSuggestions.GetValueOrDefault("length") ?? new();
                    var dw = State.DimensionSuggestions.GetValueOrDefault("width") ?? new();
                    var dh = State.DimensionSuggestions.GetValueOrDefault("height") ?? new();
                    foreach (var l in dl.Take(2))
                        foreach (var w in dw.Take(2))
                            foreach (var h in dh.Take(2))
                                dimOpts.Add(new() { ["label"] = $"{l} x {w} x {h}", ["value"] = $"{l} {w} {h}" });

                    return new Dictionary<string, object> { ["response"] = "<b>Enter Dimensions (L W H):</b>", ["options"] = dimOpts.Take(4).ToList() };
                }
                if (State.NoOfBoxes.HasValue && !State.Length.HasValue)
                {
                    var nums = Regex.Matches(userMessage, @"\d+").Select(m => m.Value).ToList();
                    if (nums.Count != 3) return R("Enter 3 numbers like: 10 10 10");
                    State.Length = double.Parse(nums[0]);
                    State.Width = double.Parse(nums[1]);
                    State.Height = double.Parse(nums[2]);
                    var wOpts = State.WeightSuggestions.Select(w => new Dictionary<string, string> { ["label"] = $"{w} kg", ["value"] = w.ToString() }).ToList();
                    return new Dictionary<string, object> { ["response"] = "<b>Enter Weight (kg):</b>", ["options"] = wOpts };
                }
                if (State.Length.HasValue && !State.Weight.HasValue)
                {
                    var weight = SafeFloat(userMessage);
                    if (weight == null) return R("<b>Weight must be numeric.</b>");
                    State.Weight = weight;
                    var result = await _shippingService.GetQuoteAsync(
                        GetStr(State.Warehouse, "postalCode"), GetStr(State.Shipto, "postalCode"),
                        State.Weight!.Value, State.Length!.Value, State.Width!.Value, State.Height!.Value,
                        ToStringDict(State.Warehouse), ToStringDict(State.Shipto));
                    State.AvailableServices = GetServicesFromQuote(result);
                    return FormatQuote(result);
                }

                // MANUAL SERVICE
                if (userMessage == "manual_service")
                {
                    var options = new List<Dictionary<string, string>>();
                    for (int i = 0; i < State.AvailableServices.Count; i++)
                    {
                        var s = State.AvailableServices[i];
                        options.Add(new() { ["label"] = $"{GetStr(s, "carrierCode")} - {GetStr(s, "serviceDescription")}\n₹ {GetStr(s, "totalCharges")} | {GetStr(s, "businessDaysInTransit")} days", ["value"] = (i + 1).ToString() });
                    }
                    return new Dictionary<string, object> { ["response"] = "Choose carrier service:", ["options"] = options };
                }

                // SERVICE SELECTION
                if (State.AvailableServices.Count > 0 && string.IsNullOrEmpty(State.CarrierId) && int.TryParse(userMessage, out var svcIdx))
                {
                    svcIdx--;
                    if (svcIdx < 0 || svcIdx >= State.AvailableServices.Count) return R("Invalid selection.");
                    var selected = State.AvailableServices[svcIdx];
                    SetCarrierFromService(selected);
                    State.AwaitingConfirmation = true;
                    return new Dictionary<string, object>
                    {
                        ["response"] = "<b>Confirm shipment?</b>",
                        ["options"] = new List<Dictionary<string, string>>
                        {
                            new() { ["label"] = "Yes, Create Shipment", ["value"] = "yes" },
                            new() { ["label"] = "Cancel Shipment", ["value"] = "no" }
                        }
                    };
                }

                // CONFIRMATION
                if (State.AwaitingConfirmation)
                {
                    if (msg == "yes")
                    {
                        if (string.IsNullOrEmpty(State.CarrierType)) return R("Carrier type missing. Please reselect service.");
                        var shipState = BuildShipmentState();
                        var result = await _shippingService.CreateShipmentAsync(shipState);
                        ResetState();
                        return FormatShipment(result);
                    }
                    else
                    {
                        ResetState();
                        return R("<b>Shipment cancelled.</b>");
                    }
                }

                // AI RESPONSE GENERATION WITH RAG
                return await GenerateAiResponseAsync(userMessage, userName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "HandleChat error");
                return R("Unable to process your request right now. Please try again.");
            }
        }

        #endregion

        #region AI Response Generation

        private async Task<Dictionary<string, object>> GenerateAiResponseAsync(string userMessage, string userName)
        {
            try
            {
                var systemPrompt = BuildSystemPrompt(userName);
                var ragContext = RagRetriever.BuildContext(userMessage);

                if (!string.IsNullOrEmpty(ragContext))
                {
                    systemPrompt += $"\n\n========================================\nKNOWLEDGE BASE CONTEXT (HIGH PRIORITY)\n========================================\n" +
                        "IMPORTANT: The following context was retrieved from the Photon company knowledge base.\n" +
                        "You MUST use this context to answer the user's question.\n" +
                        "Do NOT say \"I can only assist with...\" when this context is relevant.\n" +
                        "Base your answer primarily on this context.\n" +
                        "Structure the answer with proper HTML formatting (<b>, <br>, bullet points).\n\n" +
                        "CRITICAL: Each chunk below is labeled with its DOCUMENT source name.\n" +
                        "Pay close attention to which DOCUMENT each chunk comes from.\n" +
                        "If the user asks about \"Rate Request\", answer ONLY from chunks labeled \"DOCUMENT: Rate Request\".\n" +
                        "If the user asks about \"Spot Rate Request\", answer ONLY from chunks labeled \"DOCUMENT: Spot Rate Request\".\n" +
                        "Do NOT mix up content from different documents.\n\n" +
                        ragContext;
                }

                var groqApiKey = _config["Groq:ApiKey"];
                var groqModel = _config["Groq:Model"] ?? "llama-3.1-8b-instant";

                if (string.IsNullOrEmpty(groqApiKey))
                    return R("AI service not configured. Please set Groq API key.");

                var requestBody = new
                {
                    model = groqModel,
                    temperature = 0,
                    messages = new[]
                    {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = userMessage }
                    },
                    tools = new object[]
                    {
                        new
                        {
                            type = "function",
                            function = new
                            {
                                name = "get_quote",
                                description = "Get shipping quote when all required fields are available.",
                                parameters = new
                                {
                                    type = "object",
                                    properties = new Dictionary<string, object>
                                    {
                                        ["from_pincode"] = new { type = "string" },
                                        ["to_pincode"] = new { type = "string" },
                                        ["weight"] = new { type = "number" },
                                        ["length"] = new { type = "number" },
                                        ["width"] = new { type = "number" },
                                        ["height"] = new { type = "number" }
                                    }
                                }
                            }
                        },
                        new
                        {
                            type = "function",
                            function = new
                            {
                                name = "get_tracking",
                                description = "Track shipment using tracking number.",
                                parameters = new
                                {
                                    type = "object",
                                    properties = new Dictionary<string, object>
                                    {
                                        ["tracking_number"] = new { type = "string" }
                                    }
                                }
                            }
                        }
                    },
                    tool_choice = "auto"
                };

                var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {groqApiKey}");
                request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                var choice = doc.RootElement.GetProperty("choices")[0].GetProperty("message");

                // Check for tool calls
                if (choice.TryGetProperty("tool_calls", out var toolCalls) && toolCalls.GetArrayLength() > 0)
                {
                    var toolCall = toolCalls[0];
                    var funcName = toolCall.GetProperty("function").GetProperty("name").GetString();
                    var argsJson = toolCall.GetProperty("function").GetProperty("arguments").GetString() ?? "{}";
                    var args = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(argsJson) ?? new();

                    if (funcName == "get_quote")
                    {
                        var requiredFields = new[] { "from_pincode", "to_pincode", "weight", "length", "width", "height" };
                        foreach (var field in requiredFields)
                        {
                            if (!args.ContainsKey(field) || args[field].ValueKind == JsonValueKind.Null)
                                return R($"Please provide {field.Replace('_', ' ')}.");
                        }

                        var fp = args["from_pincode"].GetString() ?? "";
                        var tp = args["to_pincode"].GetString() ?? "";
                        if (!Regex.IsMatch(fp, @"^\d{6}$")) return R("Invalid from pincode. It must be 6 digits.");
                        if (!Regex.IsMatch(tp, @"^\d{6}$")) return R("Invalid to pincode. It must be 6 digits.");

                        var weight = args["weight"].GetDouble();
                        var length = args["length"].GetDouble();
                        var width = args["width"].GetDouble();
                        var height = args["height"].GetDouble();

                        State.FromPincode = fp; State.ToPincode = tp;
                        State.Weight = weight; State.Length = length;
                        State.Width = width; State.Height = height;

                        var result = await _shippingService.GetQuoteAsync(fp, tp, weight, length, width, height);
                        return FormatQuote(result);
                    }
                    else if (funcName == "get_tracking")
                    {
                        var trackingNumber = args.TryGetValue("tracking_number", out var tn) ? tn.GetString() : null;
                        if (string.IsNullOrEmpty(trackingNumber)) return R("Please provide tracking number.");
                        var result = await _shippingService.GetTrackingAsync(trackingNumber);
                        return FormatTracking(result);
                    }
                }

                var finalResponse = choice.TryGetProperty("content", out var content) ? content.GetString() : "Unable to process your request.";
                return R(finalResponse ?? "Unable to process your request.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AI response generation error");
                return R("Unable to process your request right now. Please try again.");
            }
        }

        private async Task<Dictionary<string, object>?> LlmExtractShippingDetailsAsync(string message)
        {
            try
            {
                var groqApiKey = _config["Groq:ApiKey"];
                if (string.IsNullOrEmpty(groqApiKey)) return null;

                var prompt = $"Extract shipping details from the message.\n\nReturn JSON only.\n\nFields:\nfrom_pincode\nto_pincode\nweight\nlength\nwidth\nheight\n\nMessage:\n{message}";

                var requestBody = new
                {
                    model = _config["Groq:Model"] ?? "llama-3.1-8b-instant",
                    temperature = 0,
                    messages = new[]
                    {
                        new { role = "system", content = "Extract logistics data from the user message." },
                        new { role = "user", content = prompt }
                    }
                };

                var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions");
                request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {groqApiKey}");
                request.Content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                var content = doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
                if (string.IsNullOrEmpty(content)) return null;

                return JsonSerializer.Deserialize<Dictionary<string, object>>(content);
            }
            catch
            {
                return null;
            }
        }

        #endregion

        #region Formatters

        private Dictionary<string, object> FormatQuote(Dictionary<string, object> result)
        {
            if (GetInt(result, "statusCode") != 200 && result.ContainsKey("error"))
                return R($"Quote Error: {GetStr(result, "error")}");

            var services = GetServicesFromQuote(result);
            if (services.Count == 0) return R("No courier services available.");

            State.AvailableServices = services;

            var fromDetails = result.ContainsKey("from_details") ? result["from_details"] as Dictionary<string, string> : null;
            var toDetails = result.ContainsKey("to_details") ? result["to_details"] as Dictionary<string, string> : null;

            var msgBuilder = new StringBuilder();
            msgBuilder.Append($"<b>{LOCATION_ICON} From:</b> {fromDetails?.GetValueOrDefault("city")} ({fromDetails?.GetValueOrDefault("state")}), {fromDetails?.GetValueOrDefault("country")}<br>");
            msgBuilder.Append($"<b>{LOCATION_ICON} To:</b> {toDetails?.GetValueOrDefault("city")} ({toDetails?.GetValueOrDefault("state")}), {toDetails?.GetValueOrDefault("country")}<br><br>");
            msgBuilder.Append($"<b>{WEIGHT_ICON} Weight:</b> {State.Weight} kg<br>");
            msgBuilder.Append($"<b>{DIM_ICON} Dimensions:</b> {State.Length} x {State.Width} x {State.Height} cm<br><br>");
            msgBuilder.Append($"<b>{BOX_ICON} Available Shipping Options:</b><br><br>");

            var options = new List<Dictionary<string, string>>();
            for (int i = 0; i < services.Count; i++)
            {
                var s = services[i];
                var label = $"<div class=\"service-card\"><div class=\"service-title\">{GetStr(s, "carrierCode")} - {GetStr(s, "serviceDescription")}</div><div class=\"service-row\"><span>{MONEY_ICON} ₹ {GetStr(s, "totalCharges")}</span><span>{CALENDAR_ICON} {GetStr(s, "businessDaysInTransit")} days</span></div></div>";
                options.Add(new() { ["label"] = label, ["value"] = (i + 1).ToString() });
            }

            return new Dictionary<string, object> { ["response"] = msgBuilder.ToString(), ["options"] = options };
        }

        private static Dictionary<string, object> FormatShipment(Dictionary<string, object> result)
        {
            if (GetInt(result, "statusCode") != 200)
                return R(GetStr(result, "message", GetStr(result, "error", "Shipment failed.")));

            string carrier = "Not Available", tracking = "Not Available";
            if (result.TryGetValue("data", out var dataObj))
            {
                Dictionary<string, object>? data = null;
                if (dataObj is JsonElement je && je.ValueKind == JsonValueKind.Object)
                    data = JsonSerializer.Deserialize<Dictionary<string, object>>(je.GetRawText());
                else if (dataObj is Dictionary<string, object> d)
                    data = d;

                if (data != null)
                {
                    carrier = GetStr(data, "carrierName", GetStr(data, "carrierCode", "Not Available"));
                    tracking = GetStr(data, "trackingNo", GetStr(data, "trackingNumber", "Not Available"));
                }
            }

            return new Dictionary<string, object>
            {
                ["response"] = $"<b>Shipment Created Successfully!</b><br><br><b>Carrier:</b> {carrier}<br><b>Tracking Number:</b> {tracking}<br><br><b>Do you want to print this label?</b>",
                ["options"] = new List<Dictionary<string, string>>
                {
                    new() { ["label"] = "Download Label", ["value"] = $"label_{tracking}" },
                    new() { ["label"] = "Cancel", ["value"] = "cancel" }
                }
            };
        }

        private static Dictionary<string, object> FormatTracking(Dictionary<string, object> result)
        {
            if (GetInt(result, "statusCode") != 200)
                return R(GetStr(result, "error", "Tracking failed."));

            if (!result.TryGetValue("data", out var dataObj))
                return R("<b>No shipment found for this tracking number.</b>");

            Dictionary<string, object>? data = null;
            if (dataObj is JsonElement je)
            {
                if (je.ValueKind == JsonValueKind.Array)
                {
                    if (je.GetArrayLength() == 0) return R("<b>No shipment found for this tracking number.</b>");
                    data = JsonSerializer.Deserialize<Dictionary<string, object>>(je[0].GetRawText());
                }
                else if (je.ValueKind == JsonValueKind.Object)
                {
                    data = JsonSerializer.Deserialize<Dictionary<string, object>>(je.GetRawText());
                }
            }

            if (data == null || data.Count == 0)
                return R("<b>No shipment found for this tracking number.</b>");

            var trackingNo = GetStr(data, "trackingNumber", "N/A");
            var carrierVal = GetStr(data, "carrierId", GetStr(data, "carrierName", "N/A"));
            var service = GetStr(data, "serviceName", "N/A");
            var shipDate = GetStr(data, "shipDate", "N/A");
            var status = GetStr(data, "currentStatus", GetStr(data, "status", GetStr(data, "shipmentStatus", "N/A")));
            var location = GetStr(data, "currentLocation", GetStr(data, "location", GetStr(data, "lastLocation", "N/A")));
            var lastChange = GetStr(data, "lastChanges", GetStr(data, "lastChange", "N/A"));

            return R($"{TRUCK_ICON} <b>Tracking Details</b><br><br>" +
                $"<b>Tracking #:</b> {trackingNo}<br>" +
                $"<b>Carrier:</b> {carrierVal}<br>" +
                $"<b>Service:</b> {service}<br>" +
                $"<b>Status:</b> {status}<br>" +
                $"<b>Location:</b> {location}<br>" +
                $"<b>Ship Date:</b> {shipDate}<br>" +
                $"<b>Last Change:</b> {lastChange}<br>" +
                $"<b>From:</b> {GetStr(data, "cityFrom", "N/A")}, {GetStr(data, "shipFromStateName", "N/A")}, {GetStr(data, "shipFromCountryName", "N/A")}<br>" +
                $"<b>To:</b> {GetStr(data, "shipToCityName", "N/A")}, {GetStr(data, "shipToStateName", "N/A")}, {GetStr(data, "shipToCountryName", "N/A")}");
        }

        #endregion

        #region Private Helpers

        private static Dictionary<string, object> R(string response) =>
            new() { ["response"] = response };

        private static string BuildLabelDownloadHtml(string trackingNo) =>
            $"<b>Download your label:</b><br><br><a href=\"/download-label?tracking_no={trackingNo}\" target=\"_blank\" style=\"display:inline-flex;align-items:center;gap:6px;padding:10px 18px;background:#2f6f6f;color:white;border-radius:8px;text-decoration:none;font-size:13px;font-weight:500;\">{trackingNo}</a>";

        private static Dictionary<string, object> BuildWarehouseSelection(List<Dictionary<string, object>> warehouses, string? header = null)
        {
            var options = warehouses.Select((w, i) =>
                new Dictionary<string, string> { ["label"] = $"{GetStr(w, "addressName")} ({GetStr(w, "city")})", ["value"] = (i + 1).ToString() }
            ).ToList();

            return new Dictionary<string, object>
            {
                ["response"] = header ?? $"<b>{WAREHOUSE_ICON} Please select a warehouse:</b>",
                ["options"] = options
            };
        }

        private void SetCarrierFromService(Dictionary<string, object> selected)
        {
            State.CId = GetStr(selected, "carrierId");
            State.SId = GetStr(selected, "serviceId");
            State.CarrierId = GetStr(selected, "carrierCode");
            State.ServiceId = GetStr(selected, "serviceCode");
            State.CarrierCode = GetStr(selected, "carrierCode");
            State.ServiceCode = GetStr(selected, "serviceCode");
            State.CarrierType = GetStr(selected, "carrierType");
        }

        private Dictionary<string, object?> BuildShipmentState() => new()
        {
            ["warehouse"] = State.Warehouse, ["shipto"] = State.Shipto,
            ["product"] = State.Product, ["quantity"] = State.Quantity,
            ["invoice_amount"] = State.InvoiceAmount, ["weight"] = State.Weight,
            ["length"] = State.Length, ["width"] = State.Width, ["height"] = State.Height,
            ["noOfBoxes"] = State.NoOfBoxes, ["carrierId"] = State.CarrierId,
            ["serviceId"] = State.ServiceId, ["c_id"] = State.CId, ["s_id"] = State.SId,
            ["carrierType"] = State.CarrierType
        };

        private static Dictionary<string, string>? ToStringDict(Dictionary<string, object>? dict)
        {
            if (dict == null) return null;
            return dict.ToDictionary(kv => kv.Key, kv =>
            {
                if (kv.Value is JsonElement je) return je.ValueKind == JsonValueKind.String ? je.GetString() ?? "" : je.ToString();
                return kv.Value?.ToString() ?? "";
            });
        }

        private static List<Dictionary<string, object>> GetServicesFromQuote(Dictionary<string, object> result)
        {
            if (!result.TryGetValue("data", out var dataObj)) return new();
            if (dataObj is JsonElement je && je.ValueKind == JsonValueKind.Object)
            {
                if (je.TryGetProperty("servicesOnDate", out var sod) && sod.ValueKind == JsonValueKind.Array)
                {
                    return sod.EnumerateArray()
                        .Select(s => JsonSerializer.Deserialize<Dictionary<string, object>>(s.GetRawText())!)
                        .ToList();
                }
            }
            return new();
        }

        private static List<Dictionary<string, object>> GetJsonArray(Dictionary<string, object> dict, string key)
        {
            if (!dict.TryGetValue(key, out var val)) return new();
            if (val is JsonElement je && je.ValueKind == JsonValueKind.Array)
                return je.EnumerateArray().Select(e => JsonSerializer.Deserialize<Dictionary<string, object>>(e.GetRawText())!).ToList();
            return new();
        }

        private static Dictionary<string, object>? AnalyzeRecentShipments(List<Dictionary<string, object>> shipments)
        {
            if (shipments.Count == 0) return null;

            var fromCities = new List<string>();
            var toCities = new List<string>();
            var weights = new List<double>();
            var lengths = new List<double>();
            var widths = new List<double>();
            var heights = new List<double>();
            var boxes = new List<int>();

            foreach (var s in shipments)
            {
                var cf = GetStr(s, "cityFrom"); if (!string.IsNullOrEmpty(cf)) fromCities.Add(cf);
                var ct = GetStr(s, "shipToCityName"); if (!string.IsNullOrEmpty(ct)) toCities.Add(ct);
                if (double.TryParse(GetStr(s, "weight").Split(',')[0], out var w)) weights.Add(w);
                if (double.TryParse(GetStr(s, "length").Split(',')[0], out var l)) lengths.Add(l);
                if (double.TryParse(GetStr(s, "width").Split(',')[0], out var wi)) widths.Add(wi);
                if (double.TryParse(GetStr(s, "height").Split(',')[0], out var h)) heights.Add(h);
                if (int.TryParse(GetStr(s, "noOfPackages", "1"), out var b)) boxes.Add(b);
            }

            if (weights.Count == 0) return null;

            return new Dictionary<string, object>
            {
                ["from_city"] = fromCities.GroupBy(x => x).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "",
                ["to_city"] = toCities.GroupBy(x => x).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? "",
                ["weight"] = weights.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => (g.Key, g.Count())).ToList(),
                ["length"] = lengths.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => (g.Key, g.Count())).ToList(),
                ["width"] = widths.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => (g.Key, g.Count())).ToList(),
                ["height"] = heights.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => (g.Key, g.Count())).ToList(),
                ["boxes"] = boxes.GroupBy(x => x).OrderByDescending(g => g.Count()).Take(3).Select(g => (g.Key, g.Count())).ToList()
            };
        }

        private static string BuildSystemPrompt(string userName) =>
            $"You are Photon AI Assistant developed by AvocadoLabs India Pvt Ltd.\n" +
            $"The logged-in user's name is: {userName}.\n\n" +
            "CORE ROLE: You are STRICTLY a Photon Platform Assistant. You ONLY answer questions about:\n" +
            "1. Shipping Quotes 2. Creating Shipments 3. Shipment Tracking 4. Print/Get Labels\n" +
            "5. Photon platform features and modules\n\n" +
            "REJECT any question NOT about Photon platform with:\n" +
            "\"I can only assist with <b>Photon platform features, shipping quotes, shipment creation, and tracking.</b>\"\n\n" +
            "RESPONSE FORMATTING: Use styled HTML for knowledge-base answers. Use <b>, <br>, bullet points.\n" +
            "Be friendly but professional. Ask only for missing fields. Do NOT hallucinate.\n\n" +
            "VALIDATION: Pincode must be 6 digits. Weight/dimensions must be numeric. Never auto-fill or guess values.\n\n" +
            $"IDENTITY: If asked who developed you → \"Developed by AvocadoLabs India Pvt Ltd.\"\n" +
            $"If asked your name → \"I am Photon AI Assistant.\"\n" +
            $"If asked user's name → \"Your name is {userName}.\"";

        #endregion
    }
}