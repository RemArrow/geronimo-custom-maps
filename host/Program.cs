// MapHost: serves the Custom Maps release from this PC so Myrne can be downloaded in one piece (3.5 GB) instead of
// the two GitHub parts. Downloads resume (HTTP Range), so a dropped connection picks up where it stopped.
//   dotnet run -c Release -- [--dir <release folder>] [--port 8080]
// Only the files listed in `files` below are served; nothing else in the folder is reachable.
using System.Net;
using System.Security.Cryptography;

string dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "build", "release"));
int port = 8080;
for (int i = 0; i + 1 < args.Length; i++)
{
    if (args[i] == "--dir") dir = Path.GetFullPath(args[++i]);
    else if (args[i] == "--port") port = int.Parse(args[++i]);
}

var files = new (string Name, string Title, string Text)[]
{
    ("Myrne-1.0.zip", "Myrne 1.0 (full map, one file)",
     "Myrne by SpectrumB, rebuilt for Geronimo. Extract into ...\\GERONIMO\\Geronimo\\Binaries\\Win64 (adds GML\\plugins\\CustomMaps\\Mods\\Myrne)."),
    ("CustomMaps-0.2.0.zip", "Custom Maps 0.2.0 (needed)",
     "Puts custom maps in the mission menu. Needs GML 2.4 or newer. Extract into ...\\GERONIMO\\Geronimo\\Binaries\\Win64."),
};

// SHA-256 per file, cached next to it as <name>.sha256 (hashing 3.5 GB takes a while; done once in the background).
var hashes = new Dictionary<string, string>();
foreach (var f in files)
{
    var path = Path.Combine(dir, f.Name);
    if (!File.Exists(path)) { Console.WriteLine($"missing: {path}"); continue; }
    var cache = path + ".sha256";
    if (File.Exists(cache) && File.GetLastWriteTimeUtc(cache) >= File.GetLastWriteTimeUtc(path))
        lock (hashes) hashes[f.Name] = File.ReadAllText(cache).Trim();
    else
        _ = Task.Run(() =>
        {
            using var s = File.OpenRead(path);
            var h = Convert.ToHexString(SHA256.HashData(s));
            File.WriteAllText(cache, h);
            lock (hashes) hashes[f.Name] = h;
            Console.WriteLine($"sha256 {f.Name} {h}");
        });
}

var builder = WebApplication.CreateBuilder();
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
var app = builder.Build();

app.MapGet("/", () =>
{
    var rows = string.Join("\n", files.Select(f =>
    {
        var path = Path.Combine(dir, f.Name);
        if (!File.Exists(path)) return "";
        var size = new FileInfo(path).Length;
        string hash; lock (hashes) hash = hashes.GetValueOrDefault(f.Name, "(still computing - refresh in a minute)");
        string sz = size >= 1L << 30 ? $"{size / (double)(1L << 30):0.00} GB" : $"{size / 1024.0:0} KB";
        return $"""
            <div class="card">
              <a class="dl" href="/files/{WebUtility.UrlEncode(f.Name)}">{WebUtility.HtmlEncode(f.Title)}</a>
              <div class="meta">{WebUtility.HtmlEncode(f.Name)} &middot; {sz}</div>
              <p>{WebUtility.HtmlEncode(f.Text)}</p>
              <div class="hash">SHA-256: {hash}</div>
            </div>
            """;
    }));
    return Results.Content($$"""
        <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <title>Myrne Download</title>
        <style>
          :root{--bg:#f4f5f7;--fg:#1c1e21;--card:#fff;--mute:#666;--acc:#2f6fd6;--line:#dde0e4}
          @media (prefers-color-scheme:dark){:root{--bg:#16181b;--fg:#e6e8eb;--card:#1f2226;--mute:#9aa0a6;--acc:#6ea2ff;--line:#30343a} }
          body{margin:0;background:var(--bg);color:var(--fg);font:16px/1.5 system-ui,sans-serif}
          main{max-width:720px;margin:0 auto;padding:32px 16px}
          h1{margin:0 0 4px}.sub{color:var(--mute);margin:0 0 24px}
          .card{background:var(--card);border:1px solid var(--line);border-radius:10px;padding:16px 18px;margin-bottom:16px}
          .dl{font-size:1.15em;font-weight:600;color:var(--acc);text-decoration:none}.dl:hover{text-decoration:underline}
          .meta,.hash{color:var(--mute);font-size:.85em}.hash{font-family:ui-monospace,monospace;word-break:break-all}
          ol{padding-left:20px}
        </style></head><body><main>
        <h1>Myrne for Geronimo</h1>
        <p class="sub">Myrne by SpectrumB, shared with permission. Snowy 660 m village for Free Roam and PvP.</p>
        {{rows}}
        <h2>Install</h2>
        <ol>
          <li>Close Geronimo. Have GML 2.4 or newer installed.</li>
          <li>Extract both zips into <code>...\GERONIMO\Geronimo\Binaries\Win64</code>.</li>
          <li>Start the game (the first launch takes longer while GML puts the map in place) and pick <b>Myrne</b> in the mission menu.</li>
        </ol>
        <p class="meta">Downloads resume if interrupted. Known issues: black sky, over-bright snow, no gunshot reverb.</p>
        </main></body></html>
        """, "text/html");
});

app.MapMethods("/files/{name}", ["GET", "HEAD"], (string name) =>
{
    if (!files.Any(f => f.Name == name)) return Results.NotFound();
    var path = Path.Combine(dir, name);
    if (!File.Exists(path)) return Results.NotFound();
    return Results.File(path, "application/zip", name, enableRangeProcessing: true);
});

Console.WriteLine($"serving {dir}");
Console.WriteLine($"open http://localhost:{port}/ (others on your network: http://<this PC's IP>:{port}/)");
app.Run();
