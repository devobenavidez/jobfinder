using JobFinder.Persistence.Applications;

namespace JobFinder.Modules.Applications;

/// <summary>Estados y "Sin respuesta" como funciones puras (APP-003, APP-004).</summary>
public static class ApplicationStates
{
    /// <summary>N de "Sin respuesta" si la postulación no tiene perfil (APP-003).</summary>
    public const int DefaultStaleAfterDays = 21;

    public static bool IsFinal(ApplicationStatus status) => status >= ApplicationStatus.Accepted;

    /// <summary>Desde Postulada, En proceso u Oferta, cualquier estado posterior o final; desde uno final, ninguno.</summary>
    public static IReadOnlyList<ApplicationStatus> Next(ApplicationStatus status) =>
        IsFinal(status) ? [] : [.. Enum.GetValues<ApplicationStatus>().Where(s => s > status)];

    public static bool CanMove(ApplicationStatus from, ApplicationStatus to) => Next(from).Contains(to);

    /// <summary>
    /// "Reabrir" vuelve al estado anterior al final: el <c>from</c> del cambio que lo llevó ahí.
    /// <c>null</c> si el estado no es final.
    /// </summary>
    public static ApplicationStatus? ReopenTarget(ApplicationStatus current, IEnumerable<ApplicationEvent> history)
    {
        if (!IsFinal(current))
        {
            return null;
        }

        return history
            .Where(e => e.Kind == ApplicationEventKind.Status && e.ToStatus == current)
            .OrderByDescending(e => e.At).ThenByDescending(e => e.Id)
            .Select(e => e.FromStatus)
            .FirstOrDefault() ?? ApplicationStatus.Applied;
    }

    /// <summary>Días completos desde el último cambio que cuenta.</summary>
    public static int DaysSince(DateTimeOffset lastActivityAt, DateTimeOffset now) =>
        Math.Max(0, (int)Math.Floor((now - lastActivityAt).TotalDays));

    /// <summary>APP-003: Postulada o En proceso con N días o más sin cambios. Nunca archiva ni elimina.</summary>
    public static bool IsStale(ApplicationStatus status, DateTimeOffset lastActivityAt, DateTimeOffset now, int staleAfterDays) =>
        status is ApplicationStatus.Applied or ApplicationStatus.InProcess && now - lastActivityAt >= TimeSpan.FromDays(staleAfterDays);
}
