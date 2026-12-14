// Raider Ascendancy: the Raider as Path of Exile 3.24 had it, in the one place every part of the mod reads it from: the
// client half (Client/, the passive tree's tables and graph), the server half (Server/, which checks what the Gateway
// read) and tools/RaiderEdits (which writes client-tables/raider.json, the server's copy of the same rows).
//
// Source: Path of Exile 3.24's passive tree (GGG's tree export, as Path of Building keeps it in src/TreeData/3_24/
// tree.lua): node names, stat lines, icons, orbits and links of the Raider's 13 nodes, the Ascendant's Raider option and
// the ascendancy's flavour text. 3.25 turned the same PassiveSkills rows (Id AscendancyRaider*, same graph ids) into the
// Warden and added nine nodes; this mod puts the 3.24 contents back in those rows and leaves the nine out of the graph.
// Stat ids are the 3.29 Stats rows whose descriptions give the 3.24 lines word for word.
namespace RaiderAscendancyShared;

public static class RaiderData
{
    public const string ModId = "raiderascendancy";

    /// <summary>The ascendancy's Ascendancy.dat row (Id "Raider") and the texts it shows.</summary>
    public const string AscendancyId = "Raider", Name = "Raider";
    public const string FlavourText = "No hunt is complete without\r\nthe gutting and the skinning.";
    public const string FlavourColour = "124,179,118", FlavourRect = "365,965,900,1250";

    public sealed record Stat(string Id, int Value);

    /// <summary>One node: its PassiveSkills row (by Id), its 3.24 contents, and where it sits in the ascendancy's group
    /// of the passive graph (orbit, slot, and the nodes it draws a line to).</summary>
    public sealed record Node(ushort GraphId, string RowId, string Name, string Icon, bool Notable, Stat[] Stats,
        int Orbit, int OrbitIndex, ushort[] Out);

    const string Icons = "Art/2DArt/SkillIcons/passives/Raider/";

    static Stat[] S(params (string Id, int Value)[] stats) => [.. stats.Select(s => new Stat(s.Id, s.Value))];

    static readonly Stat[] EvasionFrenzyDuration = S(("evasion_rating_+%", 15), ("base_frenzy_charge_duration_+%", 15));
    static readonly Stat[] EvasionOnslaught = S(("evasion_rating_+%", 15), ("onslaught_effect_+%", 15));
    static readonly Stat[] EvasionElemental = S(("evasion_rating_+%", 15), ("elemental_damage_+%", 10));

    /// <summary>The Raider's nodes (3.24), the start node first.</summary>
    public static readonly Node[] Nodes =
    [
        new(58427, "AscendancyRaiderStart", "Raider", "Art/2DArt/SkillIcons/passives/damage.dds", false, [], 0, 0, [27536, 5926, 24432]),
        // The Onslaught path.
        new(27536, "AscendancyRaider5", "Evasion, Onslaught Effect", Icons + "IncreasedAttackSpeed.dds", false, EvasionOnslaught, 2, 0, []),
        new(4849, "AscendancyRaider6", "Rapid Assault", Icons + "AvatarOfOnslaught.dds", true,
            S(("base_should_have_onslaught_from_stat", 1)), 3, 0, [27536]),
        new(12146, "AscendancyRaider7", "Evasion, Onslaught Effect", Icons + "IncreasedAttackSpeed.dds", false, EvasionOnslaught, 4, 0, [4849]),
        new(11597, "AscendancyRaider8", "Avatar of the Chase", Icons + "RapidAssault.dds", true,
            S(("onslaught_effect_+%", 100), ("raider_chance_to_evade_attacks_+%_final_during_onslaught", 10)), 4, 2, [12146]),
        // The Frenzy Charge path.
        new(5926, "AscendancyRaider3", "Evasion, Frenzy Charge Duration", Icons + "IncreasedFrenzyChargeDuration.dds", false, EvasionFrenzyDuration, 2, 11, [31364]),
        new(31364, "AscendancyRaider2", "Way of the Poacher", Icons + "AvatarOfFrenzy.dds", true,
            S(("add_frenzy_charge_on_kill_%_chance", 20), ("gain_frenzy_charge_on_hitting_rare_or_unique_enemy_%", 20), ("max_frenzy_charges", 1)),
            3, 11, [53421]),
        new(53421, "AscendancyRaider1", "Evasion, Frenzy Charge Duration", Icons + "IncreasedFrenzyChargeDuration.dds", false, EvasionFrenzyDuration, 4, 27, [16848]),
        new(16848, "AscendancyRaider4", "Avatar of the Slaughter", Icons + "WayOfThePoacher.dds", true,
            S(("evasion_rating_+%_per_frenzy_charge", 10), ("movement_velocity_+%_per_frenzy_charge", 4),
              ("base_attack_speed_+%_per_frenzy_charge", 4), ("attack_damage_+%_per_frenzy_charge", 10)), 4, 30, []),
        // The Phasing path.
        new(24432, "AscendancyRaider9", "Evasion, Elemental Damage", Icons + "IncreasedElementalDamage.dds", false, EvasionElemental, 2, 13, [33645]),
        new(33645, "AscendancyRaider10", "Quartz Infusion", Icons + "AvatarOfPhasing.dds", true,
            S(("base_spell_suppression_chance_%", 40), ("phase_through_objects", 1)), 3, 13, [15550]),
        new(15550, "AscendancyRaider11", "Evasion, Elemental Damage", Icons + "IncreasedElementalDamage.dds", false, EvasionElemental, 4, 33, [55509]),
        new(55509, "AscendancyRaider12", "Avatar of the Veil", Icons + "QuartzInfusion.dds", true,
            S(("avoid_elemental_ailments_%_while_phasing", 50), ("nearby_enemies_all_exposure_%_while_phasing", -20)), 4, 37, []),
    ];

    /// <summary>The nodes 3.25 added for the Warden: left out of the graph, and no longer the ascendancy's (so Forbidden
    /// Flame and Flesh do not offer them).</summary>
    public static readonly (ushort GraphId, string RowId)[] WardenOnly =
    [
        (2060, "AscendancyRaider13"), (58650, "AscendancyRaider14"), (61761, "AscendancyRaider15"),
        (63940, "AscendancyRaider16"), (29662, "AscendancyRaider17"), (40104, "AscendancyRaider18"),
        (36958, "AscendancyRaider19"), (24214, "AscendancyRaider20"), (19488, "AscendancyRaider21"),
    ];

    /// <summary>The Scion's Ascendant option for the Ranger (graph id 8656), as 3.24 had it. Its icon and its reminder
    /// ("only one of the three Ranger Ascendancy passives") are the row's own.</summary>
    public const string AscendantRowId = "AscendancyAscendant34";
    public static readonly Stat[] AscendantStats = S(("base_spell_suppression_chance_%", 20), ("base_movement_velocity_+%", 10),
        ("gain_onslaught_while_frenzy_charges_full", 1), ("gain_frenzy_charge_on_hitting_rare_or_unique_enemy_%", 10),
        ("phase_through_objects", 1));

    /// <summary>The passive graph group that holds the ascendancy: the one with the start node.</summary>
    public const ushort StartNode = 58427;

    /// <summary>Each node's neighbours, both ways (how the server keeps the graph).</summary>
    public static SortedSet<ushort> Adjacent(ushort id)
    {
        var result = new SortedSet<ushort>();
        foreach (var n in Nodes)
        {
            if (n.GraphId == id) foreach (ushort o in n.Out) result.Add(o);
            if (n.Out.Contains(id)) result.Add(n.GraphId);
        }
        return result;
    }
}
