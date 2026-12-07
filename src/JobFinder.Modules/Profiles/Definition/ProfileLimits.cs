namespace JobFinder.Modules.Profiles.Definition;

/// <summary>Límites y patrones compartidos por el validador y el JSON Schema, para que no diverjan.</summary>
public static class ProfileLimits
{
    public const int TextLength = 100;
    public const string LanguagePattern = "^[a-z]{2}$";
    public const string CurrencyPattern = "^[A-Z]{3}$";
    public const string SourceIdPattern = "^[a-z0-9]+(-[a-z0-9]+)*$";
}
