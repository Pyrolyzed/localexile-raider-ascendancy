// Raider Ascendancy: the Ranger's Raider ascendancy as Path of Exile 3.24 had it, in place of the Warden.
//
// The server reads the passive tree and the ascendancies from the client tables before any mod loads, so the Raider's
// rows reach it as client table edits: client-tables/raider.json (written by tools/RaiderEdits from RaiderData.cs), which
// the Gateway applies to a copy of data/client.db at start (ModClientTables, from the core patch in core-patch/, as are
// the Raider's stats the server did not know: attack damage per Frenzy Charge, the Raider's evasion during Onslaught,
// Onslaught on full Frenzy Charges, and the Phasing ailment avoidance and Exposure). This script checks that the Gateway
// read the Raider, and writes the client's copies of the tree's files from the stock copies the client half keeps
// (RaiderTables), so a new version of the mod reaches the client at its next start.
using GameServer.Core;
using RaiderAscendancyShared;

public sealed class RaiderAscendancyMod : IMod
{
    public void Load(IModContext mod)
    {
        CheckEdits(mod);
        CheckServer(mod);
        WriteClientFiles(mod);
    }

    /// <summary>The installed edit file is the one this version of the mod writes.</summary>
    static void CheckEdits(IModContext mod)
    {
        string path = Path.Combine(mod.Folder, "client-tables", RaiderEdits.FileName);
        if (!File.Exists(path))
            mod.Log($"Raider Ascendancy: {path} is missing; reinstall the mod. The server keeps the Warden.");
        else if (!System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path)), System.Text.Json.Nodes.JsonNode.Parse(RaiderEdits.Json())))
            mod.Log($"Raider Ascendancy: {path} is not the one this version writes; rebuild and reinstall the mod.");
    }

    /// <summary>The Gateway read the Raider: the ascendancy's name, a notable and the start node's links.</summary>
    static void CheckServer(IModContext mod)
    {
        string? name = ClientTables.Has("Ascendancy") ? ClientTables.Table("Ascendancy").First("Id", RaiderData.AscendancyId)?.Text("Name") : null;
        var notable = RaiderData.Nodes.First(n => n.Notable);
        string? notableName = ClientTables.Has("PassiveSkills") ? ClientTables.Table("PassiveSkills").First("Id", notable.RowId)?.Text("Name") : null;
        if (name != RaiderData.Name || notableName != notable.Name)
        {
            mod.Log($"Raider Ascendancy: the server read the {name ?? "?"} ascendancy ({notable.RowId}: {notableName ?? "?"}), not the Raider. " +
                "Install the core patch (core-patch\\install-core-patches.ps1, LocalExile closed) and restart LocalExile; the Gateway log's " +
                "'[mods] client tables' line says what it applied.");
            return;
        }
        var links = PassiveGraphs.Links("normal");
        bool linked = links.TryGetValue(RaiderData.StartNode, out var start) && start.Contains(RaiderEdits.ClassStart);
        bool gone = RaiderData.WardenOnly.All(w => !links.ContainsKey(w.GraphId));
        mod.Log(linked && gone
            ? $"Raider Ascendancy: the Raider is the Ranger's ascendancy ({RaiderData.Nodes.Length} nodes)."
            : $"Raider Ascendancy: the Raider's rows are read but the passive graph is not the Raider's (start linked: {linked}, Warden nodes gone: {gone}).");
    }

    /// <summary>The client's copies of the tree's files, from the stock copies the client half keeps. Without them (the
    /// client half has not run yet) the client half writes the copies, for the start after.</summary>
    static void WriteClientFiles(IModContext mod)
    {
        try
        {
            string clientMod = RaiderTables.ClientModDir(Path.GetFullPath(Path.Combine(mod.Folder, "..", "..", "..")));
            if (!Directory.Exists(clientMod)) return;
            var (written, kept) = RaiderTables.WriteOverlays(clientMod, warning => mod.Log("Raider Ascendancy: " + warning));
            if (written + kept == 0)
                mod.Log("Raider Ascendancy: the client half has not run yet; the passive tree shows the Raider from the second game start.");
            else if (written > 0)
                mod.Log($"Raider Ascendancy: wrote the client's Raider tree ({written} of {written + kept} files).");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            mod.Log($"Raider Ascendancy: could not write the client's Raider tree ({ex.Message}).");
        }
    }
}
