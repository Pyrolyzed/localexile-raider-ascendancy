// Raider Ascendancy: the server's half of the tables, as client table edits (the Gateway's ModClientTables, from the core
// patch): client-tables/raider.json, written from RaiderData by tools/RaiderEdits and checked by the server half.
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RaiderAscendancyShared;

public static class RaiderEdits
{
    public const string FileName = "raider.json";

    /// <summary>The Ranger's class start, which links to the ascendancy's start node (outside the ascendancy's group).</summary>
    public const ushort ClassStart = 50459;

    static JsonObject Ref(string table, string column, JsonNode value) =>
        new() { ["row"] = table, ["where"] = new JsonObject { [column] = value } };

    static JsonArray StatRefs(IEnumerable<RaiderData.Stat> stats) =>
        new([.. stats.Select(s => (JsonNode)Ref("Stats", "Id", s.Id))]);

    static JsonObject Edit(string table, JsonObject where, JsonObject? set = null, int? expect = 1)
    {
        var edit = new JsonObject { ["table"] = table, ["where"] = where };
        if (set is null) edit["delete"] = true; else edit["set"] = set;
        if (expect is int n) edit["expect"] = n;
        return edit;
    }

    /// <summary>The stat columns of a PassiveSkills row: the stats, their five values, and no Ruthless variant.</summary>
    static void SetStats(JsonObject set, RaiderData.Stat[] stats)
    {
        set["Stats"] = StatRefs(stats);
        string[] values = ["Stat1Value", "Stat2Value", "Stat3Value", "Stat4Value", "Stat5Value"];
        for (int i = 0; i < values.Length; i++) set[values[i]] = i < stats.Length ? stats[i].Value : 0;
        set["HasHardmodeAlternate"] = false;
        set["NameHardmode"] = "";
        set["StatsHardmode"] = new JsonArray();
        foreach (string v in values) set[v.Replace("Value", "ValueHardmode")] = 0;
        set["BuffsHardmode"] = new JsonArray();
        set["GrantedEffectsPerLevelHardmode"] = null;
    }

    public static string Json()
    {
        var edits = new JsonArray();
        // The ascendancy itself.
        edits.Add(Edit("Ascendancy", new() { ["Id"] = RaiderData.AscendancyId }, new()
        {
            ["Name"] = RaiderData.Name, ["FlavourText"] = RaiderData.FlavourText,
            ["RGBFlavourTextColour"] = RaiderData.FlavourColour, ["CoordinateRect"] = RaiderData.FlavourRect,
        }));
        // Its nodes, as 3.24 had them.
        foreach (var n in RaiderData.Nodes)
        {
            var set = new JsonObject
            {
                ["Name"] = n.Name, ["Icon_DDSFile"] = n.Icon, ["IsNotable"] = n.Notable, ["FlavourText"] = "",
                ["ReminderStrings"] = new JsonArray(), ["PassiveSkillBuffs"] = new JsonArray(), ["GrantedEffectsPerLevel"] = null,
            };
            SetStats(set, n.Stats);
            edits.Add(Edit("PassiveSkills", new() { ["Id"] = n.RowId, ["PassiveSkillGraphId"] = n.GraphId }, set));
        }
        // The Warden's own nodes: no longer the ascendancy's.
        foreach (var (graphId, rowId) in RaiderData.WardenOnly)
            edits.Add(Edit("PassiveSkills", new() { ["Id"] = rowId, ["PassiveSkillGraphId"] = graphId },
                new() { ["AscendancyKey"] = null, ["GrantedEffectsPerLevel"] = null, ["PassiveSkillBuffs"] = new JsonArray() }));
        // The Ascendant's Raider option.
        var ascendant = new JsonObject { ["Name"] = RaiderData.Name };
        SetStats(ascendant, RaiderData.AscendantStats);
        edits.Add(Edit("PassiveSkills", new() { ["Id"] = RaiderData.AscendantRowId }, ascendant));

        // The ordinary passive graph: the nodes' links (both ways, as the server keeps them) and their places.
        JsonNode Normal() => Ref("passive_graphs", "graph", "normal");
        foreach (var n in RaiderData.Nodes)
        {
            var adjacent = RaiderData.Adjacent(n.GraphId);
            if (n.GraphId == RaiderData.StartNode) adjacent.Add(ClassStart);
            edits.Add(Edit("passive_graph_nodes", new() { ["graph"] = Normal(), ["id"] = n.GraphId },
                new() { ["adjacent"] = new JsonArray([.. adjacent.Select(a => (JsonNode)a)]) }));
            if (n.GraphId != RaiderData.StartNode)
                edits.Add(Edit("passive_graph_group_nodes", new() { ["id"] = n.GraphId },
                    new() { ["orbit"] = n.Orbit, ["orbitIndex"] = n.OrbitIndex }));
        }
        foreach (var (graphId, _) in RaiderData.WardenOnly)
        {
            edits.Add(Edit("passive_graph_nodes", new() { ["graph"] = Normal(), ["id"] = graphId }));
            edits.Add(Edit("passive_graph_group_nodes", new() { ["id"] = graphId }));
        }
        var root = new JsonObject
        {
            ["comment"] = "Raider Ascendancy: the Raider of Path of Exile 3.24 in place of the Warden. Written by tools/RaiderEdits from RaiderData.cs; do not edit.",
            ["edits"] = edits,
        };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }
}
