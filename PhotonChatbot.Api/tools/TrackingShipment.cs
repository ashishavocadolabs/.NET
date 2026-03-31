using PhotonChatbot.Api.Services;

namespace PhotonChatbot.Api.Tools
{
    public class TrackingShipment
    {
        private readonly ShippingService _shippingService;

        public TrackingShipment(ShippingService shippingService)
        {
            _shippingService = shippingService;
        }

        public async Task<Dictionary<string, object>> TrackingToolAsync(string trackingNumber)
        {
            return await _shippingService.GetTrackingAsync(trackingNumber);
        }
    }
}