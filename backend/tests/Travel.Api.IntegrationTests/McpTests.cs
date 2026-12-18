using Xunit;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;
using Travel.Api.Authentication;
using ModelContextProtocol.Client;
public partial class ApiTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task McpAsync(bool confidential)
    {
        using var admin = await Login();
        var (c, account) = await Member(admin);
        using var session = c;
        Assert.Equal(401, (int)(await c.GetAsync("/mcp")).StatusCode);
        var callback = confidential ? "https://agent.meta.ai/api/hatch/oauth/callback" : "http://localhost:9888/callback";
        var clientId = confidential ? "test-muse" : "test-client";
        var secret = confidential ? WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)) : null;
        await Remote.RegisterAsync(factory.Services, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { { "Callback", callback }, { "ClientId", clientId } }).Build(), secret);
        var verifier = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
        var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(verifier)));
        var fields = new Dictionary<string, string> { { "client_id", clientId }, { "redirect_uri", callback }, { "resource", "https://localhost:7443/mcp" }, { "response_type", "code" }, { "scope", confidential ? "places.read places.write itinerary.write itinerary.vote itinerary.manage" : "places.read places.write" }, { "code_challenge", challenge }, { "code_challenge_method", "S256" } };
        const string state = "muse+test/state=1&next=%23";
        fields["state"] = state;
        var metadata = await c.GetFromJsonAsync<JsonElement>("/.well-known/oauth-protected-resource/mcp");
        var discovery = await c.GetFromJsonAsync<JsonElement>("/.well-known/oauth-authorization-server");
        var issuer = discovery.GetProperty("issuer").GetString();
        Assert.Equal(issuer, metadata.GetProperty("authorization_servers")[0].GetString());
        var consentPage = await c.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", fields!));
        var html = await consentPage.EnsureSuccessStatusCode().Content.ReadAsStringAsync();
        Assert.Equal($"default-src 'none'; frame-ancestors 'none'; form-action 'self' {callback}",
            consentPage.Headers.GetValues("Content-Security-Policy").Single());
        var invalid = new Dictionary<string, string>(fields) { ["redirect_uri"] = "https://wrong.example/callback" };
        var rejected = await c.GetAsync(QueryHelpers.AddQueryString("/connect/authorize", invalid!));
        Assert.Equal(400, (int)rejected.StatusCode);
        Assert.Contains("允許", html);
        fields["decision"] = "yes";
        var consent = await c.PostAsync("/connect/authorize", new FormUrlEncodedContent(fields));
        Assert.Equal(confidential ? 200 : 302, (int)consent.StatusCode);
        Uri destination;
        if (confidential)
        {
            var page = await consent.Content.ReadAsStringAsync();
            Assert.Contains("http-equiv=refresh", page);
            Assert.Null(consent.Headers.Location);
            Assert.True(consent.Headers.CacheControl?.NoStore);
            destination = new Uri(System.Net.WebUtility.HtmlDecode(Regex.Match(page, "href='([^']+)'").Groups[1].Value));
            Assert.Equal(callback, destination.GetLeftPart(UriPartial.Path));
        }
        else destination = consent.Headers.Location!;
        var query = QueryHelpers.ParseQuery(destination.Query);
        Assert.Equal(issuer, query["iss"].ToString());
        Assert.Equal(state, query["state"].ToString());
        var code = query["code"].ToString();
        using var client = Client();
        var exchange = new Dictionary<string, string> { { "client_id", clientId }, { "code", code }, { "redirect_uri", callback }, { "grant_type", "authorization_code" }, { "code_verifier", verifier } };
        if (secret != null)
        {
            var missing = await client.PostAsync("/connect/token", new FormUrlEncodedContent(exchange));
            Assert.False(missing.IsSuccessStatusCode);
            exchange["client_secret"] = secret;
        }
        var token = await client.PostAsync("/connect/token", new FormUrlEncodedContent(exchange));
        token.EnsureSuccessStatusCode();
        var access = (await token.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString();
        client.DefaultRequestHeaders.Authorization = new("Bearer", access);
        await using var mcp = await McpClient.CreateAsync(new HttpClientTransport(new() { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp }, client));
        Assert.Equal(22, (await mcp.ListToolsAsync()).Count);
        var key = Guid.NewGuid().ToString();
        async Task<JsonElement> Call(string name, Dictionary<string, object?> args)
        {
            var result = await mcp.CallToolAsync(name, args);
            Assert.NotNull(result.StructuredContent);
            return result.StructuredContent.Value;
        }
        var args = new Dictionary<string, object?> { { "request_id", key }, { "name", "大阪" }, { "category", "景點" } };
        var first = await Call("create_place", args);
        var p = first.GetProperty("places")[0];
        var id = p.GetProperty("id").GetString();
        Assert.Equal(id, (await Call("create_place", args)).GetProperty("places")[0].GetProperty("id").GetString());
        args["name"] = "不同";
        Assert.Equal(409, (await Call("create_place", args)).GetProperty("code").GetInt32());
        var edit = new Dictionary<string, object?> { { "place_id", id }, { "expected_version", p.GetProperty("version").GetString() }, { "changes", new { name = "大阪公園" } } };
        Assert.Equal(200, (await Call("update_place", edit)).GetProperty("code").GetInt32());
        Assert.Equal(412, (await Call("update_place", edit)).GetProperty("code").GetInt32());
        Assert.Equal("大阪公園", (await Body(await c.GetAsync("places/" + id))).Data.Name);
        Assert.Equal(200, (await Call("list_places", new())).GetProperty("code").GetInt32());
        var day = new DateOnly(2800, 1, 1).AddDays(Random.Shared.Next(80000)).ToString("yyyy-MM-dd");
        var add = new Dictionary<string, object?> {
            ["date"] = day, ["place_id"] = id, ["start_time"] = "09:00", ["end_time"] = "10:00",
            ["note"] = "搭車", ["request_id"] = Guid.NewGuid().ToString()
        };
        var scheduled = await Call("add_itinerary_item", add);
        Assert.Equal(confidential ? 200 : 403, scheduled.GetProperty("code").GetInt32());
        if (confidential)
        {
            JsonElement Day(JsonElement r) => r.GetProperty("days")[0];
            var replay = await Call("add_itinerary_item", add);
            Assert.Equal(1, Day(replay).GetProperty("items").GetArrayLength());
            add["start_time"] = "08:00";
            Assert.Equal(409, (await Call("add_itinerary_item", add)).GetProperty("code").GetInt32());
            add["request_id"] = Guid.NewGuid().ToString();
            add["expected_version"] = Day(scheduled).GetProperty("version").GetString();
            add["end_time"] = "08:30";
            var second = await Call("add_itinerary_item", add);
            var change = new Dictionary<string, object?> {
                ["date"] = day, ["number"] = 1, ["expected_version"] = Day(second).GetProperty("version").GetString(),
                ["start_time"] = "11:00", ["end_time"] = "10:30", ["note"] = "改搭地鐵"
            };
            Assert.Equal(400, (await Call("update_itinerary_item", change)).GetProperty("code").GetInt32());
            change["end_time"] = "11:30";
            Assert.Equal(200, (await Call("update_itinerary_item", change)).GetProperty("code").GetInt32());
            Assert.Equal(412, (await Call("update_itinerary_item", change)).GetProperty("code").GetInt32());
            var read = Day(await Call("list_itinerary", new() { ["date"] = day }));
            Assert.Equal("11:00", read.GetProperty("items")[1].GetProperty("startTime").GetString());
            var comparison = await Call("compare_day_routes", new() { ["date"] = day, ["first"] = "me", ["second"] = "preview" });
            Assert.Equal(1, comparison.GetProperty("data").GetProperty("first").GetProperty("estimate").GetProperty("legs").GetArrayLength());
            var options = await Call("list_slot_options", new() { ["date"] = day });
            var slot = options.GetProperty("data")[0];
            var voteArgs = new Dictionary<string, object?> { ["date"] = day, ["slot_id"] = slot.GetProperty("slotId").GetString(),
                ["candidate_id"] = slot.GetProperty("options")[0].GetProperty("candidateId").GetString(),
                ["expected_version"] = slot.GetProperty("voteVersion").GetString() };
            Assert.Equal(200, (await Call("set_slot_vote", voteArgs)).GetProperty("code").GetInt32());
            Assert.Equal(403, (await Call("finalize_slot", voteArgs)).GetProperty("code").GetInt32());
            var hotelPlace = await Call("create_place", new() { ["name"] = "宿泊", ["category"] = "住宿",
                ["fields"] = new { latitude=34.68, longitude=135.48 }, ["request_id"] = Guid.NewGuid().ToString() });
            var hotelId = hotelPlace.GetProperty("places")[0].GetProperty("id").GetString();
            var hotelArgs = new Dictionary<string, object?> { ["date"] = day, ["place_id"] = hotelId,
                ["expected_version"] = Day(await Call("list_itinerary", new() { ["date"] = day })).GetProperty("version").GetString() };
            Assert.Equal(400, (await Call("set_day_hotel", new(hotelArgs) { ["place_id"] = id })).GetProperty("code").GetInt32());
            var hotel = await Call("set_day_hotel", hotelArgs);
            Assert.Equal(200, hotel.GetProperty("code").GetInt32());
            Assert.Equal(hotelId, Day(hotel).GetProperty("hotelId").GetString());
            Assert.Equal(412, (await Call("set_day_hotel", hotelArgs)).GetProperty("code").GetInt32());
            foreach (var keyName in new[] { "preview", "final", "me" })
            {
                var route = (await Call("get_day_route", new() { ["date"] = day, ["route"] = keyName })).GetProperty("data");
                var stops = route.GetProperty("stops");
                Assert.Equal(4, stops.GetArrayLength());
                Assert.Equal("宿泊", stops[0].GetProperty("name").GetString());
                Assert.Equal("宿泊", stops[3].GetProperty("name").GetString());
                Assert.Equal(3, route.GetProperty("estimate").GetProperty("legs").GetArrayLength());
            }
            hotelArgs["place_id"] = null;
            hotelArgs["expected_version"] = Day(hotel).GetProperty("version").GetString();
            Assert.Equal(200, (await Call("set_day_hotel", hotelArgs)).GetProperty("code").GetInt32());
            var webDays = await c.GetFromJsonAsync<JsonElement>("itinerary");
            var entries = webDays.GetProperty("days").EnumerateArray().Single(d => d.GetProperty("localDate").GetString() == day).GetProperty("items");
            Assert.Equal("改搭地鐵", entries[1].GetProperty("note").GetString());
            Assert.Equal("搭車", entries[0].GetProperty("note").GetString());
            Assert.Equal(p.GetProperty("data").GetProperty("description").GetRawText(), entries[1].GetProperty("place").GetProperty("data").GetProperty("description").GetRawText());
        }
        var place = await Body(await c.GetAsync("places/" + id));
        var upload = new Dictionary<string, object?> {
            ["place_id"] = id, ["expected_version"] = place.Version, ["request_id"] = Guid.NewGuid().ToString(),
            ["commons_url"] = "https://example.org/wikipedia/commons/photo.jpg"
        };
        Assert.Equal(400, (await Call("upload_place_image", upload)).GetProperty("code").GetInt32());
        upload.Remove("commons_url");
        upload["image_base64"] = "aGVsbG8=";
        Assert.Equal(415, (await Call("upload_place_image", upload)).GetProperty("code").GetInt32());
        using var bitmap = new SkiaSharp.SKBitmap(24, 24);
        using var png = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 90);
        upload["image_base64"] = "data:image/png;base64," + Convert.ToBase64String(png.ToArray());
        upload["alt_text"] = "入口";
        var uploaded = await Call("upload_place_image", upload);
        Assert.Equal(200, uploaded.GetProperty("code").GetInt32());
        var photo = uploaded.GetProperty("places")[0];
        var firstPhoto = photo.GetProperty("images")[0];
        Assert.True(firstPhoto.GetProperty("isCover").GetBoolean());
        Assert.Equal("入口", firstPhoto.GetProperty("altText").GetString());
        Assert.Equal(1, (await Call("upload_place_image", upload)).GetProperty("places")[0].GetProperty("images").GetArrayLength());
        upload["make_cover"] = true;
        Assert.Equal(409, (await Call("upload_place_image", upload)).GetProperty("code").GetInt32());
        upload["request_id"] = Guid.NewGuid().ToString();
        Assert.Equal(412, (await Call("upload_place_image", upload)).GetProperty("code").GetInt32());
        upload["expected_version"] = photo.GetProperty("version").GetString();
        var result2 = await Call("upload_place_image", upload);
        Assert.True(result2.GetProperty("code").GetInt32() == 200, result2.ToString());
        var more = result2.GetProperty("places")[0];
        Assert.True(more.GetProperty("images").GetArrayLength() == 2, more.ToString());
        Assert.True(more.GetProperty("images")[1].GetProperty("isCover").GetBoolean());
        var imageId = firstPhoto.GetProperty("id").GetString();
        var cover = await Call("set_place_cover", new() {
            ["place_id"] = id, ["expected_version"] = more.GetProperty("version").GetString(), ["image_id"] = imageId
        });
        Assert.Equal(200, cover.GetProperty("code").GetInt32());
        Assert.Equal(imageId, (await Body(await c.GetAsync("places/" + id))).Images.Single(i => i.IsCover).Id.ToString());
        Assert.Equal("image/webp", (await c.GetAsync($"places/{id}/images/{imageId}")).Content.Headers.ContentType?.MediaType);
        var logs = await admin.GetFromJsonAsync<JsonElement>("admin/audit-logs");
        if (confidential) Assert.Contains(logs.EnumerateArray(), l => l.GetProperty("source").GetString() == "MCP" && l.GetProperty("action").GetString() == "save-day");
        Assert.Contains(logs.EnumerateArray(), l => l.GetProperty("source").GetString() == "MCP" && l.GetProperty("actorId").GetGuid() == account && l.GetProperty("entityId").GetString() == id);
        var web = await Body(await c.GetAsync("places/" + id)); Match(c, web);
        await Body(await c.PatchAsJsonAsync("places/" + id, new { name = "更新後" }));
        var viewed = await Call("get_place", new() { { "place_id", id } });
        Assert.Equal("更新後", viewed.GetProperty("places")[0].GetProperty("data").GetProperty("name").GetString());
        (await admin.PatchAsJsonAsync("admin/users/" + account, new { isActive = false })).EnsureSuccessStatusCode();
        Assert.Equal(401, (int)(await client.PostAsJsonAsync("/mcp", new { })).StatusCode);
    }
}
