using System.Drawing.Imaging;
using System.Net;
using System.Text;
using System.Text.Json;
using Moss.Windows;

internal static class ContactClientChecks
{
    static readonly ContactDraft Draft = new("idea", " Snow ☃ ", " Hello\nworld! ", " ", " ");

    public static void Run()
    {
        CheckFields();
        Task.Run(CheckRequests).GetAwaiter().GetResult();
        Console.WriteLine("Contact validation, email drafts, image privacy and offline receipts passed");
    }

    static void CheckFields()
    {
        foreach (string kind in new[] { "bug", "idea", "question", "praise", "other" })
            Check(ContactClient.Validate(Draft with { Kind = kind, Email = " me+tag@my-site.example ",
                Name = new('a', 80), Subject = new('a', 120), Message = new string('a', 3998) + "🌱",
                Technical = new("2.7.1", 22000, "2d") }) == null, "Valid contact rejected");

        foreach (var bad in new[] {
            Draft with { Kind = "Bug" }, Draft with { Subject = " " }, Draft with { Subject = new('x', 121) },
            Draft with { Subject = "line\r\nBcc: someone@example.org" }, Draft with { Subject = "title\u2028" },
            Draft with { Message = "\n" }, Draft with { Message = new string('x', 3999) + "🌱" },
            Draft with { Message = "bad\0text" }, Draft with { Message = "\uDFFF" },
            Draft with { Name = new('x', 81) }, Draft with { Name = "\tname" },
            Draft with { Email = "test@localhost" }, Draft with { Email = "a..b@example.com" },
            Draft with { Email = "a@-example.com" }, Draft with { Email = "a@example.123" },
            Draft with { Email = "a@example.com\n" }, Draft with { Email = "one@example.org,two@example.org" },
            Draft with { Technical = new("02.7.1", 22000, "3d") },
            Draft with { Technical = new(new string('1', 32) + ".7.1", 22000, "3d") },
            Draft with { Technical = new("2.7.1", 1000, "3d") },
            Draft with { Technical = new("2.7.1", 22000, "other") }
        })
            Check(ContactClient.Validate(bad) != null && ContactClient.EmailUri(bad) == null, "Invalid draft accepted");

        var email = Draft with { Subject = "A&B? C", Message = "First\nsecond &bcc=extra@example.org" };
        string uri = ContactClient.EmailUri(email) ?? throw new Exception("Missing email draft");
        Check(uri.StartsWith("mailto:aryan.connectit@gmail.com?subject=") && uri.Contains("A%26B%3F%20C") &&
            uri.Contains("First%0D%0Asecond%20%26bcc%3D") && uri.Count(c => c == '&') == 1 &&
            !ContactClient.EmailText(email).Contains("Windows build"), "Invalid mailto escaping or privacy");
        var longDraft = email with { Message = new('x', 4000) };
        Check(ContactClient.EmailUri(longDraft) == null && ContactClient.EmailText(longDraft).EndsWith(longDraft.Message),
            "Long email was truncated");
    }

    static async Task CheckRequests()
    {
        var attempts = new List<byte[]>();
        Func<string, HttpResponseMessage> respond = _ => throw new HttpRequestException();
        var client = new ContactClient((route, bytes, _) =>
        {
            Check(route == "/v1/contact" && bytes.Length <= 1_440_000, "Unexpected contact request");
            attempts.Add(bytes);
            using var payload = JsonDocument.Parse(bytes);
            var id = payload.RootElement.GetProperty("id").GetString()!;
            Check(Guid.TryParseExact(id, "D", out var key) && key.Version == 4 && id == key.ToString("D"),
                "Wrong request ID");
            return Task.FromResult(respond(id));
        });
        Check(!(await new ContactClient(offline: true).SendAsync(Draft, default)).Saved &&
            !(await client.SendAsync(Draft with { Kind = "unknown" }, default)).Saved &&
            !(await client.SendAsync(Draft, new CancellationToken(true))).Saved && attempts.Count == 0,
            "Invalid, offline or cancelled message left the client");
        Check(!(await client.SendAsync(Draft, default)).Saved, "Network failure counted as saved");
        using var first = JsonDocument.Parse(attempts.Single());
        var item = first.RootElement;
        Check(item.EnumerateObject().Count() == 4 && item.GetProperty("kind").GetString() == "idea" &&
            item.GetProperty("subject").GetString() == "Snow ☃" && item.GetProperty("message").GetString() == "Hello\nworld!",
            "Unexpected or untrimmed fields in minimal message");
        foreach (int status in new[] { 202, 301, 400, 409, 413, 429, 503 })
        {
            respond = id => Receipt(id, status);
            Check(!(await client.SendAsync(Draft, default)).Saved, $"Status {status} counted as saved");
        }
        foreach (string body in new[] { "<html>", "null", "{}", "[]", "{\"id\":1,\"saved\":true}",
            "{\"id\":\"key\",\"saved\":false,\"duplicate\":false}", "{\"id\":\"key\",\"saved\":true}",
            "{\"id\":\"key\",\"saved\":true,\"duplicate\":1}",
            "{\"id\":\"key\",\"saved\":false,\"saved\":true,\"duplicate\":false}" })
        {
            respond = id => Json(body.Replace("key", id), 200);
            Check(!(await client.SendAsync(Draft, default)).Saved, "Malformed receipt counted as saved");
        }
        respond = _ => Receipt(Guid.NewGuid().ToString("D"), 201);
        Check(!(await client.SendAsync(Draft, default)).Saved, "Wrong receipt ID counted as saved");
        respond = id =>
        {
            var result = Receipt(id, 201);
            result.Content.Headers.ContentType = null;
            return result;
        };
        Check(!(await client.SendAsync(Draft, default)).Saved, "Missing JSON content type counted as saved");
        respond = id => Receipt(id, 200, duplicate: true);
        var replay = await client.SendAsync(Draft with { Subject = "Snow ☃" }, default);
        Check(replay.Saved && replay.Duplicate && replay.Id == item.GetProperty("id").GetString() &&
            attempts.All(bytes => bytes.SequenceEqual(attempts[0])), "Uncertain retry changed the request");
        respond = id => Receipt(id, 201);
        var next = await client.SendAsync(Draft, default);
        Check(next.Saved && !next.Duplicate && next.Id != replay.Id, "Fresh request reused a confirmed ID");

        var image = CheckImages();
        var withImage = Draft with { Name = " Chris ", Email = " me@example.org ",
            Screenshot = image, Technical = new("2.7.1", 22621, "3d") };
        respond = id => Receipt(id, 503);
        await client.SendAsync(Draft, default);
        using var old = JsonDocument.Parse(attempts[^1]);
        respond = id => Receipt(id, 201);
        var saved = await client.SendAsync(withImage, default);
        using var uploaded = JsonDocument.Parse(attempts[^1]);
        var bodyJson = uploaded.RootElement;
        var technical = bodyJson.GetProperty("technical");
        var screenshot = bodyJson.GetProperty("screenshot");
        Check(saved.Saved && saved.Id != old.RootElement.GetProperty("id").GetString() &&
            bodyJson.GetProperty("name").GetString() == "Chris" && bodyJson.GetProperty("email").GetString() == "me@example.org" &&
            technical.EnumerateObject().Count() == 3 && technical.GetProperty("version").GetString() == "2.7.1" &&
            technical.GetProperty("windowsBuild").GetInt32() == 22621 && technical.GetProperty("mode").GetString() == "3d" &&
            screenshot.EnumerateObject().Count() == 2 && screenshot.GetProperty("mime").GetString() == image.Mime &&
            screenshot.GetProperty("base64").GetBytesFromBase64().SequenceEqual(image.Data),
            "Changed draft, technical opt-in or sanitized attachment mismatch");
    }

    static ContactScreenshot CheckImages()
    {
        var dir = Directory.CreateTempSubdirectory("Moss-contact-");
        try
        {
            var png = Path.Combine(dir.FullName, "private-name.png");
            var jpg = Path.Combine(dir.FullName, "private-name.jpg");
            using (var source = new Bitmap(2048, 64))
            {
                source.SetPixel(0, 0, Color.Blue);
                source.Save(png, ImageFormat.Png);
                source.Save(jpg, ImageFormat.Jpeg);
            }
            // Insert a JPEG comment after SOI and append trailing data to the PNG.
            byte[] marker = "private metadata"u8.ToArray();
            byte[] original = File.ReadAllBytes(jpg);
            File.WriteAllBytes(jpg, [0xff, 0xd8, 0xff, 0xfe, 0, (byte)(marker.Length + 2), .. marker, .. original[2..]]);
            File.AppendAllBytes(png, marker);
            var screenshot = ContactScreenshot.FromFile(png);
            var photo = ContactScreenshot.FromFile(jpg);
            Check(screenshot.Mime == "image/png" && photo.Mime == "image/jpeg", "Unexpected image type");
            foreach (var image in new[] { screenshot, photo })
            {
                using var stream = new MemoryStream(image.Data);
                using var decoded = new Bitmap(stream);
                Check(image.Data.Length <= 1024 * 1024 && image.Data.AsSpan().IndexOf(marker) < 0 &&
                    decoded.Size == new Size(1920, 60), "Image metadata or sizing incorrect");
            }
            File.WriteAllBytes(png, original);
            RejectImage(png);
            File.WriteAllText(jpg, "not a JPEG");
            RejectImage(jpg);
            using (var wide = new Bitmap(8193, 1)) wide.Save(png, ImageFormat.Png);
            RejectImage(png);
            using (var noise = new Bitmap(1280, 720, PixelFormat.Format24bppRgb))
            {
                var bits = noise.LockBits(new(0, 0, 1280, 720), ImageLockMode.WriteOnly, noise.PixelFormat);
                var pixels = new byte[bits.Stride * 720];
                new Random(7381).NextBytes(pixels);
                System.Runtime.InteropServices.Marshal.Copy(pixels, 0, bits.Scan0, pixels.Length);
                noise.UnlockBits(bits);
                noise.Save(png, ImageFormat.Png);
            }
            var compact = ContactScreenshot.FromFile(png);
            Check(compact.Mime == "image/jpeg" && compact.Data.Length <= 1024 * 1024,
                "Large screenshot did not fit the upload budget");
            return screenshot;
        }
        finally { dir.Delete(true); }
    }

    static void RejectImage(string path)
    {
        try { ContactScreenshot.FromFile(path); }
        catch (InvalidDataException) { return; }
        throw new Exception("Unsupported, oversized or mismatched image accepted");
    }

    static HttpResponseMessage Receipt(string id, int status, bool duplicate = false) =>
        Json(JsonSerializer.Serialize(new { id, saved = true, duplicate }), status);

    static HttpResponseMessage Json(string body, int status) => new((HttpStatusCode)status)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    static void Check(bool valid, string issue)
    {
        if (!valid) throw new Exception(issue);
    }
}
