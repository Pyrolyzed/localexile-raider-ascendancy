using LocalExile.Client.Sdk;
using LocalExile.Client.Sdk.Engine;
using RaiderAscendancyShared;

namespace RaiderAscendancy.Client;

/// <summary>
/// The client half of Raider Ascendancy: the passive tree shows the Raider of 3.24 in place of the Warden.
/// It keeps the stock files beside it (stock/), makes the Raider's copies of the passive graph, the passive table and the
/// ascendancy table from them (<see cref="RaiderTables"/>), and serves them two ways: from this mod's files/ folder, which
/// LECE reads from the game's start (the server half rewrites those copies at every LocalExile start), and as virtual
/// files registered here, after which the game is told to read its passive and ascendancy tables again.
/// mod.json loads this mod before Passive Multiplier, so that mod reads the Raider's passive table and multiplies its
/// values (its own copy, registered at a higher priority, is then built from the Raider's).
/// </summary>
public sealed class RaiderAscendancyClientMod : IClientMod
{
    public void Load(IClientContext context)
    {
        var log = context.Logger;
        try
        {
            var files = context.Game.Files;
            string dir = context.ModDirectory;
            if (files.ReadStockGameFile(RaiderTables.Stats) is not { } stats)
            {
                log.Warn("Raider Ascendancy: could not read the stock Data/Stats.datc64; the passive tree keeps the Warden.");
                return;
            }
            RaiderTables.KeepStock(dir, RaiderTables.Stats, stats);

            int written = 0, served = 0;
            foreach (string path in RaiderTables.Files())
            {
                if (files.ReadStockGameFile(path) is not { } stock)
                {
                    if (path == RaiderTables.Graph || path == RaiderTables.PassiveSkills || path == RaiderTables.Ascendancy)
                        log.Warn($"Raider Ascendancy: could not read the stock {path}; the client shows the Warden's.");
                    continue;
                }
                RaiderTables.KeepStock(dir, path, stock);
                byte[] patched;
                try { patched = RaiderTables.Patch(path, stock, stats); }
                catch (InvalidDataException ex)
                {
                    log.Warn($"Raider Ascendancy: {path}: {ex.Message} The client shows the Warden's.");
                    string overlay = RaiderTables.OverlayPath(dir, path);
                    if (File.Exists(overlay)) File.Delete(overlay);
                    continue;
                }
                if (RaiderTables.WriteOverlay(dir, path, patched)) written++;
                // Below Passive Multiplier's copy (priority 100), above the files/ folder (0).
                context.TrackDisposable(files.RegisterVirtualFile(path, patched, priority: 50));
                files.Invalidate(path);
                served++;
            }
            context.Game.DatTables.InvalidateCache("PassiveSkills");
            context.Game.DatTables.InvalidateCache("Ascendancy");

            log.Info($"Raider Ascendancy: the passive tree shows the Raider ({served} files" +
                (written > 0 ? $", {written} written to files/; if the tree still shows the Warden, restart the game)." : ")."));
        }
        catch (Exception ex)
        {
            log.Error("Raider Ascendancy: the passive tree is unchanged (the server half still gives the Raider's nodes).", ex);
        }
    }

    public void Unload() { }
}
