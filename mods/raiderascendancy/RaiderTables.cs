// Raider Ascendancy: the client's copies of the tables and the passive graph. Both halves compile this file: the client
// half keeps the stock files (stock/) and writes the Raider copies the first time it runs; the server half writes them
// again from those stock copies at every Gateway start, so a new version of the mod reaches the client at once.
//
// The client reads the passive graph and the ascendancy table while it starts, before LECE loads client mods, so the
// copies go where LECE serves files from the first read on: Client/Mods/raiderascendancy/files/ (lower-case paths).
// Passive Multiplier, whose client half reads Data/PassiveSkills.datc64 when it loads, then reads and multiplies the
// Raider's rows from there like any other ascendancy's.
using System.Buffers.Binary;
using System.Text;

namespace RaiderAscendancyShared;

public static class RaiderTables
{
    public const string PassiveSkills = "Data/PassiveSkills.datc64", Ascendancy = "Data/Ascendancy.datc64",
        Stats = "Data/Stats.datc64", Graph = "Metadata/PassiveSkillGraph.psg";

    /// <summary>The client's language folders under Data/ ("" for English).</summary>
    public static readonly string[] Languages = ["", "French/", "German/", "Japanese/", "Korean/", "Portuguese/", "Russian/",
        "Spanish/", "Thai/", "Traditional Chinese/", "Simplified Chinese/"];

    /// <summary>Every file the mod serves: the graph, and the two tables in each language.</summary>
    public static IEnumerable<string> Files()
    {
        yield return Graph;
        foreach (string language in Languages)
        {
            yield return Localised(PassiveSkills, language);
            yield return Localised(Ascendancy, language);
        }
    }

    public static string Localised(string path, string language) =>
        language.Length == 0 ? path : path.Replace("Data/", "Data/" + language, StringComparison.Ordinal);

    /// <summary>Where the client half keeps the stock copy of a file.</summary>
    public static string StockPath(string clientModDir, string path) =>
        Path.Combine([clientModDir, "stock", .. path.Split('/')]);

    /// <summary>Where LECE serves the mod's copy from at startup (its overlay paths are lower case).</summary>
    public static string OverlayPath(string clientModDir, string path) =>
        Path.Combine([clientModDir, "files", .. path.ToLowerInvariant().Split('/')]);

    /// <summary>The client mod's folder (Client/Mods/raiderascendancy) from the LocalExile folder.</summary>
    public static string ClientModDir(string localExileRoot) => Path.Combine(localExileRoot, "Client", "Mods", RaiderData.ModId);

    /// <summary>The Raider's copy of one stock file. <paramref name="stats"/> is the stock Data/Stats.datc64 (stat ids to
    /// rows). Throws <see cref="InvalidDataException"/> when the file is not 3.29's layout or misses a row.</summary>
    public static byte[] Patch(string path, byte[] stock, byte[] stats)
    {
        if (path == Graph) return PatchGraph(stock);
        if (path.EndsWith("/PassiveSkills.datc64", StringComparison.Ordinal)) return PatchPassiveSkills(stock, stats);
        if (path.EndsWith("/Ascendancy.datc64", StringComparison.Ordinal)) return PatchAscendancy(stock);
        throw new ArgumentException($"Not a file this mod changes: {path}", nameof(path));
    }

    /// <summary>Writes the copy of each file whose stock copy is kept in <paramref name="clientModDir"/>, when its bytes
    /// differ from what is there. Returns how many files were written and how many were kept; a file that fails is
    /// reported to <paramref name="warn"/> and its copy removed, so the client reads the stock file.</summary>
    public static (int Written, int Kept) WriteOverlays(string clientModDir, Action<string> warn)
    {
        string statsPath = StockPath(clientModDir, Stats);
        if (!File.Exists(statsPath)) return (0, 0);
        byte[] stats = File.ReadAllBytes(statsPath);
        int written = 0, kept = 0;
        foreach (string path in Files())
        {
            string stock = StockPath(clientModDir, path);
            if (!File.Exists(stock)) continue;
            try
            {
                if (WriteOverlay(clientModDir, path, Patch(path, File.ReadAllBytes(stock), stats))) written++;
                else kept++;
            }
            catch (InvalidDataException ex)
            {
                warn($"{path}: {ex.Message} The client shows the stock file.");
                string overlay = OverlayPath(clientModDir, path);
                if (File.Exists(overlay)) File.Delete(overlay);
            }
        }
        return (written, kept);
    }

    /// <summary>Writes one copy when its bytes differ; returns whether it wrote.</summary>
    public static bool WriteOverlay(string clientModDir, string path, byte[] bytes)
    {
        string overlay = OverlayPath(clientModDir, path);
        if (File.Exists(overlay) && File.ReadAllBytes(overlay).AsSpan().SequenceEqual(bytes)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(overlay)!);
        string temp = overlay + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, overlay, overwrite: true);
        return true;
    }

    /// <summary>Keeps a stock copy (when it differs from the one kept); returns whether it wrote.</summary>
    public static bool KeepStock(string clientModDir, string path, byte[] bytes)
    {
        string stock = StockPath(clientModDir, path);
        if (File.Exists(stock) && File.ReadAllBytes(stock).AsSpan().SequenceEqual(bytes)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(stock)!);
        File.WriteAllBytes(stock, bytes);
        return true;
    }

    // ---- PassiveSkills (PoE 3.29: 354-byte rows) ----

    const int PassiveRow = 354, StatsRow = 105;
    const int PId = 0, PIcon = 8, PStats = 16, PGraphId = 48, PName = 50, PIsNotable = 75, PFlavourText = 76,
        PAscendancy = 102, PReminderStrings = 119, PBuffs = 145, PGrantedEffects = 161, PNameHardmode = 236,
        PHasHardmode = 244, PStatsHardmode = 265, PBuffsHardmode = 285, PGrantedEffectsHardmode = 318;
    static readonly int[] ValueColumns = [32, 36, 40, 44, 141], HardmodeValueColumns = [245, 249, 253, 257, 261];

    /// <summary>The Raider's rows as <see cref="RaiderEdits"/> gives them to the server: 3.24 names, icons, notables and
    /// stats (with no Ruthless variant), no reminders, buffs, granted effects or Ruthless variant; the Warden's own nine rows belong to no ascendancy;
    /// the Ascendant's Raider option has its 3.24 name and stats.</summary>
    public static byte[] PatchPassiveSkills(byte[] stock, byte[] statsTable)
    {
        var dat = new DatWriter(stock, PassiveRow, "PassiveSkills");
        var stats = new DatWriter(statsTable, StatsRow, "Stats");
        var statRows = new Dictionary<string, long>(StringComparer.Ordinal);
        for (int r = 0; r < stats.Rows; r++) statRows.TryAdd(stats.String(r, 0), r);
        var rows = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int r = 0; r < dat.Rows; r++) rows.TryAdd(dat.String(r, PId), r);

        int Row(string id) => rows.TryGetValue(id, out int r) ? r : throw new InvalidDataException($"PassiveSkills has no row {id}.");
        long StatRow(string id) => statRows.TryGetValue(id, out long r) ? r : throw new InvalidDataException($"Stats has no stat {id}.");

        void SetStats(int r, RaiderData.Stat[] list)
        {
            if (list.Length > ValueColumns.Length) throw new InvalidDataException("A node has more than five stats.");
            dat.SetRowArray(r, PStats, [.. list.Select(s => StatRow(s.Id))]);
            for (int i = 0; i < ValueColumns.Length; i++) dat.SetI32(r, ValueColumns[i], i < list.Length ? list[i].Value : 0);
            // No Ruthless variant (3.24's Raider had none).
            dat.SetBool(r, PHasHardmode, false);
            dat.SetString(r, PNameHardmode, "");
            dat.SetRowArray(r, PStatsHardmode, []);
            foreach (int c in HardmodeValueColumns) dat.SetI32(r, c, 0);
            dat.SetRowArray(r, PBuffsHardmode, []);
            dat.SetNull(r, PGrantedEffectsHardmode);
        }

        foreach (var n in RaiderData.Nodes)
        {
            int r = Row(n.RowId);
            if (dat.U16(r, PGraphId) != n.GraphId) throw new InvalidDataException($"PassiveSkills row {n.RowId} is not graph node {n.GraphId}.");
            if (dat.IsNull(r, PAscendancy)) throw new InvalidDataException($"PassiveSkills row {n.RowId} belongs to no ascendancy.");
            dat.SetString(r, PName, n.Name);
            dat.SetString(r, PIcon, n.Icon);
            dat.SetBool(r, PIsNotable, n.Notable);
            dat.SetString(r, PFlavourText, "");
            dat.SetStringArray(r, PReminderStrings, []);
            dat.SetRowArray(r, PBuffs, []);
            dat.SetNull(r, PGrantedEffects);
            SetStats(r, n.Stats);
        }
        foreach (var (graphId, rowId) in RaiderData.WardenOnly)
        {
            int r = Row(rowId);
            if (dat.U16(r, PGraphId) != graphId) throw new InvalidDataException($"PassiveSkills row {rowId} is not graph node {graphId}.");
            dat.SetNull(r, PAscendancy);
            dat.SetNull(r, PGrantedEffects);
            dat.SetRowArray(r, PBuffs, []);
        }
        int ascendant = Row(RaiderData.AscendantRowId);
        dat.SetString(ascendant, PName, RaiderData.Name);
        SetStats(ascendant, RaiderData.AscendantStats);
        return dat.ToArray();
    }

    // ---- Ascendancy (PoE 3.29: 141-byte rows) ----

    const int AscendancyRow = 141, AId = 0, ACoordinateRect = 28, AColour = 36, AName = 44, AFlavourText = 52;

    public static byte[] PatchAscendancy(byte[] stock)
    {
        var dat = new DatWriter(stock, AscendancyRow, "Ascendancy");
        int row = -1;
        for (int r = 0; r < dat.Rows; r++) if (dat.String(r, AId) == RaiderData.AscendancyId) { row = r; break; }
        if (row < 0) throw new InvalidDataException($"Ascendancy has no row {RaiderData.AscendancyId}.");
        dat.SetString(row, AName, RaiderData.Name);
        dat.SetString(row, AFlavourText, RaiderData.FlavourText);
        dat.SetString(row, AColour, RaiderData.FlavourColour);
        dat.SetString(row, ACoordinateRect, RaiderData.FlavourRect);
        return dat.ToArray();
    }

    // ---- The passive graph (Metadata/PassiveSkillGraph.psg, version 3) ----

    sealed record GraphNode(uint Id, uint Orbit, uint OrbitIndex, List<uint> Out);
    sealed record GraphGroup(float X, float Y, uint Association, uint Background, byte JewelReference, List<GraphNode> Nodes);

    /// <summary>The ascendancy's group of the graph as 3.24 drew it: the Raider's 13 nodes in their 3.24 orbits and slots
    /// with their 3.24 lines, the Warden's nine nodes gone (and any line to them). Lines to nodes outside the group, such
    /// as the Ranger's start, stay.</summary>
    public static byte[] PatchGraph(byte[] stock)
    {
        var (kind, orbits, roots, groups) = ReadGraph(stock);
        var removed = RaiderData.WardenOnly.Select(w => (uint)w.GraphId).ToHashSet();
        var raider = RaiderData.Nodes.ToDictionary(n => (uint)n.GraphId);
        int found = -1;
        for (int g = 0; g < groups.Count; g++)
            if (groups[g].Nodes.Any(n => n.Id == RaiderData.StartNode)) { found = g; break; }
        if (found < 0) throw new InvalidDataException($"The passive graph has no node {RaiderData.StartNode}.");
        var group = groups[found];
        var inGroup = group.Nodes.Select(n => n.Id).ToHashSet();
        foreach (var id in raider.Keys)
            if (!inGroup.Contains(id)) throw new InvalidDataException($"The ascendancy's group of the passive graph has no node {id}.");

        var nodes = new List<GraphNode>();
        foreach (var node in group.Nodes)
        {
            if (removed.Contains(node.Id)) continue;
            if (!raider.TryGetValue(node.Id, out var n))
                throw new InvalidDataException($"The ascendancy's group of the passive graph has an unknown node {node.Id}.");
            // The 3.24 lines inside the group, then the node's own lines out of it.
            var lines = n.Out.Select(o => (uint)o).ToList();
            lines.AddRange(node.Out.Where(o => !inGroup.Contains(o) && !lines.Contains(o)));
            nodes.Add(new GraphNode(node.Id, (uint)n.Orbit, (uint)n.OrbitIndex, lines));
        }
        groups[found] = group with { Nodes = nodes };
        // Lines from elsewhere to a removed node.
        foreach (var g in groups)
            foreach (var node in g.Nodes)
                node.Out.RemoveAll(removed.Contains);
        return WriteGraph(kind, orbits, roots.Where(r => !removed.Contains(r)).ToList(), groups);
    }

    static (byte Kind, byte[] Orbits, List<uint> Roots, List<GraphGroup> Groups) ReadGraph(byte[] bytes)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes, writable: false));
            if (reader.ReadByte() != 3) throw new InvalidDataException("The passive graph is not version 3.");
            byte kind = reader.ReadByte();
            byte[] orbits = reader.ReadBytes(reader.ReadByte());
            var roots = new List<uint>();
            for (uint i = 0, count = Count(reader, 4); i < count; i++) roots.Add(reader.ReadUInt32());
            var groups = new List<GraphGroup>();
            for (uint i = 0, count = Count(reader, 21); i < count; i++)
            {
                float x = reader.ReadSingle(), y = reader.ReadSingle();
                uint association = reader.ReadUInt32(), background = reader.ReadUInt32();
                byte jewel = reader.ReadByte();
                var nodes = new List<GraphNode>();
                for (uint j = 0, nodeCount = Count(reader, 16); j < nodeCount; j++)
                {
                    uint id = reader.ReadUInt32(), orbit = reader.ReadUInt32(), index = reader.ReadUInt32();
                    var lines = new List<uint>();
                    for (uint k = 0, lineCount = Count(reader, 4); k < lineCount; k++) lines.Add(reader.ReadUInt32());
                    nodes.Add(new GraphNode(id, orbit, index, lines));
                }
                groups.Add(new GraphGroup(x, y, association, background, jewel, nodes));
            }
            if (reader.BaseStream.Position != bytes.Length) throw new InvalidDataException("The passive graph has trailing bytes.");
            return (kind, orbits, roots, groups);
        }
        catch (EndOfStreamException) { throw new InvalidDataException("The passive graph is truncated."); }
    }

    static uint Count(BinaryReader reader, int minimumBytes)
    {
        uint count = reader.ReadUInt32();
        if (count > (reader.BaseStream.Length - reader.BaseStream.Position) / minimumBytes)
            throw new InvalidDataException("A count in the passive graph exceeds the file.");
        return count;
    }

    static byte[] WriteGraph(byte kind, byte[] orbits, List<uint> roots, List<GraphGroup> groups)
    {
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write((byte)3);
        writer.Write(kind);
        writer.Write((byte)orbits.Length);
        writer.Write(orbits);
        writer.Write((uint)roots.Count);
        foreach (uint root in roots) writer.Write(root);
        writer.Write((uint)groups.Count);
        foreach (var group in groups)
        {
            writer.Write(group.X);
            writer.Write(group.Y);
            writer.Write(group.Association);
            writer.Write(group.Background);
            writer.Write(group.JewelReference);
            writer.Write((uint)group.Nodes.Count);
            foreach (var node in group.Nodes)
            {
                writer.Write(node.Id);
                writer.Write(node.Orbit);
                writer.Write(node.OrbitIndex);
                writer.Write((uint)node.Out.Count);
                foreach (uint line in node.Out) writer.Write(line);
            }
        }
        writer.Flush();
        return output.ToArray();
    }

    /// <summary>A .datc64 table being changed: the fixed rows are edited in place, new strings and arrays are appended to
    /// the variable data (which starts with 8 bytes of 0xBB; offsets count from there). A string is UTF-16LE ending in
    /// four zero bytes; an array is a count and an offset (8 bytes each); a row key is 16 bytes, all 0xFE for none.</summary>
    sealed class DatWriter
    {
        readonly byte[] fixedPart;
        readonly MemoryStream variable = new();
        readonly int rowLength;
        public int Rows { get; }

        public DatWriter(byte[] file, int rowLength, string name)
        {
            if (file.Length < 4) throw new InvalidDataException($"{name}: not a table.");
            int rows = BinaryPrimitives.ReadInt32LittleEndian(file);
            long boundary = 4 + (long)rows * rowLength;
            if (rows < 0 || file.Length < boundary + 8 || file.AsSpan((int)boundary, 8).IndexOfAnyExcept((byte)0xBB) >= 0)
                throw new InvalidDataException($"{name}: rows are not {rowLength} bytes in this client (a different game build?).");
            Rows = rows;
            this.rowLength = rowLength;
            fixedPart = file.AsSpan(0, (int)boundary).ToArray();
            variable.Write(file, (int)boundary, file.Length - (int)boundary);
        }

        int At(int row, int column) => 4 + row * rowLength + column;

        public ushort U16(int row, int column) => BinaryPrimitives.ReadUInt16LittleEndian(fixedPart.AsSpan(At(row, column)));
        public bool IsNull(int row, int column) =>
            BinaryPrimitives.ReadUInt64LittleEndian(fixedPart.AsSpan(At(row, column))) is 0xFEFEFEFEFEFEFEFEUL or ulong.MaxValue;

        public string String(int row, int column)
        {
            var data = variable.GetBuffer().AsSpan(0, (int)variable.Length);
            int start = (int)BinaryPrimitives.ReadUInt64LittleEndian(fixedPart.AsSpan(At(row, column))), end = start;
            while (end + 1 < data.Length && (data[end] != 0 || data[end + 1] != 0)) end += 2;
            return Encoding.Unicode.GetString(data[start..end]);
        }

        public void SetI32(int row, int column, int value) => BinaryPrimitives.WriteInt32LittleEndian(fixedPart.AsSpan(At(row, column)), value);
        public void SetBool(int row, int column, bool value) => fixedPart[At(row, column)] = value ? (byte)1 : (byte)0;
        public void SetNull(int row, int column) => fixedPart.AsSpan(At(row, column), 16).Fill(0xFE);

        long Append(ReadOnlySpan<byte> bytes)
        {
            long offset = variable.Length;
            variable.Write(bytes);
            return offset;
        }

        static byte[] StringBytes(string text) => [.. Encoding.Unicode.GetBytes(text), 0, 0, 0, 0];

        public void SetString(int row, int column, string text)
        {
            if (String(row, column) == text) return;
            BinaryPrimitives.WriteUInt64LittleEndian(fixedPart.AsSpan(At(row, column)), (ulong)Append(StringBytes(text)));
        }

        void SetArray(int row, int column, long count, long offset)
        {
            BinaryPrimitives.WriteInt64LittleEndian(fixedPart.AsSpan(At(row, column)), count);
            BinaryPrimitives.WriteInt64LittleEndian(fixedPart.AsSpan(At(row, column) + 8), offset);
        }

        /// <summary>An array of row keys (16 bytes each: the row, then zero).</summary>
        public void SetRowArray(int row, int column, long[] rows)
        {
            if (rows.Length == 0) { SetArray(row, column, 0, variable.Length); return; }
            var bytes = new byte[rows.Length * 16];
            for (int i = 0; i < rows.Length; i++) BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(i * 16), rows[i]);
            SetArray(row, column, rows.Length, Append(bytes));
        }

        /// <summary>An array of strings (8-byte offsets to each).</summary>
        public void SetStringArray(int row, int column, string[] texts)
        {
            if (texts.Length == 0) { SetArray(row, column, 0, variable.Length); return; }
            var offsets = new byte[texts.Length * 8];
            for (int i = 0; i < texts.Length; i++) BinaryPrimitives.WriteInt64LittleEndian(offsets.AsSpan(i * 8), Append(StringBytes(texts[i])));
            SetArray(row, column, texts.Length, Append(offsets));
        }

        public byte[] ToArray() => [.. fixedPart, .. variable.GetBuffer().AsSpan(0, (int)variable.Length)];
    }
}
