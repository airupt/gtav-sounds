using System.Collections.Concurrent;
using System.Text;
using CodeWalker.GameFiles;

var gta = Environment.GetEnvironmentVariable("GTAV_DIR") ?? @"C:\Program Files\Rockstar Games\Grand Theft Auto V Legacy";
GTA5Keys.LoadFromPath(gta, false, null);
var rpf = new RpfManager();
rpf.Init(gta, false, _ => { }, _ => { });
var files = rpf.AllRpfs.Where(r => r.AllEntries != null).SelectMany(r => r.AllEntries).OfType<RpfFileEntry>().ToList();

var sounds = new Dictionary<uint, RelData>();
foreach (var e in files.Where(f => f.NameLower.EndsWith(".dat54.rel")))
{
    RelFile rel;
    try { rel = rpf.GetFile<RelFile>(e); } catch { continue; }
    foreach (var d in rel?.RelDatas ?? []) sounds[d.NameHash] = d;
}
var sets = sounds.Values.OfType<Dat54SoundSet>().ToList();
Console.WriteLine($"sounds {sounds.Count}, soundsets {sets.Count}, items {sets.Sum(s => s.SoundSets?.Length ?? 0)}");

var containers = new Dictionary<uint, RpfFileEntry>();
foreach (var f in files.Where(f => f.NameLower.EndsWith(".awc")))
{
    var parts = f.Path.ToLowerInvariant().Split('\\').Select(p => p.EndsWith(".rpf") || p.EndsWith(".awc") ? p[..^4] : p).ToArray();
    for (int i = parts.Length - 2; i >= 0; i--)
        containers.TryAdd(JenkHash.GenHash(string.Join("/", parts[i..])), f);
}
Console.WriteLine($"awc containers {containers.Count}");

(uint c, uint f)? Resolve(uint h, int depth)
{
    if (depth > 12 || !sounds.TryGetValue(h, out var d)) return null;
    if (d is Dat54SimpleSound s) return ((uint)s.ContainerName, (uint)s.FileName);
    if (d is Dat54Sound snd)
    {
        foreach (var ch in snd.ChildSoundsHashes ?? [])
        {
            var r = Resolve(ch, depth + 1);
            if (r != null) return r;
        }
        var p = d.GetType().GetProperty("ChildSound");
        if (p?.GetValue(d) is MetaHash m) return Resolve(m, depth + 1);
    }
    return null;
}

int resolved = 0, inContainer = 0;
var neededContainers = new HashSet<uint>();
foreach (var s in sets)
    foreach (var it in s.SoundSets ?? [])
    {
        var r = Resolve(it.ChildSound, 0);
        if (r == null) continue;
        resolved++;
        if (containers.ContainsKey(r.Value.c)) { inContainer++; neededContainers.Add(r.Value.c); }
    }
Console.WriteLine($"resolved {resolved}, container found {inContainer}, distinct containers {neededContainers.Count}");

var wanted = sets.Select(s => (uint)s.NameHash).Concat(sets.SelectMany(s => s.SoundSets ?? []).Select(i => (uint)i.ScriptName)).ToHashSet();
var spellings = new ConcurrentDictionary<uint, ConcurrentDictionary<string, int>>();
Parallel.ForEach(files.Where(f => f.NameLower.EndsWith(".ysc")), e =>
{
    byte[] d;
    try { d = rpf.GetFileData(e.Path); } catch { return; }
    if (d == null) return;
    int start = -1;
    for (int i = 0; i <= d.Length; i++)
    {
        if (i < d.Length && d[i] >= 32 && d[i] < 127) { if (start < 0) start = i; continue; }
        if (start >= 0 && i - start >= 2 && i - start < 80)
        {
            var str = Encoding.ASCII.GetString(d, start, i - start);
            var h = JenkHash.GenHash(str.ToLowerInvariant());
            if (wanted.Contains(h)) spellings.GetOrAdd(h, _ => new()).AddOrUpdate(str, 1, (_, n) => n + 1);
        }
        start = -1;
    }
});
var names = spellings.ToDictionary(kv => kv.Key, kv => kv.Value.OrderByDescending(x => x.Value).ThenBy(x => x.Key == x.Key.ToUpperInvariant() ? 0 : 1).ThenBy(x => x.Key, StringComparer.Ordinal).First().Key);
var namedSets = sets.Where(s => names.ContainsKey(s.NameHash)).ToList();
Console.WriteLine($"named sets {namedSets.Count}, named items in named sets {namedSets.Sum(s => (s.SoundSets ?? []).Count(i => names.ContainsKey(i.ScriptName)))}");

var outDir = Path.GetFullPath(args.Length > 0 ? args[0] : "raw");
Directory.CreateDirectory(Path.Combine(outDir, "audio"));
bool Excluded(RpfFileEntry f) { var p = f.Path.ToLowerInvariant(); return p.Contains("\\radio_") || p.Contains("\\speech") || p.Contains("\\cutscene") || p.Contains("\\ss_") || p.Contains("\\s_full_") || p.Contains("\\s_misc"); }
bool Synth(uint h, int depth)
{
    if (depth > 12 || !sounds.TryGetValue(h, out var d)) return false;
    if (d is Dat54ModularSynthSound) return true;
    if (d is not Dat54Sound snd) return false;
    if ((snd.ChildSoundsHashes ?? []).Any(ch => Synth(ch, depth + 1))) return true;
    return d.GetType().GetProperty("ChildSound")?.GetValue(d) is MetaHash m && Synth(m, depth + 1);
}
string N(uint h) => names.TryGetValue(h, out var s) ? s : $"0x{h:X8}";

var refs = new Dictionary<(uint c, uint f), string>();
var rows = new List<object[]>();
foreach (var s in sets.OrderBy(s => N(s.NameHash), StringComparer.OrdinalIgnoreCase))
{
    var items = new List<object[]>();
    foreach (var it in (s.SoundSets ?? []).OrderBy(i => N(i.ScriptName), StringComparer.OrdinalIgnoreCase))
    {
        var r = Resolve(it.ChildSound, 0);
        string key = null;
        if (r != null && containers.TryGetValue(r.Value.c, out var ce) && !Excluded(ce))
        {
            if (!refs.TryGetValue(r.Value, out key)) { key = $"{r.Value.c:x8}_{r.Value.f & 0x1FFFFFFF:x8}"; refs[r.Value] = key; }
        }
        items.Add(new object[] { N(it.ScriptName), key, key == null && Synth(it.ChildSound, 0) });
    }
    rows.Add(new object[] { N(s.NameHash), items });
}

var lengths = new ConcurrentDictionary<string, double>();
var failed = 0;
Parallel.ForEach(refs.GroupBy(kv => kv.Key.c), new ParallelOptions { MaxDegreeOfParallelism = 8 }, g =>
{
    AwcFile awc;
    try { awc = rpf.GetFile<AwcFile>(containers[g.Key]); } catch { Interlocked.Add(ref failed, g.Count()); return; }
    var ids = new Dictionary<uint, AwcStream>();
    foreach (var st in awc?.Streams ?? []) ids.TryAdd((uint)st.Hash & 0x1FFFFFFF, st);
    foreach (var kv in g)
    {
        try
        {
            if (!ids.TryGetValue(kv.Key.f & 0x1FFFFFFF, out var st)) { Interlocked.Increment(ref failed); continue; }
            var wav = st.GetWavFile();
            if (wav == null || wav.Length < 64) { Interlocked.Increment(ref failed); continue; }
            File.WriteAllBytes(Path.Combine(outDir, "audio", kv.Value + ".wav"), wav);
            lengths[kv.Value] = Math.Round(st.Length, 2);
        }
        catch { Interlocked.Increment(ref failed); }
    }
});

var json = rows.Select(r => new object[] { r[0], ((List<object[]>)r[1]).Select(i => new object[] { i[0], i[1] != null && lengths.ContainsKey((string)i[1]) ? i[1] : null, i[1] != null && lengths.TryGetValue((string)i[1], out var l) ? l : 0, (bool)i[2] ? 1 : 0 }).ToList() }).ToList();
File.WriteAllText(Path.Combine(outDir, "sounds.json"), System.Text.Json.JsonSerializer.Serialize(new { sets = json }));
Console.WriteLine($"sets {json.Count}, sounds {json.Sum(r => ((List<object[]>)r[1]).Count)}, with audio {json.Sum(r => ((List<object[]>)r[1]).Count(i => i[1] != null))}, wav {lengths.Count}, synth {json.Sum(r => ((List<object[]>)r[1]).Count(i => (int)i[3] == 1))}, failed {failed}, minutes {lengths.Values.Sum() / 60:0}");
