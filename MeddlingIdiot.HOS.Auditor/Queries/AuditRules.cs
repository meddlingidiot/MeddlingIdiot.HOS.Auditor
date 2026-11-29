namespace MeddlingIdiot.HOS.Queries
{
    public enum AuditRule
    {
        UnbrokenDriving,
        Driving,
        Shift,
        Window
    }

    /// <summary>
    /// Preset rule selections. They are read-only and shared, so changing one would otherwise
    /// change every audit in the process.
    /// </summary>
    public static class AuditRules
    {
        public static IReadOnlyList<AuditRule> AllRules { get; } = Preset(
            AuditRule.UnbrokenDriving,
            AuditRule.Driving,
            AuditRule.Shift,
            AuditRule.Window);

        public static IReadOnlyList<AuditRule> UnbrokenDrivingRules { get; } = Preset(AuditRule.UnbrokenDriving);

        public static IReadOnlyList<AuditRule> DrivingRules { get; } = Preset(AuditRule.Driving);

        public static IReadOnlyList<AuditRule> ShiftRules { get; } = Preset(AuditRule.Shift);

        public static IReadOnlyList<AuditRule> WindowRules { get; } = Preset(AuditRule.Window);

        /// <summary>
        /// A read-only copy of <paramref name="rules"/> for a query to keep, so a caller changing
        /// their list afterwards cannot change what the query audits. Null means all rules.
        /// </summary>
        internal static IReadOnlyList<AuditRule> Snapshot(IEnumerable<AuditRule>? rules) =>
            rules == null ? AllRules : Preset(rules.Distinct().ToArray());

        private static IReadOnlyList<AuditRule> Preset(params AuditRule[] rules) => Array.AsReadOnly(rules);
    }
}
