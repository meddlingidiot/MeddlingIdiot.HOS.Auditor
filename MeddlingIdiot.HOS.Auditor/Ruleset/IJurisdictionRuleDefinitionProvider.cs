namespace MeddlingIdiot.HOS.Ruleset
{
    /// <summary>
    /// Resolves a <c>JurisdictionMoment.JurisdictionName</c> to the rule definition that governs it.
    /// Returns null for unknown or null names so the auditor falls back to its default rule definition.
    /// Register your own implementation to add or override jurisdictions.
    /// </summary>
    public interface IJurisdictionRuleDefinitionProvider
    {
        IRuleDefinition? Create(string? jurisdictionName);
    }

    /// <summary>The built-in jurisdictions listed in <see cref="JurisdictionRuleDefinitionFactory"/>.</summary>
    public sealed class JurisdictionRuleDefinitionProvider : IJurisdictionRuleDefinitionProvider
    {
        public static JurisdictionRuleDefinitionProvider Default { get; } = new();

        public IRuleDefinition? Create(string? jurisdictionName) =>
            JurisdictionRuleDefinitionFactory.Create(jurisdictionName);
    }
}
