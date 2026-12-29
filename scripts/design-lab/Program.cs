using System.Collections.Specialized;
using System.Drawing.Imaging;
using System.Globalization;
using System.Net;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;
using System.Text.Json;
using Moss.Core;
using Moss.Windows;

// The desktop renderer lends one mutable bitmap at a time. A single render
// queue keeps all graphics on one thread and bounds CPU during scrubbing.
// Keep a second loopback port for side-by-side builds without interrupting the active studio.
var host = args.Contains("--review") ? "127.0.0.1:53218" : "127.0.0.1:53217";
var address = $"http://{host}/";
using var server = new HttpListener();
server.Prefixes.Add(address);
server.Start();
using var art = new Artwork();
using var full = new PetRenderer();
using var small = new PetRenderer();
using var png = new MemoryStream();
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
var picker = new Canvas3D();
object Tones(Preferences options)
{
    var (fur, iris) = picker.BaseTones(options);
    return new { coatColor = $"#{fur:x6}", eyeColor = $"#{iris:x6}" };
}
var roster = JsonSerializer.SerializeToUtf8Bytes(new
{
    pets = Roster.Companions.Select(c => new {
        c.Id, c.Name, c.Kind, c.Trait, group = c.Group.ToString(), feline = Frame.IsFeline(c),
        natural = Tones(c.Select(new())), anime = Tones(c.Select(new() { Anime = true })),
        flies = Personality.For(c.Select(new())).Travel == TravelMode.Fly
    }),
    tints = Enum.GetValues<Coat>().Where(coat => coat != Coat.Natural)
        .ToDictionary(coat => coat.ToString(), coat => Tones(new() { Coat = coat })),
    poses = Enum.GetValues<Act>().ToDictionary(a => a.ToString(), a => Choreography.Duration(a)),
    outfits = Enum.GetNames<Outfit>(), threads = Enum.GetNames<ThreadColor>(), coats = Enum.GetNames<Coat>()
}, json);
Console.WriteLine($"Moss Design Lab   {address}   Ctrl+C to stop");
if (args.Contains("--open") && Environment.GetEnvironmentVariable("DOTNET_WATCH_ITERATION") is null or "1")
    Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });
while (true)
{
    var context = server.GetContext();
    var request = context.Request;
    using var response = context.Response;
    response.Headers["Cache-Control"] = "no-store";
    response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
    response.Headers["X-Content-Type-Options"] = "nosniff";
    response.Headers["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' blob:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'";
    try
    {
        if (request.HttpMethod != "GET" || request.UserHostName != host ||
            (request.Url?.AbsolutePath != "/" && request.Headers["Sec-Fetch-Site"] is "cross-site" or "same-site"))
        {
            response.StatusCode = 403;
            continue;
        }
        switch (request.Url?.AbsolutePath)
        {
            case "/": Send("text/html; charset=utf-8", File.ReadAllBytes("index.html")); break;
            case "/lab.js": Send("text/javascript; charset=utf-8", File.ReadAllBytes("lab.js")); break;
            case "/review.mjs": Send("text/javascript; charset=utf-8", File.ReadAllBytes("review.mjs")); break;
            case "/lab.css": Send("text/css; charset=utf-8", File.ReadAllBytes("lab.css")); break;
            case "/roster": Send("application/json", roster); break;
            case "/revision":
                art.Refresh();
                Send("application/json", JsonSerializer.SerializeToUtf8Bytes(new
                {
                    instance = Environment.ProcessId, art.Version, art.Error,
                    ui = new[] { "index.html", "lab.css", "lab.js", "review.mjs" }.Max(f => File.GetLastWriteTimeUtc(f).Ticks).ToString()
                }, json));
                break;
            case "/frame":
                var query = new Frame(request.QueryString, request.Headers["X-Moss-Paws"]);
                png.SetLength(0);
                query.Draw(query.Size <= 180 ? small : full, png);
                Send("image/png", png.GetBuffer().AsSpan(0, (int)png.Length));
                break;
            default: response.StatusCode = 404; break;
        }
    }
    catch (HttpListenerException) { /* A tab closed mid-frame. */ }
    catch (Exception e)
    {
        if (response.ContentLength64 > 0) continue; // The client disconnected while writing.
        response.StatusCode = e is ArgumentException ? 400 : 500;
        Console.Error.WriteLine(e.Message);
    }

    void Send(string type, ReadOnlySpan<byte> data)
    {
        response.ContentType = type;
        response.ContentLength64 = data.Length;
        response.OutputStream.Write(data);
    }
}

internal sealed class Frame(NameValueCollection query, string? paws)
{
    // Tiger and Lion share the cat rig but appear in the Wild group.
    public static bool IsFeline(Companion pet) => pet.Pet is Species.Cat or Species.BlackCat;

    float Number(string key, float fallback, float min, float max) =>
        float.TryParse(query[key], NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && float.IsFinite(n)
            ? Math.Clamp(n, min, max) : fallback;
    T Choice<T>(string key) where T : struct, Enum =>
        Enum.TryParse<T>(query[key], out var value) && Enum.IsDefined(value) ? value : default;
    bool On(string key) => query[key] == "true";
    string? Tint(string key) => query[key] is { Length: 7 } value && value[0] == '#' &&
        value.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0 ? value : null;
    public int Size => (int)Number("size", 440, 72, 1100);

    // Stateless, per-frame animation coordinates from the focused preview.
    // The caller never sends characters, event objects, or key names.
    WorkFrame Desk(float t)
    {
        if (paws is null) return PetScene.WorkDemo(t, false);
        if (paws.Length > 15 || paws.Split(',') is not [var l, var la, var r, var ra])
            throw new ArgumentException("Invalid paw pose");
        static int Number(string s, int max) =>
            int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n >= 0 && n <= max
                ? n : throw new ArgumentException("Invalid paw position");
        var taps = new WorkTaps();
        taps.Press(new(true, Number(l, WorkKey.Space)), -Number(la, 170) / 1000d);
        taps.Press(new(false, Number(r, WorkKey.Space)), -Number(ra, 170) / 1000d);
        return taps.Frame(0);
    }

    public void Draw(PetRenderer renderer, Stream output)
    {
        float t = Number("time", 0, 0, 60);
        var item = Choice<Activity>("toy");
        if (item is Activity.Butterfly or Activity.Bubble or Activity.Yarn or Activity.Football)
        {
            using var toy = ToyPreview.Render(item, Size, t, On("held"), On("popped"));
            toy.Save(output, ImageFormat.Png);
            return;
        }
        var pet = Roster.Companions.FirstOrDefault(c => c.Id == query["pet"]);
        if (pet.Name == null) throw new ArgumentException("Unknown pet");
        var options = pet.Select(new Preferences
        {
            Anime = On("anime"), Sculpted = On("sculpted"), Outline = query["outline"] != "false",
            Softness = (int)Number("softness", 55, 0, 100),
            Outfit = Choice<Outfit>("outfit"), Thread = Choice<ThreadColor>("thread"), Mittens = On("mittens"),
            Coat = Choice<Coat>("coat"), CoatColor = Tint("coatColor"), EarColor = Tint("earColor"),
            EyeColor = Tint("eyeColor"), EyeSize = Number("eyeSize", 100, 75, 125) / 100,
            EarSize = Number("earSize", 100, 75, 125) / 100
        });
        bool work = query["action"] == "Type";
        bool stand = query["action"] == "Stand";
        Act act = work ? Act.Sit : stand ? Act.Drag : Choice<Act>("action");
        float angle = Number("angle", 0, -360, 360) * MathF.PI / 180;
        var pose = Choreography.Preview(options, act, t, work ? 0 : angle);
        if (stand)
        {
            // Keep the paws on the held target through the middle of the loop.
            float lift = Math.Clamp(MathF.Min(t, 3 - t) / .84f, 0, 1);
            lift = lift * lift * (3 - 2 * lift);
            float aimY = IsFeline(pet) ? 18 - 14 * lift : 6 - 48 * lift;
            pose = pose with { AimY = Number("aimY", aimY, -52, 34), AimX = Number("reach", 0, -42, 42),
                Progress = 1, Speed = 0, Turn = 0, SupportPaw = 0 };
        }
        if (work) pose = pose with { Seated = 1 };
        if (On("music") && !work)
            pose = pose with { Listening = true, Beat = MathF.Pow(.5f + .5f * MathF.Cos(t * MathF.Tau * 1.8f), 4) };
        var frame = renderer.Render(options, pose, Size / 220f, workFrame: work ? Desk(t) : default);
        if (!options.Sculpted && !renderer.LiveFrame)
            throw new InvalidOperationException(LiveArt.Failure ?? "Illustrated art unavailable");
        frame.Save(output, ImageFormat.Png);
    }
}
