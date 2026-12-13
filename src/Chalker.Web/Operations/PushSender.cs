using System.Net;
using System.Text.Json;
using Chalker.Domain;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;

namespace Chalker.Web.Operations;

/// <summary>What a notification says and the page it opens, already in French: /sw.js holds no text.</summary>
internal sealed record Notification(string Title, string Body, string Url);

/// <summary>What became of a notification sent to one device.</summary>
internal enum PushOutcome
{
    Sent,

    /// <summary>The push service no longer knows the subscription: it is to be deleted.</summary>
    Gone,

    Failed,
}

/// <summary>Sends Web Push notifications, encrypted for one device and signed with the VAPID pair (ADR 0027).</summary>
internal sealed class PushSender(HttpClient http, ChalkerSettings settings, ILogger<PushSender> logger)
{
    public async Task<PushOutcome> Send(DeviceSubscription device, Notification notification, CancellationToken cancellation)
    {
        // Checked again here: this is where the server posts to an address a browser gave it.
        if (settings.Push is not { } keys || !DeviceSubscription.IsPushService(device.Endpoint))
        {
            return PushOutcome.Failed;
        }

        try
        {
            using var authentication = new VapidAuthentication(keys.PublicKey, keys.PrivateKey) { Subject = settings.PublicUrl.ToString() };
            var client = new PushServiceClient(http) { DefaultAuthentication = authentication, AutoRetryAfter = false };
            var subscription = new PushSubscription { Endpoint = device.Endpoint };
            subscription.SetKey(PushEncryptionKeyName.P256DH, device.P256dh);
            subscription.SetKey(PushEncryptionKeyName.Auth, device.Auth);
            var message = new PushMessage(JsonSerializer.Serialize(notification, JsonSerializerOptions.Web))
            {
                TimeToLive = 3600,
                Urgency = PushMessageUrgency.High,
            };
            await client.RequestPushMessageDeliveryAsync(subscription, message, cancellation);
            return PushOutcome.Sent;
        }
        catch (PushServiceClientException e) when (e.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
        {
            return PushOutcome.Gone;
        }
        catch (Exception e) when (!cancellation.IsCancellationRequested)
        {
            // Only the status or the kind of error: a message may repeat the endpoint, which is a secret of the device.
            logger.LogWarning("Notification not sent: {Reason}", e is PushServiceClientException refused ? (int)refused.StatusCode : e.GetType().Name);
            return PushOutcome.Failed;
        }
    }
}
