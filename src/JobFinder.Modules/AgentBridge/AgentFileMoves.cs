using System.Globalization;

namespace JobFinder.Modules.AgentBridge;

/// <summary>
/// Movimientos de archivos del puente (AGT-003, AGT-008, AGT-009). Best-effort: la fila en BD
/// ya está en el estado correcto cuando se llama a estos helpers; si el mov falla a mitad, el
/// barrido periódico (Fase D) limpia los restos.
/// </summary>
internal static class AgentFileMoves
{
    public static void ToDeleted(Guid analysisId, AgentPaths paths, TimeProvider clock) =>
        MoveSetToBucket(analysisId, paths, clock, paths.DeletedDir, errorReason: null);

    public static void ToArchive(Guid analysisId, AgentPaths paths, TimeProvider clock) =>
        MoveSetToBucket(analysisId, paths, clock, paths.ArchiveDir, errorReason: null);

    public static void ToRejected(Guid analysisId, AgentPaths paths, TimeProvider clock, string reason) =>
        MoveSetToBucket(analysisId, paths, clock, paths.RejectedDir, errorReason: reason);

    private static void MoveSetToBucket(Guid analysisId, AgentPaths paths, TimeProvider clock, string bucketRoot, string? errorReason)
    {
        string bucket = Path.Combine(bucketRoot, clock.GetUtcNow().ToString("yyyy-MM", CultureInfo.InvariantCulture));
        Directory.CreateDirectory(bucket);
        string id = analysisId.ToString("D", CultureInfo.InvariantCulture);
        MoveIfExists(Path.Combine(paths.InboxDir, id + ".prompt.md"), Path.Combine(bucket, id + ".prompt.md"));
        MoveIfExists(Path.Combine(paths.OutboxDir, id + ".result.json"), Path.Combine(bucket, id + ".result.json"));
        MoveIfExists(Path.Combine(paths.OutboxDir, id + ".done"), Path.Combine(bucket, id + ".done"));
        if (errorReason is not null)
        {
            try
            {
                File.WriteAllText(Path.Combine(bucket, id + ".error.txt"), errorReason);
            }
            catch (IOException)
            {
                // Best-effort.
            }
        }
    }

    private static void MoveIfExists(string from, string to)
    {
        try
        {
            if (File.Exists(from))
            {
                File.Move(from, to, overwrite: true);
            }
        }
        catch (IOException)
        {
            // AGT-008: la fila ya está en el estado correcto; el barrido limpia.
        }
    }
}
