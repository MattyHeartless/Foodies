using System.Net;
using System.Text;
using System.Text.Json;
using Foodies.Api;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Foodies.Tests;
public class SmsGatewayTests {
    const string Accepted = "{\"result\":[{\"accepted\":true,\"to\":\"525500000001\",\"id\":\"ref-1\",\"parts\":1}]}";
    static IConfiguration Config() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
        ["Sms:Enabled"] = "true", ["Sms:Endpoint"] = "https://sms-fixture.invalid/sms", ["Sms:ApiKey"] = "fixture-only", ["Sms:From"] = "Foodies"
    }).Build();
    sealed class GatewayHandler(Func<HttpRequestMessage,Task<HttpResponseMessage>> handle) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => handle(request);
    }
    static HttpClient Reply(int status, string body) => new(new GatewayHandler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) })));

    [Fact] public async Task Sends_api_key_and_altiria_payload_without_plus_prefix() {
        using var client = new HttpClient(new GatewayHandler(async request => {
            Assert.Equal("fixture-only", Assert.Single(request.Headers.GetValues("X-Api-Key")));
            Assert.Null(request.Headers.Authorization);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("525500000001", body.RootElement.GetProperty("to")[0].GetString());
            Assert.Equal("Foodies", body.RootElement.GetProperty("from").GetString());
            Assert.Equal("hola", body.RootElement.GetProperty("message").GetString());
            Assert.Matches("^[0-9]{14}$", body.RootElement.GetProperty("expirationDate").GetString());
            return new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(Accepted) };
        }));
        Assert.Equal("ref-1", await new AltiriaSmsGateway(client, Config()).Send("+525500000001", "hola", default));
    }
    [Fact] public void Every_template_fits_one_gsm7_segment() {
        const string gsm = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;#!?()-";
        foreach (var text in new[] { SmsMessages.Verification("000123"), SmsMessages.Placed("0123456789"), SmsMessages.Ready("0123456789"), SmsMessages.Cancelled("0123456789") }) {
            Assert.InRange(text.Length, 1, SmsMessages.MaxLength);
            Assert.All(text, c => Assert.Contains(c, gsm));
        }
        Assert.Equal(SmsMessages.Placed("0123456789"), SmsMessages.ForOrder("OrderPlaced", "0123456789"));
        Assert.Equal(SmsMessages.Ready("0123456789"), SmsMessages.ForOrder("OrderReady", "0123456789"));
        Assert.Equal(SmsMessages.Cancelled("0123456789"), SmsMessages.ForOrder("OrderCancelled", "0123456789"));
        Assert.Throws<ApiError>(() => SmsMessages.ForOrder("unknown", "0123456789"));
    }
    [Fact] public async Task Rejects_long_text_before_contacting_provider() {
        var calls = 0;
        using var client = new HttpClient(new GatewayHandler(_ => { calls++; return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Accepted) { Content = new StringContent(Accepted) }); }));
        var gateway = new AltiriaSmsGateway(client, Config());
        await gateway.Send("+525500000001", new string('a',160), default);
        var error = await Assert.ThrowsAsync<ApiError>(() => gateway.Send("+525500000001", new string('a',161), default));
        Assert.Equal("sms_length", error.Code);
        Assert.Equal(1, calls);
    }
    [Theory]
    [InlineData(400,"{\"error\":{\"code\":102}}",false)]
    [InlineData(401,"{\"error\":{\"code\":112}}",false)]
    [InlineData(402,"{\"error\":{\"code\":111}}",false)]
    [InlineData(500,"{\"error\":{\"code\":101}}",true)]
    [InlineData(503,"not-json",true)]
    [InlineData(207,"{\"result\":[{\"accepted\":false,\"error\":{\"code\":102}}]}",false)]
    [InlineData(202,"not-json",false)]
    [InlineData(202,"{}",false)]
    [InlineData(202,"{\"result\":[]}",false)]
    public async Task Classifies_provider_failures(int status, string body, bool retryable) {
        using var client = Reply(status, body);
        var error = await Assert.ThrowsAsync<SmsException>(() => new AltiriaSmsGateway(client, Config()).Send("+525500000001", "hola", default));
        Assert.Equal(retryable, error.Retryable);
    }
}
