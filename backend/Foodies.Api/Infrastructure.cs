using System.Collections.Concurrent;
using System.Threading.Channels;
using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Foodies.Api;

public static class DbLocks {
    public static async Task<IDbContextTransaction> Begin(FoodiesDb db, string resource, CancellationToken ct) {
        var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try {
            var result = new Microsoft.Data.SqlClient.SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await db.Database.ExecuteSqlRawAsync("EXEC @result = sp_getapplock @Resource={0}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000", [resource, result], ct);
            if ((int)result.Value < 0) throw new ApiError(409, "busy", "La operación está ocupada. Intenta de nuevo.");
            return tx;
        } catch { await tx.DisposeAsync(); throw; }
    }
}
public record StoreEvent(string Type, Guid ResourceId);
public class EventHub {
    private readonly ConcurrentDictionary<Guid, (Guid StoreId, Channel<StoreEvent> Channel)> listeners = new();
    public (Guid Id, ChannelReader<StoreEvent> Reader) Subscribe(Guid storeId) {
        var id = Guid.NewGuid(); var channel = Channel.CreateBounded<StoreEvent>(new BoundedChannelOptions(64) { FullMode = BoundedChannelFullMode.DropOldest });
        listeners[id] = (storeId, channel); return (id, channel.Reader);
    }
    public void Remove(Guid id) { if (listeners.TryRemove(id, out var l)) l.Channel.Writer.TryComplete(); }
    public void Publish(Guid storeId, string type, Guid id) {
        foreach (var l in listeners.Values.Where(x => x.StoreId == storeId)) l.Channel.Writer.TryWrite(new(type, id));
    }
}
public interface ISmsGateway { bool Enabled { get; } Task<string?> Send(string phone, string text, CancellationToken ct); }
// Retryable is true only when the provider certainly did not take the message: Altiria has no idempotency key.
public class SmsException(string message, bool retryable = false, System.Net.HttpStatusCode? status = null, int? providerCode = null)
    : HttpRequestException(message, null, status) {
    public bool Retryable { get; } = retryable;
    public int? ProviderCode { get; } = providerCode;
}
public static class SmsMessages {
    // One Altiria credit: a single GSM-7 segment. Accents such as á, í, ó or ú are outside that alphabet.
    public const int MaxLength = 160;
    public static string Verification(string code) => $"Foodies: tu codigo de verificacion es {code}. Vence en 5 minutos. No lo compartas con nadie.";
    public static string Placed(string code) => $"Foodies: nuevo pedido #{code}. Abre la vista de cocina para aceptarlo o rechazarlo. El cliente espera tu respuesta.";
    public static string Ready(string code) => $"Foodies: tu pedido #{code} esta listo. Pasa a recogerlo y paga al recoger. Muestra tu codigo al llegar.";
    public static string Cancelled(string code) => $"Foodies: la tienda cancelo tu pedido #{code}. No pases a recogerlo ni pagues nada. Consulta el motivo en Mis pedidos.";
    public static string ForOrder(string template, string code) => template switch {
        "OrderPlaced" => Placed(code), "OrderReady" => Ready(code), "OrderCancelled" => Cancelled(code),
        _ => throw new ApiError(400, "sms_template", "Plantilla SMS desconocida.")
    };
}
public class AltiriaSmsGateway(HttpClient client, IConfiguration config) : ISmsGateway {
    public bool Enabled => config.GetValue<bool>("Sms:Enabled") && Uri.TryCreate(config["Sms:Endpoint"], UriKind.Absolute, out var u) && u.Scheme == "https" && !string.IsNullOrWhiteSpace(config["Sms:ApiKey"]) && config["Sms:From"] is { Length: > 0 and <= 11 };
    public async Task<string?> Send(string phone, string text, CancellationToken ct) {
        if (!Enabled) throw new ApiError(503, "sms_unconfigured", "El servicio SMS está pendiente de configuración.");
        if (string.IsNullOrEmpty(text) || text.Length > SmsMessages.MaxLength) throw new ApiError(400, "sms_length", "El SMS debe contener entre 1 y 160 caracteres.");
        using var request = new HttpRequestMessage(HttpMethod.Post, config["Sms:Endpoint"]);
        request.Headers.Add("X-Api-Key", config["Sms:ApiKey"]);
        // Altiria expects the country prefix without "+" and UTC dates.
        var expires = DateTime.UtcNow.AddMinutes(5).ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
        request.Content = JsonContent.Create(new { to = new[] { phone.TrimStart('+') }, from = config["Sms:From"], message = text, expirationDate = expires });
        HttpResponseMessage response;
        try { response = await client.SendAsync(request, ct); }
        catch (HttpRequestException ex) { throw new SmsException("SMS provider unreachable", ex.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError); }
        using (response) {
            // Never log provider response bodies: they may echo phone numbers or OTPs.
            try {
                using var body = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
                var root = body.RootElement;
                if (!response.IsSuccessStatusCode) throw Rejected(response, root);
                var result = root.GetProperty("result")[0];
                if (!result.GetProperty("accepted").GetBoolean()) throw Rejected(response, result);
                var reference = result.GetProperty("id").GetString();
                if (string.IsNullOrWhiteSpace(reference)) throw new SmsException("SMS provider returned no message ID");
                return reference[..Math.Min(200, reference.Length)];
            } catch (Exception ex) when (ex is System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException) {
                if (!response.IsSuccessStatusCode) throw new SmsException("SMS provider rejected message", Transient(response.StatusCode), response.StatusCode);
                throw new SmsException("SMS provider returned an unexpected response", false, response.StatusCode);
            }
        }
    }
    static bool Transient(System.Net.HttpStatusCode status) => (int)status is 429 or 500 or 503;
    static SmsException Rejected(HttpResponseMessage response, System.Text.Json.JsonElement element) {
        int? code = element.ValueKind == System.Text.Json.JsonValueKind.Object && element.TryGetProperty("error", out var error) && error.ValueKind == System.Text.Json.JsonValueKind.Object && error.TryGetProperty("code", out var value) && value.TryGetInt32(out var number) ? number : null;
        return new SmsException("SMS provider rejected message", Transient(response.StatusCode), response.StatusCode, code);
    }
}
public class SmsWorker(IServiceScopeFactory scopes, ILogger<SmsWorker> log) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10));
        while (await timer.WaitForNextTickAsync(stoppingToken)) {
            try {
                await using var scope = scopes.CreateAsyncScope(); var sms = scope.ServiceProvider.GetRequiredService<ISmsGateway>();
                if (!sms.Enabled) continue;
                var db = scope.ServiceProvider.GetRequiredService<FoodiesDb>();
                await using var tx = await DbLocks.Begin(db, "foodies:sms-outbox", stoppingToken);
                var now = DateTimeOffset.UtcNow;
                var job = await db.SmsDeliveries.Where(x => x.Status == "Pending" && x.AttemptCount < 3 && x.NextAttemptAt <= now).OrderBy(x => x.CreatedAt).FirstOrDefaultAsync(stoppingToken);
                if (job is null) { await tx.CommitAsync(stoppingToken); continue; }
                var order = await db.Orders.SingleAsync(x => x.Id == job.OrderId, stoppingToken);
                job.AttemptCount++;
                try {
                    job.ProviderReference = await sms.Send(job.PhoneE164, SmsMessages.ForOrder(job.TemplateType, order.PublicCode), stoppingToken);
                    // Provider acknowledged queueing; this is not a handset delivery receipt.
                    job.Status = "Submitted"; job.SentAt = now; job.LastError = null;
                } catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ApiError) {
                    var failure = ex as SmsException;
                    job.LastError = failure is null ? "Gateway unavailable or timeout" : $"Gateway HTTP {(int?)failure.StatusCode} code {failure.ProviderCode}";
                    // A timeout may mean the message left: resending could charge it twice.
                    job.Status = failure?.Retryable == true && job.AttemptCount < 3 ? "Pending" : "Failed";
                    job.NextAttemptAt = now.AddSeconds(30 * job.AttemptCount);
                    log.LogWarning("SMS delivery {DeliveryId} attempt {Attempt} unsuccessful: {Reason}", job.Id, job.AttemptCount, job.LastError);
                }
                await db.SaveChangesAsync(stoppingToken); await tx.CommitAsync(stoppingToken);
            } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { log.LogWarning("SMS outbox unavailable ({ErrorType})", ex.GetType().Name); }
        }
    }
}
